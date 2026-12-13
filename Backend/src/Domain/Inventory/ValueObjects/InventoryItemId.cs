namespace Domain.Inventory.ValueObjects;

/// <summary>
/// Strongly-typed identifier for the InventoryItem aggregate. Modeled as a
/// record so EF Core and LINQ equality comparisons match by <see cref="Value"/>
/// rather than reference identity.
/// </summary>
public sealed record InventoryItemId(Guid Value)
{
    public static InventoryItemId New() => new(Guid.NewGuid());

    public static InventoryItemId From(Guid value) => new(value);
}
