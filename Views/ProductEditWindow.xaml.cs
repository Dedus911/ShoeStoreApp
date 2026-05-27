using System.Globalization;
using System.Windows;

namespace ShoeStoreApp;

public partial class ProductEditWindow : Window
{
    private readonly Product? _source;
    private readonly DataStore _store;

    public Product Product { get; private set; } = new();

    public ProductEditWindow(Product? source, DataStore store)
    {
        InitializeComponent();
        _source = source;
        _store = store;

        Title = source is null ? "Добавление товара" : "Редактирование товара";

        if (source is not null)
        {
            Fill(source);
        }
    }

    private void Fill(Product product)
    {
        ArticleBox.Text = product.Article;
        ArticleBox.IsEnabled = false;
        NameBox.Text = product.Name;
        UnitBox.Text = _store.UnitName(product.UnitId);
        PriceBox.Text = product.Price.ToString(CultureInfo.InvariantCulture);
        SupplierBox.Text = _store.SupplierName(product.SupplierId);
        ManufacturerBox.Text = _store.ManufacturerName(product.ManufacturerId);
        CategoryBox.Text = _store.CategoryName(product.CategoryId);
        DiscountBox.Text = product.Discount.ToString(CultureInfo.InvariantCulture);
        StockBox.Text = product.Stock.ToString(CultureInfo.InvariantCulture);
        DescriptionBox.Text = product.Description;
        PhotoBox.Text = product.Photo;
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ArticleBox.Text) || string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show("Заполните артикул и наименование.");
            return;
        }

        if (_source is null &&
            _store.Data.Products.Any(p =>
                p.Article.Equals(ArticleBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show("Товар с таким артикулом уже существует.");
            return;
        }

        if (!TryParseDecimal(PriceBox.Text, out var price) ||
            !TryParseDecimal(DiscountBox.Text, out var discount) ||
            !int.TryParse(StockBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var stock))
        {
            MessageBox.Show("Проверьте числовые поля: цена, скидка и количество на складе.");
            return;
        }

        Product = _source ?? new Product();
        Product.Article = ArticleBox.Text.Trim();
        Product.Name = NameBox.Text.Trim();
        Product.UnitId = _store.EnsureUnit(UnitBox.Text);
        Product.Price = price;
        Product.SupplierId = _store.EnsureSupplier(SupplierBox.Text);
        Product.ManufacturerId = _store.EnsureManufacturer(ManufacturerBox.Text);
        Product.CategoryId = _store.EnsureCategory(CategoryBox.Text);
        Product.Discount = discount;
        Product.Stock = stock;
        Product.Description = DescriptionBox.Text.Trim();
        Product.Photo = PhotoBox.Text.Trim();

        DialogResult = true;
    }

    private static bool TryParseDecimal(string text, out decimal value)
    {
        return decimal.TryParse(text.Replace(',', '.'), NumberStyles.Any,
            CultureInfo.InvariantCulture, out value);
    }
}
