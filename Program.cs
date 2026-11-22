using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using FTELMarket.Data;
using FTELMarket.Services;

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

        builder.Services
            .AddOptions<FlakySettings>()
            .BindConfiguration(nameof(FlakySettings))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        builder.Services.AddHttpClient<FlakyService>((sp, client) =>
        {
            var settings = sp.GetRequiredService<IOptions<FlakySettings>>().Value;
            client.BaseAddress = new Uri(settings.BaseAddress);
        });
        builder.Services.AddScoped<CustomerSyncService>();

        var app = builder.Build();

        app.MapPost("/sync/customers", async (CustomerSyncService syncService, CancellationToken ct) =>
{
    try
    {
        var result = await syncService.SyncCustomersAsync(ct);
        return Results.Ok(result);
    }
    catch (Exception ex)
    {
        return Results.Problem(
            title: "Erreur lors de la synchronisation des clients",
            detail: ex.Message,
            statusCode: StatusCodes.Status502BadGateway
        );
    }
});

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