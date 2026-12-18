using System.Windows;
using ViewModels;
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
                views = new ViewManager(CreateView);
                views.Start();
            }
            catch (Exception error)
            {
                MessageBox.Show(error.GetBaseException().Message, "Не удалось открыть журнал",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
            }
        }

        /// <summary>Сопоставляет модели представления с окнами приложения.</summary>
        /// <param name="model">Модель, для которой ещё нет открытого окна.</param>
        /// <returns>Окно, которому менеджер назначит контекст данных.</returns>
        static ViewBase CreateView(ViewModelBase model)
        {
            return model switch
            {
                RecordsViewModel => new RecordsWindow(),
                RecordViewModel => new RecordWindow(),
                _ => throw new ArgumentException("Для модели не задано окно.", nameof(model))
            };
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
