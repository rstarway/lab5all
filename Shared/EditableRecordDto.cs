using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Shared
{
    /// <summary>Строка журнала или отдельная копия данных для редактирования в WPF.</summary>
    public sealed class EditableRecordDto : INotifyPropertyChanged
    {
        string name = "";
        string age = "";
        string cause = "";
        DateTime? date;
        int? cell;

        /// <summary>Идентификатор записи в базе. Ноль соответствует новой записи.</summary>
        public int ID { get; init; }

        /// <summary>ФИО умершего.</summary>
        public string Name
        {
            get => name;
            set => Set(ref name, value);
        }

        /// <summary>Ввод возраста до проверки. Пустое поле отличается от нулевого возраста.</summary>
        public string Age
        {
            get => age;
            set => Set(ref age, value);
        }

        /// <summary>Дата поступления или пустое значение, если дату ещё не выбрали.</summary>
        public DateTime? Date
        {
            get => date;
            set => Set(ref date, value);
        }

        /// <summary>Причина смерти.</summary>
        public string Cause
        {
            get => cause;
            set => Set(ref cause, value);
        }

        /// <summary>Номер выбранной холодильной камеры.</summary>
        public int? Cell
        {
            get => cell;
            set => Set(ref cell, value);
        }

        /// <summary>Уведомляет привязанные элементы управления об изменении поля.</summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>Меняет значение и уведомляет представление только при фактическом изменении.</summary>
        /// <typeparam name="T">Тип поля записи.</typeparam>
        /// <param name="field">Поле, в котором хранится значение.</param>
        /// <param name="value">Новое значение.</param>
        /// <param name="property">Имя свойства, из которого вызван метод.</param>
        void Set<T>(ref T field, T value, [CallerMemberName] string property = "")
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
