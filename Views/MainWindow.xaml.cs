using System.Windows;
using System.Windows.Controls;

namespace ShoeStoreApp;

public partial class MainWindow : Window
{
    private readonly DataStore _store;
    private readonly AppUser? _user;

    private static readonly string[] SortOptions =
    [
        "Без сортировки",
        "Цена по возрастанию",
        "Цена по убыванию",
        "Скидка по убыванию"
    ];

    public MainWindow(DataStore store, AppUser? user)
    {
        InitializeComponent();
        _store = store;
        _user = user;

        LogoImage.Source = ImageHelper.Load(_store.ImportFile("Icon.png"));
        UserInfoText.Text = user is null
            ? "Гость"
            : $"{user.FullName} ({_store.RoleName(user)})";

        SetupPermissions();
        SetupFilters();
        RefreshProducts();
        RefreshOrders();
    }

    private void SetupPermissions()
    {
        var isAdmin = IsAdmin;
        var canViewOrders = IsAdmin || IsManager;

        // Вкладка заказов
        OrdersTab.Visibility = canViewOrders ? Visibility.Visible : Visibility.Collapsed;

        // Фильтры товаров — для менеджера и администратора
        SearchBox.Visibility = CanFilterProducts ? Visibility.Visible : Visibility.Collapsed;
        CategoryBox.Visibility = CanFilterProducts ? Visibility.Visible : Visibility.Collapsed;
        SortBox.Visibility = CanFilterProducts ? Visibility.Visible : Visibility.Collapsed;

        // Кнопки администратора
        AddProductButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        EditProductButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        DeleteProductButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;

        AddOrderButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        EditOrderButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        DeleteOrderButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetupFilters()
    {
        if (!CanFilterProducts)
        {
            return;
        }

        CategoryBox.Items.Add("Все категории");
        foreach (var name in _store.Data.Categories.Select(c => c.Name).Order())
        {
            CategoryBox.Items.Add(name);
        }
        CategoryBox.SelectedIndex = 0;

        foreach (var option in SortOptions)
        {
            SortBox.Items.Add(option);
        }
        SortBox.SelectedIndex = 0;
    }

    private void OnProductFilterChanged(object sender, RoutedEventArgs e) => RefreshProducts();

    private void RefreshProducts()
    {
        IEnumerable<ProductRow> products = _store.ProductRows();

        if (CanFilterProducts)
        {
            var search = SearchBox.Text.Trim();
            if (search.Length > 0)
            {
                products = products.Where(p =>
                    p.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.Description.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.Article.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            if (CategoryBox.SelectedIndex > 0)
            {
                var category = CategoryBox.SelectedItem?.ToString();
                products = products.Where(p => p.Category == category);
            }

            products = SortBox.SelectedIndex switch
            {
                1 => products.OrderBy(p => p.Price),
                2 => products.OrderByDescending(p => p.Price),
                3 => products.OrderByDescending(p => p.Discount),
                _ => products
            };
        }

        ProductsGrid.ItemsSource = products.ToList();
    }

    private void RefreshOrders()
    {
        OrdersGrid.ItemsSource = _store.OrderRows();
    }

    private void OnAddProductClick(object sender, RoutedEventArgs e) => EditProduct(null);

    private void OnEditProductClick(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is ProductRow row)
        {
            EditProduct(row.Source);
        }
    }

    private void OnDeleteProductClick(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not ProductRow row)
        {
            return;
        }

        var product = row.Source;
        if (_store.Data.OrderItems.Any(item => item.ProductArticle == product.Article))
        {
            MessageBox.Show(
                "Нельзя удалить товар, который уже используется в заказах.",
                "Удаление товара", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show($"Удалить товар {product.Article}?", "Подтверждение",
                MessageBoxButton.YesNo) != MessageBoxResult.Yes)
        {
            return;
        }

        _store.Data.Products.Remove(product);
        _store.Save();
        RefreshProducts();
    }

    private void EditProduct(Product? product)
    {
        var dialog = new ProductEditWindow(product, _store) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (product is null)
        {
            _store.Data.Products.Add(dialog.Product);
        }

        _store.Save();
        RefreshProducts();
    }

    private void OnAddOrderClick(object sender, RoutedEventArgs e) => EditOrder(null);

    private void OnEditOrderClick(object sender, RoutedEventArgs e)
    {
        if (OrdersGrid.SelectedItem is OrderRow row)
        {
            EditOrder(row.Source);
        }
    }

    private void OnDeleteOrderClick(object sender, RoutedEventArgs e)
    {
        if (OrdersGrid.SelectedItem is not OrderRow row)
        {
            return;
        }

        if (MessageBox.Show($"Удалить заказ {row.Number}?", "Подтверждение",
                MessageBoxButton.YesNo) != MessageBoxResult.Yes)
        {
            return;
        }

        _store.Data.Orders.Remove(row.Source);
        _store.Data.OrderItems.RemoveAll(item => item.OrderNumber == row.Number);
        _store.Save();
        RefreshOrders();
    }

    private void EditOrder(Order? order)
    {
        var dialog = new OrderEditWindow(order, _store) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (order is null)
        {
            _store.Data.Orders.Add(dialog.Order);
        }

        _store.ReplaceOrderItems(dialog.Order.Number, dialog.Items);
        _store.Save();
        RefreshOrders();
    }

    private bool IsAdmin =>
        _store.RoleName(_user).Contains("Администратор", StringComparison.OrdinalIgnoreCase);

    private bool IsManager =>
        _store.RoleName(_user).Contains("Менеджер", StringComparison.OrdinalIgnoreCase);

    private bool CanFilterProducts => IsAdmin || IsManager;
}
