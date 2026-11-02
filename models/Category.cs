namespace FTELMarket.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    
    // Relation : une catégorie regroupe plusieurs produits
    public ICollection<Product> Products { get; set; } = new List<Product>();
}