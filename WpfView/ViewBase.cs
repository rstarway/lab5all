using System.Windows;
using ViewModels;

namespace WpfView
{
    /// <summary>Общая основа окон журнала и карточки поступления.</summary>
    public class ViewBase : Window
    {
        /// <summary>Подключает к привязкам окна уже подготовленную модель представления.</summary>
        /// <param name="model">Модель, переданная менеджером после инициализации.</param>
        internal void Bind(ViewModelBase model)
        {
            DataContext = model;
        }
    }
}
