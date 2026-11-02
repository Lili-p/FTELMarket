using Microsoft.EntityFrameworkCore;
using FTELMarket.Data;

namespace FTELMarket;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services.AddControllers();
        
        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();

        // Ajout du contexte de base de données (SQLite)
        builder.Services.AddDbContext<FTELMarketContext>(options =>
            options.UseSqlite("Data Source=ftelmarket.db"));

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseHttpsRedirection();

        app.UseAuthorization();

        app.MapControllers();
        app.MapGet("/", () => "Bienvenue sur l'API FTELMarket ! Utilisez /products ou /categories");
        app.Run();
    }
}