namespace RestaurantManagement.Implementation.Dtos.Inventory;

public class RecipeLineDto
{
    public Guid InventoryItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public string? ItemNameAm { get; init; }
    public string? Sku { get; init; }
    public string BaseUnitCode { get; init; } = string.Empty;

    /// <summary>Base units consumed for one menu item.</summary>
    public decimal QuantityInBase { get; init; }

    /// <summary>Current kitchen average cost per base unit.</summary>
    public decimal UnitCost { get; init; }
    public decimal LineCost { get; init; }
}

public class MenuItemRecipeDto
{
    public Guid MenuItemId { get; init; }
    public string MenuItemName { get; init; } = string.Empty;
    public string? MenuItemNameAm { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public decimal MenuItemPrice { get; init; }
    public bool HasRecipe { get; init; }
    public int LineCount { get; init; }
    public decimal EstimatedCost { get; init; }

    /// <summary>Selling price minus ingredient cost for one item; null without inventory.margin.view.</summary>
    public decimal? ProfitPerItem { get; init; }

    /// <summary>Profit as a percentage of the selling price; null without inventory.margin.view.</summary>
    public decimal? MarginPercent { get; init; }
    public List<RecipeLineDto> Lines { get; init; } = new();
}

public class RecipeLineInput
{
    public Guid InventoryItemId { get; set; }

    /// <summary>Base units consumed for one menu item.</summary>
    public decimal QuantityInBase { get; set; }
}

public class SaveRecipeRequest
{
    /// <summary>Replaces the whole recipe. An empty list removes it.</summary>
    public List<RecipeLineInput> Lines { get; set; } = new();
}

public class RecipesQuery
{
    public string? Search { get; set; }

    /// <summary>Only menu items that already have at least one ingredient.</summary>
    public bool LinkedOnly { get; set; }
}
