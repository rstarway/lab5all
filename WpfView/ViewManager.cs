using System.Windows;
using Shared;
using ViewModels;

namespace WpfView
{
    /// <summary>Показывает окна по сигналам готовности моделей представления.</summary>
    public sealed class ViewManager : IDisposable
    {
        readonly ViewModelManager models = new();
        readonly Func<ViewModelBase, ViewBase> createView;
        readonly Dictionary<ViewModelBase, ViewBase> views = new();

        /// <summary>Подписывается на общий сигнал готовности до загрузки журнала.</summary>
        /// <param name="createView">Создаёт окно для модели при первом обращении.</param>
        public ViewManager(Func<ViewModelBase, ViewBase> createView)
        {
            this.createView = createView;
            models.Ready += ShowView;
        }

        /// <summary>Запускает подготовку данных главного окна.</summary>
        public void Start()
        {
            models.Start(ConfirmDelete);
        }

        /// <summary>Находит окно по модели. Скрытое окно сохраняет свои привязки до закрытия.</summary>
        /// <param name="model">Подготовленная модель представления.</param>
        /// <returns>Существующее окно или вновь созданное с установленным контекстом данных.</returns>
        ViewBase GetView(ViewModelBase model)
        {
            if (views.TryGetValue(model, out var view))
                return view;

            view = createView(model);
            view.Bind(model);
            views.Add(model, view);
            model.CloseRequested += view.Close;
            view.Closed += (_, _) =>
            {
                model.CloseRequested -= view.Close;
                views.Remove(model);
                models.Release(model);
            };
            return view;
        }

        /// <summary>Возвращает фокус открытому окну или показывает его, если оно скрыто.</summary>
        /// <param name="model">Модель открываемого окна.</param>
        /// <param name="owner">Модель владельца диалога или null для главного окна.</param>
        void ShowView(ViewModelBase model, ViewModelBase? owner)
        {
            var view = GetView(model);
            if (view.WindowState == WindowState.Minimized)
                view.WindowState = WindowState.Normal;

            if (view.IsVisible)
            {
                view.Activate();
                return;
            }

            if (owner == null)
            {
                Application.Current.MainWindow = view;
                view.Show();
            }
            else
            {
                view.Owner = views[owner];
                view.ShowDialog();
            }
        }

        /// <summary>Показывает имя и номер удаляемой записи.</summary>
        /// <param name="record">Запись, выбранная в журнале.</param>
        /// <returns>Истина, если пользователь подтвердил удаление.</returns>
        bool ConfirmDelete(EditableRecordDto record)
        {
            string name = record.Name.Length > 100 ? record.Name[..100] + "…" : record.Name;
            return MessageBox.Show(Application.Current.MainWindow, $"Удалить запись № {record.ID} ({name})?",
                "Удаление записи", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        /// <summary>Отключает обработчики оставшихся окон и освобождает модели представления.</summary>
        public void Dispose()
        {
            models.Ready -= ShowView;
            foreach (var pair in views)
                pair.Key.CloseRequested -= pair.Value.Close;
            views.Clear();
            models.Dispose();
        }
    }
}
