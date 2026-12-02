using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Polly;
using Serilog;
using FTELMarket.Data;
using FTELMarket.Services;

namespace FTELMarket;

public class Program
{
    public static void Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File("logs/ftelmarket-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        try
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Host.UseSerilog();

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
            })
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.MaxRetryAttempts = 4;
                options.Retry.Delay = TimeSpan.FromMilliseconds(300);
                options.Retry.BackoffType = DelayBackoffType.Exponential;
                options.Retry.UseJitter = true;
            });

            builder.Services.AddScoped<ProductSyncService>();
            builder.Services.AddScoped<OrderSyncService>();

            var app = builder.Build();

            app.MapPost("/sync/products", async (ProductSyncService productSyncService, CancellationToken ct) =>
            {
                try
                {
                    var result = await productSyncService.SyncProductsAsync(ct);
                    return Results.Ok(result);
                }
                catch (Exception ex)
                {
                    return Results.Problem(
                        title: "Erreur lors de la synchronisation des produits",
                        detail: ex.Message,
                        statusCode: StatusCodes.Status502BadGateway
                    );
                }
            });

            app.MapPost("/sync/orders", async (OrderSyncService orderSyncService, CancellationToken ct) =>
            {
                try
                {
                    var result = await orderSyncService.SyncOrdersAsync(ct);
                    return Results.Ok(result);
                }
                catch (Exception ex)
                {
                    return Results.Problem(
                        title: "Erreur lors de la synchronisation des commandes",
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
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
