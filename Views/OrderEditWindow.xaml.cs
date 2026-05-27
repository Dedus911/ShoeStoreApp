using System.Windows;

namespace ShoeStoreApp;

public partial class OrderEditWindow : Window
{
    private readonly Order? _source;
    private readonly DataStore _store;

    public Order Order { get; private set; } = new();
    public List<OrderItem> Items { get; private set; } = [];

    public OrderEditWindow(Order? source, DataStore store)
    {
        InitializeComponent();
        _source = source;
        _store = store;

        Title = source is null ? "Добавление заказа" : "Редактирование заказа";

        PickupBox.ItemsSource = store.Data.PickupPoints;
        if (store.Data.PickupPoints.Count > 0)
        {
            PickupBox.SelectedIndex = 0;
        }

        foreach (var status in store.Data.OrderStatuses.Select(s => s.Name))
        {
            StatusBox.Items.Add(status);
        }

        if (source is not null)
        {
            Fill(source);
        }
        else
        {
            var nextNumber = store.Data.Orders.Count == 0
                ? 1
                : store.Data.Orders.Max(o => o.Number) + 1;
            NumberBox.Text = nextNumber.ToString();
            StatusBox.Text = "Новый";
            OrderDatePicker.SelectedDate = DateTime.Today;
            DeliveryDatePicker.SelectedDate = DateTime.Today;
        }
    }

    private void Fill(Order order)
    {
        NumberBox.Text = order.Number.ToString();
        NumberBox.IsEnabled = false;
        ItemsBox.Text = string.Join(", ",
            _store.ItemsForOrder(order.Number).Select(i => $"{i.ProductArticle}, {i.Quantity}"));
        OrderDatePicker.SelectedDate = order.OrderDate;
        DeliveryDatePicker.SelectedDate = order.DeliveryDate;
        PickupBox.SelectedItem = _store.Data.PickupPoints.FirstOrDefault(p => p.Id == order.PickupPointId);
        ClientBox.Text = order.ClientName;
        CodeBox.Text = order.ReceiptCode;
        StatusBox.Text = _store.StatusName(order.StatusId);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(NumberBox.Text, out var number))
        {
            MessageBox.Show("Укажите корректный номер заказа.");
            return;
        }

        var items = ParseItems(number, ItemsBox.Text);
        if (items.Count == 0)
        {
            MessageBox.Show("Укажите состав заказа в формате: А112Т4, 2, F635R4, 1");
            return;
        }

        var missingArticle = items
            .FirstOrDefault(i => _store.Data.Products.All(p => p.Article != i.ProductArticle))
            ?.ProductArticle;

        if (missingArticle is not null)
        {
            MessageBox.Show($"Товар с артикулом {missingArticle} не найден.");
            return;
        }

        if (_source is null && _store.Data.Orders.Any(o => o.Number == number))
        {
            MessageBox.Show("Заказ с таким номером уже существует.");
            return;
        }

        var clientName = ClientBox.Text.Trim();
        var client = _store.Data.Users.FirstOrDefault(u =>
            u.FullName.Equals(clientName, StringComparison.OrdinalIgnoreCase));

        var orderDate = OrderDatePicker.SelectedDate ?? DateTime.Today;
        var deliveryDate = DeliveryDatePicker.SelectedDate ?? DateTime.Today;
        var pickupId = PickupBox.SelectedItem is PickupPoint point ? point.Id : 1;

        Order = _source ?? new Order();
        Order.Number = number;
        Order.OrderDate = orderDate;
        Order.DeliveryDate = deliveryDate;
        Order.PickupPointId = pickupId;
        Order.ClientUserId = client?.Id;
        Order.ClientName = clientName;
        Order.ReceiptCode = CodeBox.Text.Trim();
        Order.StatusId = _store.EnsureStatus(StatusBox.Text);
        Items = items;

        DialogResult = true;
    }

    private static List<OrderItem> ParseItems(int orderNumber, string value)
    {
        var parts = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var result = new List<OrderItem>();

        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            if (int.TryParse(parts[i + 1], out var quantity) && quantity > 0)
            {
                result.Add(new OrderItem
                {
                    OrderNumber = orderNumber,
                    ProductArticle = parts[i],
                    Quantity = quantity
                });
            }
        }

        return result;
    }
}
