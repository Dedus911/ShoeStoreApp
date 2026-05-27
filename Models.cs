namespace ShoeStoreApp;

public sealed class Role
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class AppUser
{
    public int Id { get; set; }
    public int RoleId { get; set; }
    public string FullName { get; set; } = "";
    public string Login { get; set; } = "";
    public string Password { get; set; } = "";
}

public sealed class Unit
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Manufacturer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Product
{
    public string Article { get; set; } = "";
    public string Name { get; set; } = "";
    public int UnitId { get; set; }
    public decimal Price { get; set; }
    public int SupplierId { get; set; }
    public int ManufacturerId { get; set; }
    public int CategoryId { get; set; }
    public decimal Discount { get; set; }
    public int Stock { get; set; }
    public string Description { get; set; } = "";
    public string Photo { get; set; } = "";
}

public sealed class PickupPoint
{
    public int Id { get; set; }
    public string Address { get; set; } = "";
}

public sealed class OrderStatus
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class Order
{
    public int Number { get; set; }
    public DateTime OrderDate { get; set; }
    public DateTime DeliveryDate { get; set; }
    public int PickupPointId { get; set; }
    public int? ClientUserId { get; set; }
    public string ClientName { get; set; } = "";
    public string ReceiptCode { get; set; } = "";
    public int StatusId { get; set; }
}

public sealed class OrderItem
{
    public int OrderNumber { get; set; }
    public string ProductArticle { get; set; } = "";
    public int Quantity { get; set; }
}

public sealed class StoreData
{
    public List<Role> Roles { get; set; } = [];
    public List<AppUser> Users { get; set; } = [];
    public List<Unit> Units { get; set; } = [];
    public List<Supplier> Suppliers { get; set; } = [];
    public List<Manufacturer> Manufacturers { get; set; } = [];
    public List<Category> Categories { get; set; } = [];
    public List<Product> Products { get; set; } = [];
    public List<PickupPoint> PickupPoints { get; set; } = [];
    public List<OrderStatus> OrderStatuses { get; set; } = [];
    public List<Order> Orders { get; set; } = [];
    public List<OrderItem> OrderItems { get; set; } = [];
}

public sealed class ProductRow
{
    public required Product Source { get; init; }
    public string Article => Source.Article;
    public string Name => Source.Name;
    public string Unit { get; init; } = "";
    public decimal Price => Source.Price;
    public string Supplier { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string Category { get; init; } = "";
    public decimal Discount => Source.Discount;
    public int Stock => Source.Stock;
    public string Description => Source.Description;
}

public sealed class OrderRow
{
    public required Order Source { get; init; }
    public int Number => Source.Number;
    public string OrderDateText => Source.OrderDate.ToString("dd.MM.yyyy");
    public string DeliveryDateText => Source.DeliveryDate.ToString("dd.MM.yyyy");
    public string PickupAddress { get; init; } = "";
    public string ClientName => Source.ClientName;
    public string ReceiptCode => Source.ReceiptCode;
    public string Status { get; init; } = "";
    public string ItemsText { get; init; } = "";
}
