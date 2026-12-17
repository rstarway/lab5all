using Model;
using Shared;

namespace ViewModels
{
    /// <summary>Преобразование записей из бизнес-логики в данные для привязок WPF.</summary>
    internal static class RecordMapping
    {
        /// <summary>Копирует поля записи, чтобы при редактировании не менять исходный объект.</summary>
        /// <param name="record">Запись, полученная от бизнес-логики.</param>
        /// <returns>Независимая копия с тем же идентификатором.</returns>
        internal static EditableRecordDto ToDto(Record record)
        {
            return new EditableRecordDto
            {
                ID = record.ID,
                Name = record.Name,
                Age = record.Age.ToString(),
                Date = record.Date,
                Cause = record.Cause,
                Cell = record.Cell
            };
        }
    }
}
