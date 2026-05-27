using System.Windows;

namespace ShoeStoreApp;

public partial class LoginWindow : Window
{
    private readonly DataStore _store = new();

    public LoginWindow()
    {
        InitializeComponent();
        _store.Load();
        LogoImage.Source = ImageHelper.Load(_store.ImportFile("Icon.png"));
    }

    private void OnLoginClick(object sender, RoutedEventArgs e)
    {
        var user = _store.Authenticate(LoginBox.Text.Trim(), PasswordBox.Password);
        if (user is null)
        {
            MessageBox.Show("Неверный логин или пароль.", "Ошибка входа",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        OpenMain(user);
    }

    private void OnGuestClick(object sender, RoutedEventArgs e) => OpenMain(null);

    private void OpenMain(AppUser? user)
    {
        Hide();
        var main = new MainWindow(_store, user);
        main.ShowDialog();
        Show();
        LoginBox.Clear();
        PasswordBox.Clear();
    }
}
