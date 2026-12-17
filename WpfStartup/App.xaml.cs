using System.Windows;
using WpfView;

namespace WpfStartup
{
    /// <summary>Точка входа оконного приложения.</summary>
    public partial class App : Application
    {
        ViewManager? views;

        /// <summary>Передаёт управление менеджеру окон после запуска WPF.</summary>
        /// <param name="e">Аргументы запуска приложения.</param>
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            try
            {
                views = new ViewManager();
                views.Start();
            }
            catch (Exception error)
            {
                MessageBox.Show(error.GetBaseException().Message, "Не удалось открыть журнал",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        /// <summary>Освобождает зависимости после закрытия главного окна.</summary>
        /// <param name="e">Данные о завершении приложения.</param>
        protected override void OnExit(ExitEventArgs e)
        {
            views?.Dispose();
            base.OnExit(e);
        }
    }
}
