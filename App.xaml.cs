using System.Windows;

namespace ShoeStoreApp;

public partial class App : Application
{
    private void OnStartup(object sender, StartupEventArgs e)
    {
        if (e.Args.Contains("--check-data"))
        {
            var store = new DataStore();
            store.Load();
            Console.WriteLine(
                $"SQLite OK: roles={store.Data.Roles.Count}, users={store.Data.Users.Count}, " +
                $"products={store.Data.Products.Count}, orders={store.Data.Orders.Count}, " +
                $"orderItems={store.Data.OrderItems.Count}");
            Shutdown();
            return;
        }

        var login = new LoginWindow();
        login.Show();
    }
}
