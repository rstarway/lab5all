using System.ComponentModel;
using BusinessLogic;
using Prism.Commands;
using Shared;

namespace ViewModels
{
    /// <summary>Управляет журналом поступлений, поиском и показом занятости камер.</summary>
    public sealed class RecordsViewModel : ViewModelBase, IDisposable
    {
        readonly ILogic logic;
        readonly Func<EditableRecordDto, bool> confirmDelete;
        EditableRecordDto? selectedRecord;
        string query = "";

        /// <summary>Подключает команды журнала и подписывается на изменения в модели.</summary>
        /// <param name="logic">Общая для журнала и карточки бизнес-логика.</param>
        /// <param name="confirmDelete">Запрашивает подтверждение удаления выбранной записи.</param>
        public RecordsViewModel(ILogic logic, Func<EditableRecordDto, bool> confirmDelete)
        {
            this.logic = logic;
            this.confirmDelete = confirmDelete;
            AddCommand = new DelegateCommand(() => RecordRequested?.Invoke(0), () => Free.Count > 0);
            EditCommand = new DelegateCommand(Edit, () => SelectedRecord != null);
            DeleteCommand = new DelegateCommand(Delete, () => SelectedRecord != null);
            SearchCommand = new DelegateCommand(Search);
            ShowAllCommand = new DelegateCommand(() => Reload());
            logic.RecordsChanged += Refresh;
        }

        /// <summary>Запрашивает карточку по ID. Ноль открывает новую запись.</summary>
        public event Action<int>? RecordRequested;

        /// <summary>Все поступления или результат последнего поиска.</summary>
        public BindingList<EditableRecordDto> Records { get; private set; } = new();

        /// <summary>Строка, выбранная для редактирования или удаления.</summary>
        public EditableRecordDto? SelectedRecord
        {
            get => selectedRecord;
            set
            {
                if (SetProperty(ref selectedRecord, value))
                {
                    EditCommand.RaiseCanExecuteChanged();
                    DeleteCommand.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>Часть причины смерти для поиска по всему журналу.</summary>
        public string Query
        {
            get => query;
            set => SetProperty(ref query, value);
        }

        /// <summary>Номера занятых камер во всём журнале.</summary>
        public IReadOnlyList<int> Busy { get; private set; } = Array.Empty<int>();

        /// <summary>Номера свободных камер независимо от фильтра.</summary>
        public IReadOnlyList<int> Free { get; private set; } = Array.Empty<int>();

        /// <summary>Общее количество холодильных камер.</summary>
        public int TotalCells { get; private set; }

        /// <summary>Открывает пустую карточку, если есть свободные камеры.</summary>
        public DelegateCommand AddCommand { get; }

        /// <summary>Запрашивает карточку выбранного поступления.</summary>
        public DelegateCommand EditCommand { get; }

        /// <summary>Удаляет запись после подтверждения.</summary>
        public DelegateCommand DeleteCommand { get; }

        /// <summary>Ищет записи по причине смерти.</summary>
        public DelegateCommand SearchCommand { get; }

        /// <summary>Сбрасывает фильтр и заново загружает журнал и данные о камерах.</summary>
        public DelegateCommand ShowAllCommand { get; }

        /// <summary>Загружает данные до создания главного окна.</summary>
        /// <param name="ready">Уведомляет менеджер о готовности журнала.</param>
        public void Initialize(Action ready)
        {
            Load();
            ready();
        }

        /// <summary>Загружает данные при открытии или явном обновлении журнала.</summary>
        void Load()
        {
            Refresh(new RecordSnapshot(logic.GetAll(), logic.BusyCells(), logic.FreeCells(), logic.Cells));
        }

        /// <summary>Обновляет таблицу и камеры из одного снимка после изменения данных.</summary>
        /// <param name="snapshot">Состояние журнала, переданное моделью.</param>
        void Refresh(RecordSnapshot snapshot)
        {
            TotalCells = snapshot.Cells;
            RaisePropertyChanged(nameof(TotalCells));
            Busy = snapshot.Busy;
            Free = snapshot.Free;
            RaisePropertyChanged(nameof(Busy));
            RaisePropertyChanged(nameof(Free));
            AddCommand.RaiseCanExecuteChanged();

            Query = "";
            SetRecords(snapshot.Records.ConvertAll(RecordMapping.ToDto));
            Status = Free.Count == 0 ? "Все камеры заняты" : $"Записей в журнале: {Records.Count}";
        }

        /// <summary>Снимает выделение, чтобы команда не использовала строку из старого списка.</summary>
        /// <param name="rows">Строки, которые нужно показать в таблице.</param>
        void SetRecords(List<EditableRecordDto> rows)
        {
            SelectedRecord = null;
            Records = new BindingList<EditableRecordDto>(rows);
            RaisePropertyChanged(nameof(Records));
        }

        /// <summary>Ищет по всей базе, сохраняя общую статистику камер.</summary>
        void Search()
        {
            if (string.IsNullOrWhiteSpace(Query))
            {
                Reload();
                return;
            }

            try
            {
                SetRecords(logic.FindByCause(Query).ConvertAll(RecordMapping.ToDto));
                Status = $"Найдено записей: {Records.Count}";
            }
            catch (Exception error)
            {
                Status = "Поиск не выполнен. " + error.GetBaseException().Message;
            }
        }

        /// <summary>Передаёт менеджеру идентификатор выбранной строки.</summary>
        void Edit()
        {
            if (SelectedRecord != null)
                RecordRequested?.Invoke(SelectedRecord.ID);
        }

        /// <summary>Удаляет подтверждённую запись. Успешное удаление обновит журнал через событие.</summary>
        void Delete()
        {
            EditableRecordDto? record = SelectedRecord;
            if (record == null || !confirmDelete(record))
                return;

            try
            {
                if (!logic.Delete(record.ID))
                    Reload("Запись уже удалена.");
            }
            catch (Exception error)
            {
                Reload("Проверьте результат удаления. " + error.GetBaseException().Message);
            }
        }

        /// <summary>Перечитывает журнал по запросу пользователя или после сбоя операции.</summary>
        /// <param name="message">Сообщение о причине обновления, если оно вызвано ошибкой.</param>
        internal void Reload(string? message = null)
        {
            SelectedRecord = null;
            try
            {
                Load();
                if (message != null)
                    Status = message;
            }
            catch (Exception error)
            {
                Status = $"Не удалось обновить журнал. {error.GetBaseException().Message}";
            }
        }

        /// <summary>Прекращает приём уведомлений после закрытия журнала.</summary>
        public void Dispose()
        {
            logic.RecordsChanged -= Refresh;
        }
    }
}
