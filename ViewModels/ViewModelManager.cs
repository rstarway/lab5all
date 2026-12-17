using BusinessLogic;
using Ninject;
using Shared;

namespace ViewModels
{
    /// <summary>Связывает журнал и карточку с одним экземпляром бизнес-логики.</summary>
    public sealed class ViewModelManager : IDisposable
    {
        readonly IKernel kernel = new StandardKernel(new SimpleConfigModule());
        RecordsViewModel? records;

        /// <summary>Передаёт подготовленную модель главного окна.</summary>
        public event Action<RecordsViewModel>? RecordsReady;

        /// <summary>Передаёт подготовленную модель карточки.</summary>
        public event Action<RecordViewModel>? RecordReady;

        /// <summary>Создаёт журнал после подключения обработчиков готовности.</summary>
        /// <param name="confirmDelete">Функция подтверждения удаления, предоставленная представлением.</param>
        public void Start(Func<EditableRecordDto, bool> confirmDelete)
        {
            if (records != null)
                throw new InvalidOperationException("Журнал уже открыт.");

            records = new RecordsViewModel(kernel.Get<ILogic>(), confirmDelete);
            records.RecordRequested += OpenRecord;
            records.Initialize(() => RecordsReady?.Invoke(records));
        }

        /// <summary>Готовит новую карточку для каждого запроса из журнала.</summary>
        /// <param name="id">Идентификатор существующей записи или ноль для новой.</param>
        void OpenRecord(int id)
        {
            if (records == null)
                return;

            var card = new RecordViewModel(kernel.Get<ILogic>());
            try
            {
                card.Initialize(id, () => RecordReady?.Invoke(card));
                if (card.NeedsRefresh)
                    records.Reload(card.SaveCommand.CanExecute() ? null : card.Status);
            }
            catch (Exception error)
            {
                records.Reload("Не удалось открыть карточку. " + error.GetBaseException().Message);
            }
        }

        /// <summary>Отписывает журнал от событий и освобождает контейнер зависимостей.</summary>
        public void Dispose()
        {
            if (records != null)
            {
                records.RecordRequested -= OpenRecord;
                records.Dispose();
            }
            kernel.Dispose();
        }
    }
}
