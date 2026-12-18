using BusinessLogic;
using Ninject;
using Shared;

namespace ViewModels
{
    /// <summary>Связывает журнал и карточки с одним экземпляром бизнес-логики.</summary>
    public sealed class ViewModelManager : IDisposable
    {
        readonly IKernel kernel = new StandardKernel(new SimpleConfigModule());
        readonly Dictionary<int, RecordViewModel> cards = new();
        RecordsViewModel? records;

        /// <summary>Передаёт готовую модель и модель её владельца. У журнала владельца нет.</summary>
        public event Action<ViewModelBase, ViewModelBase?>? Ready;

        /// <summary>Готовит журнал при первом обращении и возвращает его при повторном.</summary>
        /// <param name="confirmDelete">Функция подтверждения удаления, предоставленная представлением.</param>
        public void Start(Func<EditableRecordDto, bool> confirmDelete)
        {
            if (records != null)
            {
                Ready?.Invoke(records, null);
                return;
            }

            records = new RecordsViewModel(kernel.Get<ILogic>(), confirmDelete);
            records.RecordRequested += OpenRecord;
            records.Initialize(() => Ready?.Invoke(records, null));
        }

        /// <summary>Сохраняет черновик, пока пользователь не закрыл его карточку.</summary>
        /// <param name="id">Идентификатор записи или ноль для нового поступления.</param>
        void OpenRecord(int id)
        {
            if (records == null)
                return;

            try
            {
                if (cards.TryGetValue(id, out var card))
                {
                    Ready?.Invoke(card, records);
                }
                else
                {
                    card = new RecordViewModel(kernel.Get<ILogic>());
                    card.Initialize(id, () =>
                    {
                        cards.Add(id, card);
                        Ready?.Invoke(card, records);
                    });
                }

                if (card.NeedsRefresh && !cards.ContainsKey(id))
                    records.Reload(card.SaveCommand.CanExecute() ? null : card.Status);
            }
            catch (Exception error)
            {
                cards.Remove(id);
                records.Reload("Не удалось открыть карточку. " + error.GetBaseException().Message);
            }
        }

        /// <summary>После закрытия карточки освобождает её черновик для следующего открытия.</summary>
        /// <param name="model">Модель закрытого окна.</param>
        public void Release(ViewModelBase model)
        {
            if (model is RecordViewModel card &&
                cards.TryGetValue(card.Draft.ID, out var current) && current == card)
                cards.Remove(card.Draft.ID);
        }

        /// <summary>Отписывает журнал от событий и освобождает контейнер зависимостей.</summary>
        public void Dispose()
        {
            if (records != null)
            {
                records.RecordRequested -= OpenRecord;
                records.Dispose();
            }
            cards.Clear();
            kernel.Dispose();
        }
    }
}
