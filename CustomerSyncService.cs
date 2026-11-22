using Microsoft.EntityFrameworkCore;
using FTELMarket.Data;
using FTELMarket.Models;

namespace FTELMarket.Services;

public record SyncResult(
    int FetchedCount,
    int AddedCount,
    int UpdatedCount,
    int DeletedCount,
    int TotalInDb
);

public class CustomerSyncService(FlakyService flakyService, FTELMarketContext dbContext)
{
    public async Task<SyncResult> SyncCustomersAsync(CancellationToken cancellationToken = default)
    {
        var remoteCustomers = await flakyService.GetAllCustomersAsync(pageSize: 50, cancellationToken);
        var remoteById = remoteCustomers.ToDictionary(c => c.Id);

        var localCustomers = await dbContext.Customers.ToListAsync(cancellationToken);
        var localById = localCustomers.ToDictionary(c => c.Id);

        int added = 0;
        int updated = 0;
        int deleted = 0;

        foreach (var remote in remoteCustomers)
        {
            var firstName = remote.FirstName ?? string.Empty;
            var lastName = remote.LastName ?? string.Empty;
            var email = remote.Email ?? string.Empty;

            if (!localById.TryGetValue(remote.Id, out var existing))
            {
                dbContext.Customers.Add(new Customer
                {
                    Id = remote.Id,
                    FirstName = firstName,
                    LastName = lastName,
                    Email = email
                });
                added++;
            }
            else if (existing.FirstName != firstName || existing.LastName != lastName || existing.Email != email)
            {
                existing.FirstName = firstName;
                existing.LastName = lastName;
                existing.Email = email;
                updated++;
            }
        }

        foreach (var local in localCustomers)
        {
            if (!remoteById.ContainsKey(local.Id))
            {
                dbContext.Customers.Remove(local);
                deleted++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var totalInDb = await dbContext.Customers.CountAsync(cancellationToken);

        return new SyncResult(remoteCustomers.Count, added, updated, deleted, totalInDb);
    }
}