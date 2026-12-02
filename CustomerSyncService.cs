using Microsoft.EntityFrameworkCore;
using FTELMarket.Data;
using FTELMarket.Models;

namespace FTELMarket.Services;

public record ProductSyncResult(
    int FetchedCount,
    int AddedCount,
    int UpdatedCount,
    int DeletedCount,
    int TotalInDb
);

public class ProductSyncService(
    FlakyService flakyService,
    FTELMarketContext dbContext,
    ILogger<ProductSyncService> logger)
{
    public async Task<ProductSyncResult> SyncProductsAsync(CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Début de la synchronisation des produits depuis l'API externe");

        var remoteProducts = await flakyService.GetAllProductsAsync(pageSize: 100, cancellationToken);

        // Déduplique par ExternalId au cas où l'API renverrait un doublon
        var distinctRemote = remoteProducts
            .Where(p => p.Id != Guid.Empty)
            .GroupBy(p => p.Id)
            .Select(g => g.First())
            .ToList();

        // Prépare les catégories en base à partir des noms de catégories reçus
        var remoteCategoryNames = distinctRemote
            .Select(p => string.IsNullOrWhiteSpace(p.Category) ? "Divers" : p.Category.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existingCategories = await dbContext.Categories.ToListAsync(cancellationToken);
        var categoryByName = existingCategories
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var catName in remoteCategoryNames)
        {
            if (!categoryByName.ContainsKey(catName))
            {
                var newCat = new Category { Name = catName };
                dbContext.Categories.Add(newCat);
                categoryByName[catName] = newCat;
            }
        }

        if (dbContext.ChangeTracker.HasChanges())
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        // Recharge l'ID de chaque catégorie créée
        var categoryIdByName = await dbContext.Categories
            .ToDictionaryAsync(c => c.Name, c => c.Id, StringComparer.OrdinalIgnoreCase, cancellationToken);

        int defaultCategoryId = categoryIdByName.GetValueOrDefault("Divers");
        if (defaultCategoryId == 0 && categoryIdByName.Count > 0)
        {
            defaultCategoryId = categoryIdByName.Values.First();
        }

        var localProducts = await dbContext.Products.ToListAsync(cancellationToken);
        var localByExternalId = localProducts
            .Where(p => p.ExternalId != Guid.Empty)
            .ToDictionary(p => p.ExternalId);

        int added = 0;
        int updated = 0;
        int deleted = 0;

        foreach (var remote in distinctRemote)
        {
            var catName = string.IsNullOrWhiteSpace(remote.Category) ? "Divers" : remote.Category.Trim();
            var categoryId = categoryIdByName.GetValueOrDefault(catName, defaultCategoryId);
            var cleanName = string.IsNullOrWhiteSpace(remote.Name) ? "Produit sans nom" : remote.Name.Trim();
            var cleanRef = string.IsNullOrWhiteSpace(remote.Reference) ? remote.Id.ToString() : remote.Reference.Trim();

            if (!localByExternalId.TryGetValue(remote.Id, out var existing))
            {
                dbContext.Products.Add(new Product
                {
                    ExternalId = remote.Id,
                    Reference = cleanRef,
                    Name = cleanName,
                    Price = remote.Price,
                    StockQuantity = remote.Stock,
                    CategoryId = categoryId,
                    CreatedAt = DateTimeOffset.UtcNow
                });
                added++;
            }
            else
            {
                bool changed =
                    existing.Reference != cleanRef ||
                    existing.Name != cleanName ||
                    existing.Price != remote.Price ||
                    existing.StockQuantity != remote.Stock ||
                    existing.CategoryId != categoryId;

                if (changed)
                {
                    existing.Reference = cleanRef;
                    existing.Name = cleanName;
                    existing.Price = remote.Price;
                    existing.StockQuantity = remote.Stock;
                    existing.CategoryId = categoryId;
                    updated++;
                }
            }
        }

        var remoteIds = distinctRemote.Select(p => p.Id).ToHashSet();
        var toDelete = localProducts
            .Where(p => p.ExternalId != Guid.Empty && !remoteIds.Contains(p.ExternalId))
            .ToList();

        if (toDelete.Count > 0)
        {
            dbContext.Products.RemoveRange(toDelete);
            deleted = toDelete.Count;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var totalInDb = await dbContext.Products.CountAsync(cancellationToken);

        logger.LogInformation(
            "Synchronisation produits terminée : récupérés={Fetched}, ajoutés={Added}, mis à jour={Updated}, supprimés={Deleted}, totalBase={Total}",
            distinctRemote.Count, added, updated, deleted, totalInDb);

        return new ProductSyncResult(distinctRemote.Count, added, updated, deleted, totalInDb);
    }
}