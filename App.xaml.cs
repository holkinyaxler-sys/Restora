using System.Windows;
namespace Restora
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var auth = new AuthWindow();
            MainWindow = auth;
            auth.Show();
            DispatcherUnhandledException += (s, args) =>
            {
                MessageBox.Show("Произошла непредвиденная ошибка: " + args.Exception.Message,
                    "Restora", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };
        }
    }
}
