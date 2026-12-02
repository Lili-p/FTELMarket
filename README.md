# FTELMarket — TP2

Synchronisation des données (customers, products, orders) depuis flaky-api vers SQLite avec ASP.NET Core, Entity Framework Core, Serilog et résilience HTTP.

## Démarrage

1. Lancer le conteneur flaky-api sur http://localhost:8080.
2. Vérifier FlakySettings:BaseAddress dans appsettings.json (http://localhost:8080).
3. Appliquer les migrations EF Core et lancer l'API :

    dotnet ef database update
    dotnet run --urls http://localhost:5218

## Endpoints de synchronisation

* POST /sync/customers
* POST /sync/products
* POST /sync/orders

## Mesures de performance (OrderSyncService, hors appel API)

Chronométrage Stopwatch centré sur le traitement local et les accès/écritures EF Core / SQLite (requêtes HTTP exclues) :

* Synchronisation initiale (~5 000 commandes) : 77 342 ms (5 000 ajoutés, 0 mis à jour).
* Synchronisation optimisée (AsNoTracking + projection, dictionnaire/ensemble en mémoire, traitement par lots / transaction SQLite, gestion de AutoDetectChangesEnabled et ExecuteDeleteAsync) : 6 810 ms (0 ajouté, 60 mis à jour sur base déjà peuplée).
