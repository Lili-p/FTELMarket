using System.ComponentModel.DataAnnotations;

namespace FTELMarket.Models;

public class Customer
{
    [Key]
    public Guid Id { get; set; }

    [MaxLength(150)]
    public string FirstName { get; set; } = string.Empty;

    [MaxLength(150)]
    public string LastName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;
}