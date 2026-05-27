using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Data.Sqlite;
using IOPath = System.IO.Path;

namespace ShoeStoreApp;

public sealed class DataStore
{
    private readonly string _databasePath;
    private readonly string _importPath;
    private readonly string _schemaPath;

    public StoreData Data { get; private set; } = new();

    public DataStore()
    {
        var root = AppContext.BaseDirectory;
        _databasePath = IOPath.Combine(root, "Data", "shoe_store.db");
        _importPath = IOPath.Combine(root, "import");
        _schemaPath = IOPath.Combine(root, "DatabaseSchema.sql");
    }

    public void Load()
    {
        Directory.CreateDirectory(IOPath.GetDirectoryName(_databasePath)!);
        using var connection = OpenConnection();
        CreateSchema(connection);

        if (CountRows(connection, "products") == 0)
        {
            Data = ImportInitialData();
            Save();
            return;
        }

        Data = ReadDatabase(connection);
    }

    public void Save()
    {
        using var connection = OpenConnection();
        CreateSchema(connection);
        using var transaction = connection.BeginTransaction();

        Execute(connection, transaction, "PRAGMA foreign_keys = OFF;");
        foreach (var table in new[] { "order_items", "orders", "order_statuses", "pickup_points", "products", "product_categories", "manufacturers", "suppliers", "units", "users", "roles" })
        {
            Execute(connection, transaction, $"DELETE FROM {table};");
        }

        foreach (var role in Data.Roles)
        {
            Execute(connection, transaction, "INSERT INTO roles (role_id, role_name) VALUES ($id, $name);",
                ("$id", role.Id), ("$name", role.Name));
        }

        foreach (var user in Data.Users)
        {
            Execute(connection, transaction, """
                INSERT INTO users (user_id, role_id, full_name, login, password)
                VALUES ($id, $role_id, $full_name, $login, $password);
                """,
                ("$id", user.Id), ("$role_id", user.RoleId), ("$full_name", user.FullName),
                ("$login", user.Login), ("$password", user.Password));
        }

        foreach (var unit in Data.Units)
        {
            Execute(connection, transaction, "INSERT INTO units (unit_id, unit_name) VALUES ($id, $name);",
                ("$id", unit.Id), ("$name", unit.Name));
        }

        foreach (var supplier in Data.Suppliers)
        {
            Execute(connection, transaction, "INSERT INTO suppliers (supplier_id, supplier_name) VALUES ($id, $name);",
                ("$id", supplier.Id), ("$name", supplier.Name));
        }

        foreach (var manufacturer in Data.Manufacturers)
        {
            Execute(connection, transaction, "INSERT INTO manufacturers (manufacturer_id, manufacturer_name) VALUES ($id, $name);",
                ("$id", manufacturer.Id), ("$name", manufacturer.Name));
        }

        foreach (var category in Data.Categories)
        {
            Execute(connection, transaction, "INSERT INTO product_categories (category_id, category_name) VALUES ($id, $name);",
                ("$id", category.Id), ("$name", category.Name));
        }

        foreach (var product in Data.Products)
        {
            Execute(connection, transaction, """
                INSERT INTO products (
                    product_article, product_name, unit_id, price, supplier_id, manufacturer_id,
                    category_id, discount_percent, stock_quantity, description, image_file
                )
                VALUES (
                    $article, $name, $unit_id, $price, $supplier_id, $manufacturer_id,
                    $category_id, $discount, $stock, $description, $image_file
                );
                """,
                ("$article", product.Article), ("$name", product.Name), ("$unit_id", product.UnitId),
                ("$price", product.Price), ("$supplier_id", product.SupplierId),
                ("$manufacturer_id", product.ManufacturerId), ("$category_id", product.CategoryId),
                ("$discount", product.Discount), ("$stock", product.Stock),
                ("$description", product.Description), ("$image_file", product.Photo));
        }

        foreach (var point in Data.PickupPoints)
        {
            Execute(connection, transaction, "INSERT INTO pickup_points (pickup_point_id, address) VALUES ($id, $address);",
                ("$id", point.Id), ("$address", point.Address));
        }

        foreach (var status in Data.OrderStatuses)
        {
            Execute(connection, transaction, "INSERT INTO order_statuses (status_id, status_name) VALUES ($id, $name);",
                ("$id", status.Id), ("$name", status.Name));
        }

        foreach (var order in Data.Orders)
        {
            Execute(connection, transaction, """
                INSERT INTO orders (
                    order_id, order_date, delivery_date, pickup_point_id,
                    client_user_id, client_name, receipt_code, status_id
                )
                VALUES (
                    $id, $order_date, $delivery_date, $pickup_point_id,
                    $client_user_id, $client_name, $receipt_code, $status_id
                );
                """,
                ("$id", order.Number), ("$order_date", ToSqlDate(order.OrderDate)),
                ("$delivery_date", ToSqlDate(order.DeliveryDate)), ("$pickup_point_id", order.PickupPointId),
                ("$client_user_id", order.ClientUserId), ("$client_name", order.ClientName),
                ("$receipt_code", order.ReceiptCode), ("$status_id", order.StatusId));
        }

        foreach (var item in Data.OrderItems)
        {
            Execute(connection, transaction, """
                INSERT INTO order_items (order_id, product_article, quantity)
                VALUES ($order_id, $product_article, $quantity);
                """,
                ("$order_id", item.OrderNumber), ("$product_article", item.ProductArticle),
                ("$quantity", item.Quantity));
        }

        Execute(connection, transaction, "PRAGMA foreign_keys = ON;");
        transaction.Commit();
    }

    public string ImportFile(string fileName) => IOPath.Combine(_importPath, fileName);

    public AppUser? Authenticate(string login, string password)
    {
        return Data.Users.FirstOrDefault(user =>
            string.Equals(user.Login, login, StringComparison.OrdinalIgnoreCase) &&
            user.Password == password);
    }

    public string RoleName(AppUser? user)
    {
        return user is null ? "Гость" : Data.Roles.FirstOrDefault(role => role.Id == user.RoleId)?.Name ?? "";
    }

    public List<ProductRow> ProductRows()
    {
        return Data.Products.Select(product => new ProductRow
        {
            Source = product,
            Unit = UnitName(product.UnitId),
            Supplier = SupplierName(product.SupplierId),
            Manufacturer = ManufacturerName(product.ManufacturerId),
            Category = CategoryName(product.CategoryId)
        }).ToList();
    }

    public List<OrderRow> OrderRows()
    {
        return Data.Orders.Select(order => new OrderRow
        {
            Source = order,
            PickupAddress = Data.PickupPoints.FirstOrDefault(point => point.Id == order.PickupPointId)?.Address ?? "",
            Status = StatusName(order.StatusId),
            ItemsText = string.Join("; ", Data.OrderItems.Where(item => item.OrderNumber == order.Number).Select(item =>
            {
                var product = Data.Products.FirstOrDefault(p => p.Article == item.ProductArticle);
                return $"{item.ProductArticle} {product?.Name ?? ""} x{item.Quantity}".Trim();
            }))
        }).ToList();
    }

    public List<OrderItem> ItemsForOrder(int orderNumber)
    {
        return Data.OrderItems.Where(item => item.OrderNumber == orderNumber)
            .Select(item => new OrderItem
            {
                OrderNumber = item.OrderNumber,
                ProductArticle = item.ProductArticle,
                Quantity = item.Quantity
            })
            .ToList();
    }

    public void ReplaceOrderItems(int orderNumber, IEnumerable<OrderItem> items)
    {
        Data.OrderItems.RemoveAll(item => item.OrderNumber == orderNumber);
        Data.OrderItems.AddRange(items.Select(item => new OrderItem
        {
            OrderNumber = orderNumber,
            ProductArticle = item.ProductArticle,
            Quantity = item.Quantity
        }));
    }

    public int EnsureUnit(string name) => Ensure(Data.Units, name, (id, value) => new Unit { Id = id, Name = value });
    public int EnsureSupplier(string name) => Ensure(Data.Suppliers, name, (id, value) => new Supplier { Id = id, Name = value });
    public int EnsureManufacturer(string name) => Ensure(Data.Manufacturers, name, (id, value) => new Manufacturer { Id = id, Name = value });
    public int EnsureCategory(string name) => Ensure(Data.Categories, name, (id, value) => new Category { Id = id, Name = value });
    public int EnsureStatus(string name) => Ensure(Data.OrderStatuses, name, (id, value) => new OrderStatus { Id = id, Name = value });

    public string UnitName(int id) => Data.Units.FirstOrDefault(unit => unit.Id == id)?.Name ?? "";
    public string SupplierName(int id) => Data.Suppliers.FirstOrDefault(supplier => supplier.Id == id)?.Name ?? "";
    public string ManufacturerName(int id) => Data.Manufacturers.FirstOrDefault(manufacturer => manufacturer.Id == id)?.Name ?? "";
    public string CategoryName(int id) => Data.Categories.FirstOrDefault(category => category.Id == id)?.Name ?? "";
    public string StatusName(int id) => Data.OrderStatuses.FirstOrDefault(status => status.Id == id)?.Name ?? "";

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection($"Data Source={_databasePath}");
        connection.Open();
        Execute(connection, null, "PRAGMA foreign_keys = ON;");
        return connection;
    }

    private void CreateSchema(SqliteConnection connection)
    {
        if (!File.Exists(_schemaPath))
        {
            throw new FileNotFoundException("Не найден SQL-файл со структурой базы данных.", _schemaPath);
        }

        var schema = File.ReadAllText(_schemaPath);
        Execute(connection, null, schema);
    }

    private StoreData ReadDatabase(SqliteConnection connection)
    {
        return new StoreData
        {
            Roles = ReadRoles(connection),
            Users = ReadUsers(connection),
            Units = ReadUnits(connection),
            Suppliers = ReadSuppliers(connection),
            Manufacturers = ReadManufacturers(connection),
            Categories = ReadCategories(connection),
            Products = ReadProducts(connection),
            PickupPoints = ReadPickupPoints(connection),
            OrderStatuses = ReadStatuses(connection),
            Orders = ReadOrders(connection),
            OrderItems = ReadOrderItems(connection)
        };
    }

    private StoreData ImportInitialData()
    {
        var data = new StoreData();
        Data = data;

        foreach (var row in ReadSheet(FindImportFile("user")).Skip(1))
        {
            if (row.Count < 4 || string.IsNullOrWhiteSpace(row[2])) continue;

            data.Users.Add(new AppUser
            {
                Id = NextId(data.Users),
                RoleId = EnsureRole(row[0]),
                FullName = row[1],
                Login = row[2],
                Password = row[3]
            });
        }

        foreach (var row in ReadSheet(FindImportFile("Tovar")).Skip(1))
        {
            if (row.Count < 11 || string.IsNullOrWhiteSpace(row[0])) continue;

            data.Products.Add(new Product
            {
                Article = row[0],
                Name = row[1],
                UnitId = EnsureUnit(row[2]),
                Price = ToDecimal(row[3]),
                SupplierId = EnsureSupplier(row[4]),
                ManufacturerId = EnsureManufacturer(row[5]),
                CategoryId = EnsureCategory(row[6]),
                Discount = ToDecimal(row[7]),
                Stock = ToInt(row[8]),
                Description = row[9],
                Photo = row[10]
            });
        }

        var pointId = 1;
        foreach (var row in ReadSheet(FindImportFile("Пункты выдачи")))
        {
            if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0])) continue;
            data.PickupPoints.Add(new PickupPoint { Id = pointId++, Address = row[0] });
        }

        foreach (var row in ReadSheet(FindImportFile("Заказ")).Skip(1))
        {
            if (row.Count < 8 || !int.TryParse(row[0], out var orderId)) continue;

            var client = data.Users.FirstOrDefault(user => user.FullName.Equals(row[5], StringComparison.OrdinalIgnoreCase));
            data.Orders.Add(new Order
            {
                Number = orderId,
                OrderDate = ToDate(row[2]),
                DeliveryDate = ToDate(row[3]),
                PickupPointId = ToInt(row[4]),
                ClientUserId = client?.Id,
                ClientName = row[5],
                ReceiptCode = row[6],
                StatusId = EnsureStatus(row[7])
            });
            data.OrderItems.AddRange(ParseItems(orderId, row[1]));
        }

        EnsureStatus("Новый");
        EnsureStatus("Отменен");
        return data;
    }

    private static List<Role> ReadRoles(SqliteConnection connection) =>
        Read(connection, "SELECT role_id, role_name FROM roles ORDER BY role_id;", reader => new Role
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1)
        });

    private static List<AppUser> ReadUsers(SqliteConnection connection) =>
        Read(connection, "SELECT user_id, role_id, full_name, login, password FROM users ORDER BY user_id;", reader => new AppUser
        {
            Id = reader.GetInt32(0),
            RoleId = reader.GetInt32(1),
            FullName = reader.GetString(2),
            Login = reader.GetString(3),
            Password = reader.GetString(4)
        });

    private static List<Unit> ReadUnits(SqliteConnection connection) =>
        Read(connection, "SELECT unit_id, unit_name FROM units ORDER BY unit_id;", reader => new Unit
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1)
        });

    private static List<Supplier> ReadSuppliers(SqliteConnection connection) =>
        Read(connection, "SELECT supplier_id, supplier_name FROM suppliers ORDER BY supplier_id;", reader => new Supplier
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1)
        });

    private static List<Manufacturer> ReadManufacturers(SqliteConnection connection) =>
        Read(connection, "SELECT manufacturer_id, manufacturer_name FROM manufacturers ORDER BY manufacturer_id;", reader => new Manufacturer
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1)
        });

    private static List<Category> ReadCategories(SqliteConnection connection) =>
        Read(connection, "SELECT category_id, category_name FROM product_categories ORDER BY category_id;", reader => new Category
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1)
        });

    private static List<Product> ReadProducts(SqliteConnection connection) =>
        Read(connection, """
            SELECT product_article, product_name, unit_id, price, supplier_id, manufacturer_id,
                   category_id, discount_percent, stock_quantity, description, image_file
            FROM products
            ORDER BY product_article;
            """, reader => new Product
        {
            Article = reader.GetString(0),
            Name = reader.GetString(1),
            UnitId = reader.GetInt32(2),
            Price = reader.GetDecimal(3),
            SupplierId = reader.GetInt32(4),
            ManufacturerId = reader.GetInt32(5),
            CategoryId = reader.GetInt32(6),
            Discount = reader.GetDecimal(7),
            Stock = reader.GetInt32(8),
            Description = reader.GetString(9),
            Photo = reader.GetString(10)
        });

    private static List<PickupPoint> ReadPickupPoints(SqliteConnection connection) =>
        Read(connection, "SELECT pickup_point_id, address FROM pickup_points ORDER BY pickup_point_id;", reader => new PickupPoint
        {
            Id = reader.GetInt32(0),
            Address = reader.GetString(1)
        });

    private static List<OrderStatus> ReadStatuses(SqliteConnection connection) =>
        Read(connection, "SELECT status_id, status_name FROM order_statuses ORDER BY status_id;", reader => new OrderStatus
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1)
        });

    private static List<Order> ReadOrders(SqliteConnection connection) =>
        Read(connection, """
            SELECT order_id, order_date, delivery_date, pickup_point_id,
                   client_user_id, client_name, receipt_code, status_id
            FROM orders
            ORDER BY order_id;
            """, reader => new Order
        {
            Number = reader.GetInt32(0),
            OrderDate = FromSqlDate(reader.GetString(1)),
            DeliveryDate = FromSqlDate(reader.GetString(2)),
            PickupPointId = reader.GetInt32(3),
            ClientUserId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
            ClientName = reader.GetString(5),
            ReceiptCode = reader.GetString(6),
            StatusId = reader.GetInt32(7)
        });

    private static List<OrderItem> ReadOrderItems(SqliteConnection connection) =>
        Read(connection, "SELECT order_id, product_article, quantity FROM order_items ORDER BY order_id, product_article;", reader => new OrderItem
        {
            OrderNumber = reader.GetInt32(0),
            ProductArticle = reader.GetString(1),
            Quantity = reader.GetInt32(2)
        });

    private static List<T> Read<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> map)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();

        var result = new List<T>();
        while (reader.Read())
        {
            result.Add(map(reader));
        }

        return result;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var parameter in parameters)
        {
            command.Parameters.AddWithValue(parameter.Name, parameter.Value ?? DBNull.Value);
        }

        command.ExecuteNonQuery();
    }

    private static int CountRows(SqliteConnection connection, string tableName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private string FindImportFile(string namePart)
    {
        var file = Directory.EnumerateFiles(_importPath, "*.xlsx")
            .FirstOrDefault(path => IOPath.GetFileName(path).Contains(namePart, StringComparison.OrdinalIgnoreCase));

        if (file is null)
        {
            throw new FileNotFoundException($"Не найден файл импорта: {namePart}", _importPath);
        }

        return file;
    }

    private int EnsureRole(string name) => Ensure(Data.Roles, name, (id, value) => new Role { Id = id, Name = value });

    private static int Ensure<T>(List<T> items, string name, Func<int, string, T> factory) where T : class
    {
        name = string.IsNullOrWhiteSpace(name) ? "Не указано" : name.Trim();
        var nameProperty = typeof(T).GetProperty("Name")!;
        var idProperty = typeof(T).GetProperty("Id")!;

        var existing = items.FirstOrDefault(item =>
            string.Equals((string?)nameProperty.GetValue(item), name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return (int)idProperty.GetValue(existing)!;
        }

        var id = items.Select(item => (int)idProperty.GetValue(item)!).DefaultIfEmpty(0).Max() + 1;
        items.Add(factory(id, name));
        return id;
    }

    private static int NextId<T>(List<T> items) where T : class
    {
        var idProperty = typeof(T).GetProperty("Id")!;
        return items.Select(item => (int)idProperty.GetValue(item)!).DefaultIfEmpty(0).Max() + 1;
    }

    private static List<OrderItem> ParseItems(int orderNumber, string source)
    {
        var parts = source.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var items = new List<OrderItem>();

        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            items.Add(new OrderItem
            {
                OrderNumber = orderNumber,
                ProductArticle = parts[i],
                Quantity = ToInt(parts[i + 1])
            });
        }

        return items;
    }

    private static List<List<string>> ReadSheet(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var sharedStrings = ReadSharedStrings(archive);
        var sheetEntry = archive.GetEntry("xl/worksheets/sheet1.xml") ?? throw new FileNotFoundException("sheet1.xml", path);

        using var stream = sheetEntry.Open();
        var document = XDocument.Load(stream);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        return document.Descendants(ns + "row")
            .Select(row =>
            {
                var values = new List<string>();
                foreach (var cell in row.Elements(ns + "c"))
                {
                    var column = ColumnIndex(cell.Attribute("r")?.Value ?? "A");
                    while (values.Count <= column)
                    {
                        values.Add("");
                    }

                    var value = cell.Element(ns + "v")?.Value ?? "";
                    if (cell.Attribute("t")?.Value == "s" && int.TryParse(value, out var sharedIndex))
                    {
                        value = sharedIndex >= 0 && sharedIndex < sharedStrings.Count ? sharedStrings[sharedIndex] : "";
                    }

                    values[column] = value.Trim();
                }

                return values;
            })
            .ToList();
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null) return [];

        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        return document.Descendants(ns + "si")
            .Select(item => string.Concat(item.Descendants(ns + "t").Select(text => text.Value)))
            .ToList();
    }

    private static int ColumnIndex(string reference)
    {
        var result = 0;
        foreach (var ch in reference.TakeWhile(char.IsLetter))
        {
            result = result * 26 + ch - 'A' + 1;
        }

        return Math.Max(0, result - 1);
    }

    private static decimal ToDecimal(string value)
    {
        return decimal.TryParse(value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : 0M;
    }

    private static int ToInt(string value)
    {
        return int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) ? result : 0;
    }

    private static DateTime ToDate(string value)
    {
        if (double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var serial))
        {
            return DateTime.FromOADate(serial);
        }

        return DateTime.TryParse(value, CultureInfo.GetCultureInfo("ru-RU"), DateTimeStyles.None, out var date)
            ? date
            : DateTime.Today;
    }

    private static string ToSqlDate(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTime FromSqlDate(string value) => DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
