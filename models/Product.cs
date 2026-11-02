namespace FTELMarket.Models;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    
    // Le type decimal est obligatoire pour l'argent (évite les erreurs d'arrondi de float/double)
    public decimal Price { get; set; }
    
    public int StockQuantity { get; set; }
    
    // Utilisation de DateTimeOffset pour gérer proprement les fuseaux horaires (recommandé)
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Clé étrangère et relation vers la catégorie
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
}