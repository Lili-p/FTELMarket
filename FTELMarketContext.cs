using Microsoft.EntityFrameworkCore;
using FTELMarket.Models;

namespace FTELMarket.Data;

public class FTELMarketContext : DbContext
{
    public FTELMarketContext(DbContextOptions<FTELMarketContext> options) : base(options) {}

    public DbSet<Product> Products { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Customer> Customers { get; set; }
    public DbSet<Order> Orders { get; set; }
}