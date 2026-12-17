using System.Windows;
using Shared;
using ViewModels;

namespace WpfView
{
    /// <summary>Открывает окна по сигналам готовности соответствующих моделей представления.</summary>
    public sealed class ViewManager : IDisposable
    {
        readonly ViewModelManager models = new();
        RecordsWindow? journal;

        /// <summary>Подписывается на события до загрузки журнала.</summary>
        public ViewManager()
        {
            models.RecordsReady += ShowJournal;
            models.RecordReady += ShowCard;
        }

        /// <summary>Запускает подготовку данных главного окна.</summary>
        public void Start()
        {
            models.Start(ConfirmDelete);
        }

        /// <summary>Назначает журнал главным окном приложения.</summary>
        /// <param name="model">Модель с загруженным журналом и списками камер.</param>
        void ShowJournal(RecordsViewModel model)
        {
            journal = new RecordsWindow();
            journal.Bind(model);
            Application.Current.MainWindow = journal;
            journal.Show();
        }

        /// <summary>Открывает карточку модально, чтобы до её закрытия нельзя было сменить запись.</summary>
        /// <param name="model">Модель текущей карточки.</param>
        void ShowCard(RecordViewModel model)
        {
            var card = new RecordWindow { Owner = journal };
            card.Bind(model);
            model.CloseRequested += card.Close;
            try
            {
                card.ShowDialog();
            }
            finally
            {
                model.CloseRequested -= card.Close;
            }
        }

        /// <summary>Показывает имя и номер удаляемой записи.</summary>
        /// <param name="record">Запись, выбранная в журнале.</param>
        /// <returns>Истина, если пользователь подтвердил удаление.</returns>
        bool ConfirmDelete(EditableRecordDto record)
        {
            string name = record.Name.Length > 100 ? record.Name[..100] + "…" : record.Name;
            return MessageBox.Show(journal, $"Удалить запись № {record.ID} ({name})?",
                "Удаление записи", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        /// <summary>Отключает обработчики окон и освобождает модели представления.</summary>
        public void Dispose()
        {
            models.RecordsReady -= ShowJournal;
            models.RecordReady -= ShowCard;
            models.Dispose();
        }
    }
}
