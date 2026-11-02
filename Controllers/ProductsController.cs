using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FTELMarket.Data;
using FTELMarket.Models;

namespace FTELMarket.Controllers;

[ApiController]
[Route("[controller]")]
public class ProductsController : ControllerBase
{
    private readonly FTELMarketContext _context;

    public ProductsController(FTELMarketContext context)
    {
        _context = context;
    }

    // 1. GET /products - Récupérer tous les produits de la BDB
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Product>>> GetProducts()
    {
        return await _context.Products.Include(p => p.Category).ToListAsync();
    }

    // 2. GET /categories - Récupérer toutes les catégories
    [HttpGet("/categories")]
    public async Task<ActionResult<IEnumerable<Category>>> GetCategories()
    {
        return await _context.Categories.ToListAsync();
    }

    // 3. POST /products - Ajouter un produit en BDB
    [HttpPost]
    public async Task<ActionResult<Product>> CreateProduct(Product product)
    {
        product.CreatedAt = DateTimeOffset.UtcNow;
        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetProducts), new { id = product.Id }, product);
    }

    // 4. DELETE /products/{id} - Supprimer un produit de la BDB
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null)
        {
            return NotFound();
        }

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}