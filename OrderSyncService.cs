using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using FTELMarket.Data;
using FTELMarket.Models;

namespace FTELMarket.Services;

public record OrderSyncResult(
    int FetchedCount,
    int AddedCount,
    int UpdatedCount,
    int DeletedCount,
    int TotalInDb,
    long ProcessingElapsedMs
);

public class OrderSyncService(
    FlakyService flakyService,
    FTELMarketContext dbContext,
    ILogger<OrderSyncService> logger)
{
    private const int PageSize = 100;
    private const int BatchSize = 1000;

    public async Task<OrderSyncResult> SyncOrdersAsync(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Début de la synchronisation optimisée des commandes");

        // 1. Récupération paginée depuis l'API externe (exclue de la mesure hors appel API)
        var pages = new List<List<FlakyOrderDto>>();
        var page = 1;
        var fetchedCount = 0;

        while (true)
        {
            var response = await flakyService.GetOrdersPageAsync(page, PageSize, cancellationToken: cancellationToken);
            if (response is null || response.Items.Count == 0)
            {
                break;
            }

            pages.Add(response.Items);
            fetchedCount += response.Items.Count;

            if (fetchedCount >= response.Total || response.Items.Count < PageSize)
            {
                break;
            }

            page++;
        }

        // 2. Traitement local + EF Core / SQLite (chronométré strictement hors appel API)
        var sw = Stopwatch.StartNew();

        var existingKeys = await dbContext.Orders
            .AsNoTracking()
            .Where(o => o.ExternalId != Guid.Empty)
            .Select(o => new { o.ExternalId, o.OrderNumber, o.CustomerExternalId, o.CreatedAt, o.Status, o.Total, o.LinesCount })
            .ToListAsync(cancellationToken);

        var existingByExternalId = new Dictionary<Guid, (string OrderNumber, Guid CustomerExternalId, DateTimeOffset CreatedAt, string Status, decimal Total, int LinesCount)>(existingKeys.Count);
        foreach (var item in existingKeys)
        {
            existingByExternalId[item.ExternalId] = (item.OrderNumber, item.CustomerExternalId, item.CreatedAt, item.Status, item.Total, item.LinesCount);
        }

        var seenRemoteIds = new HashSet<Guid>(fetchedCount);
        var toInsert = new List<Order>(BatchSize);
        var toUpdateIds = new List<Guid>();

        int added = 0;
        int updated = 0;

        var previousAutoDetect = dbContext.ChangeTracker.AutoDetectChangesEnabled;
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            foreach (var items in pages)
            {
                foreach (var remote in items)
                {
                    if (remote.Id == Guid.Empty || !seenRemoteIds.Add(remote.Id))
                    {
                        continue;
                    }

                    var orderNumber = string.IsNullOrWhiteSpace(remote.OrderNumber) ? remote.Id.ToString() : remote.OrderNumber.Trim();
                    var status = string.IsNullOrWhiteSpace(remote.Status) ? "Inconnu" : remote.Status.Trim();
                    var linesCount = remote.Lines?.Count ?? 0;

                    if (!existingByExternalId.TryGetValue(remote.Id, out var current))
                    {
                        toInsert.Add(new Order
                        {
                            ExternalId = remote.Id,
                            OrderNumber = orderNumber,
                            CustomerExternalId = remote.CustomerId,
                            CreatedAt = remote.CreatedAt,
                            Status = status,
                            Total = remote.Total,
                            LinesCount = linesCount
                        });
                        added++;

                        if (toInsert.Count >= BatchSize)
                        {
                            await dbContext.Orders.AddRangeAsync(toInsert, cancellationToken);
                            await dbContext.SaveChangesAsync(cancellationToken);
                            dbContext.ChangeTracker.Clear();
                            toInsert.Clear();
                        }
                    }
                    else if (
                        current.OrderNumber != orderNumber ||
                        current.CustomerExternalId != remote.CustomerId ||
                        current.CreatedAt != remote.CreatedAt ||
                        current.Status != status ||
                        current.Total != remote.Total ||
                        current.LinesCount != linesCount)
                    {
                        toUpdateIds.Add(remote.Id);
                        updated++;
                    }
                }
            }

            if (toInsert.Count > 0)
            {
                await dbContext.Orders.AddRangeAsync(toInsert, cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                toInsert.Clear();
            }

            if (toUpdateIds.Count > 0)
            {
                dbContext.ChangeTracker.AutoDetectChangesEnabled = true;
                var entitiesToUpdate = await dbContext.Orders
                    .Where(o => toUpdateIds.Contains(o.ExternalId))
                    .ToListAsync(cancellationToken);

                var remoteMap = new Dictionary<Guid, FlakyOrderDto>(toUpdateIds.Count);
                foreach (var items in pages)
                {
                    foreach (var r in items)
                    {
                        if (toUpdateIds.Contains(r.Id))
                        {
                            remoteMap[r.Id] = r;
                        }
                    }
                }

                foreach (var entity in entitiesToUpdate)
                {
                    if (remoteMap.TryGetValue(entity.ExternalId, out var remote))
                    {
                        entity.OrderNumber = string.IsNullOrWhiteSpace(remote.OrderNumber) ? remote.Id.ToString() : remote.OrderNumber.Trim();
                        entity.CustomerExternalId = remote.CustomerId;
                        entity.CreatedAt = remote.CreatedAt;
                        entity.Status = string.IsNullOrWhiteSpace(remote.Status) ? "Inconnu" : remote.Status.Trim();
                        entity.Total = remote.Total;
                        entity.LinesCount = remote.Lines?.Count ?? 0;
                    }
                }

                await dbContext.SaveChangesAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                dbContext.ChangeTracker.AutoDetectChangesEnabled = false;
            }

            int deleted = 0;
            var staleIds = existingByExternalId.Keys
                .Where(id => !seenRemoteIds.Contains(id))
                .ToList();

            if (staleIds.Count > 0)
            {
                deleted = await dbContext.Orders
                    .Where(o => staleIds.Contains(o.ExternalId))
                    .ExecuteDeleteAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            sw.Stop();

            var totalInDb = await dbContext.Orders.CountAsync(cancellationToken);

            logger.LogInformation(
                "Synchronisation commandes optimisée terminée : récupérés={Fetched}, ajoutés={Added}, mis à jour={Updated}, supprimés={Deleted}, totalBase={Total}, duréeHorsApiMs={ElapsedMs}",
                seenRemoteIds.Count, added, updated, deleted, totalInDb, sw.ElapsedMilliseconds);

            return new OrderSyncResult(seenRemoteIds.Count, added, updated, deleted, totalInDb, sw.ElapsedMilliseconds);
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }
    }
}
