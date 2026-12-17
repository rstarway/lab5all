using System.Globalization;
using BusinessLogic;
using Prism.Commands;
using Shared;

namespace ViewModels
{
    /// <summary>Подготавливает карточку поступления и передаёт проверенные значения бизнес-логике.</summary>
    public sealed class RecordViewModel : ViewModelBase
    {
        readonly ILogic logic;
        string dateText = "";
        bool saveBlocked;

        /// <summary>Создаёт команды для одного сеанса редактирования.</summary>
        /// <param name="logic">Бизнес-логика журнала поступлений.</param>
        public RecordViewModel(ILogic logic)
        {
            this.logic = logic;
            SaveCommand = new DelegateCommand(Save, () => !saveBlocked);
            CancelCommand = new DelegateCommand(() => CloseRequested?.Invoke());
        }

        /// <summary>Сообщает, что карточку можно закрыть после сохранения или отмены.</summary>
        public event Action? CloseRequested;

        /// <summary>Данные текущей карточки. Изменения попадают в базу только при сохранении.</summary>
        public EditableRecordDto Draft { get; private set; } = new();

        /// <summary>Свободные камеры и собственная камера редактируемой записи.</summary>
        public IReadOnlyList<int> Cells { get; private set; } = Array.Empty<int>();

        /// <summary>Заголовок с идентификатором записи для режима редактирования.</summary>
        public string Title => Draft.ID == 0 ? "Новое поступление" : $"Поступление № {Draft.ID}";

        /// <summary>Показывает, что в базе обнаружены изменения или результат записи неизвестен.</summary>
        public bool NeedsRefresh { get; private set; }

        /// <summary>Текст даты сохраняет незавершённый ввод, в том числе неправильную дату.</summary>
        public string DateText
        {
            get => dateText;
            set
            {
                if (!SetProperty(ref dateText, value))
                    return;

                Draft.Date = DateTime.TryParseExact(value.Trim(), "d.M.yyyy",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) ? date : null;
                if (Draft.Date.HasValue)
                    RaisePropertyChanged(nameof(CalendarDate));
                RaisePropertyChanged(nameof(SelectedDate));
            }
        }

        /// <summary>Месяц календаря при вводе даты с клавиатуры.</summary>
        public DateTime CalendarDate => Draft.Date ?? DateTime.Today;

        /// <summary>Синхронизирует выбор дня в календаре с текстом даты.</summary>
        public DateTime? SelectedDate
        {
            get => Draft.Date;
            set
            {
                if (value != Draft.Date)
                    DateText = value?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";
            }
        }

        /// <summary>Проверяет ввод и сохраняет запись.</summary>
        public DelegateCommand SaveCommand { get; }

        /// <summary>Закрывает окно без записи в базу.</summary>
        public DelegateCommand CancelCommand { get; }

        /// <summary>Создаёт пустую карточку или загружает актуальные данные по идентификатору.</summary>
        /// <param name="id">Идентификатор записи или ноль для добавления.</param>
        /// <param name="ready">Вызывается только после успешной подготовки карточки.</param>
        public void Initialize(int id, Action ready)
        {
            if (id == 0)
            {
                Draft = new EditableRecordDto { Date = DateTime.Today };
            }
            else
            {
                var record = logic.GetById(id);
                if (record == null)
                {
                    BlockSave("Запись уже удалена.");
                    return;
                }

                Draft = RecordMapping.ToDto(record);
            }

            UpdateCells(Draft.Cell);
            if (saveBlocked)
                return;

            Draft.PropertyChanged += (_, _) =>
            {
                if (!saveBlocked)
                    Status = "";
            };
            DateText = Draft.Date?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";
            ready();
        }

        /// <summary>Обновляет доступные камеры, если во время ввода журнал изменился.</summary>
        /// <param name="ownCell">Текущая камера записи в базе или null для новой записи.</param>
        void UpdateCells(int? ownCell)
        {
            var cells = logic.FreeCells();
            if (ownCell.HasValue && !cells.Contains(ownCell.Value))
            {
                cells.Add(ownCell.Value);
                cells.Sort();
            }
            if (cells.Count == 0)
                BlockSave("Все камеры заняты.");

            if (Cells.SequenceEqual(cells))
                return;

            if (Cells.Count > 0)
                NeedsRefresh = true;

            int? selected = Draft.Cell;
            Cells = cells;
            RaisePropertyChanged(nameof(Cells));
            Draft.Cell = selected.HasValue && cells.Contains(selected.Value) ? selected : null;
        }

        /// <summary>Останавливает повторную запись до сверки журнала с базой.</summary>
        /// <param name="message">Причина, по которой продолжить работу с карточкой нельзя.</param>
        void BlockSave(string message)
        {
            saveBlocked = true;
            NeedsRefresh = true;
            Status = message;
        }

        /// <summary>Разбирает ввод и закрывает карточку только после успешного ответа модели.</summary>
        void Save()
        {
            if (saveBlocked)
                return;
            if (!int.TryParse(Draft.Age, out int age))
            {
                Status = "Введите возраст целым числом.";
                return;
            }
            if (Draft.Date is not DateTime date)
            {
                Status = "Укажите существующую дату в формате дд.мм.гггг.";
                return;
            }
            if (Draft.Cell is not int cell)
            {
                Status = "Выберите холодильную камеру.";
                return;
            }

            saveBlocked = true;
            SaveCommand.RaiseCanExecuteChanged();
            try
            {
                string error = Draft.ID == 0
                    ? logic.Add(Draft.Name, age, date, Draft.Cause, cell)
                    : logic.Edit(Draft.ID, Draft.Name, age, date, Draft.Cause, cell);

                if (error != "")
                {
                    var current = Draft.ID == 0 ? null : logic.GetById(Draft.ID);
                    if (Draft.ID != 0 && current == null)
                    {
                        BlockSave("Запись уже удалена.");
                        return;
                    }

                    saveBlocked = false;
                    UpdateCells(current?.Cell);
                    if (!saveBlocked)
                        Status = error;
                    return;
                }

                NeedsRefresh = false;
                Status = "";
            }
            catch (Exception error)
            {
                BlockSave("Закройте карточку и проверьте результат в журнале. " + error.GetBaseException().Message);
                return;
            }
            finally
            {
                SaveCommand.RaiseCanExecuteChanged();
            }

            CloseRequested?.Invoke();
        }
    }
}
