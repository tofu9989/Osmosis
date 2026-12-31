namespace Osmosis.Api.Data;

public class Product
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public required string Unit { get; set; }

    /// <summary>Only ever changed together with a <see cref="StockMovement"/>.</summary>
    public int Quantity { get; set; }

    public int MinimumQuantity { get; set; }
}

public class StockMovement
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ProductId { get; set; }

    /// <summary>Positive when stock comes in, negative when it goes out.</summary>
    public int Change { get; set; }

    public int BalanceAfter { get; set; }
    public string? Note { get; set; }
    public DateTime At { get; set; }
    public required string UserName { get; set; }
}
