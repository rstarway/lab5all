using Prism.Mvvm;

namespace ViewModels
{
    /// <summary>Общие уведомления об изменениях свойств и сообщение для пользователя.</summary>
    public abstract class ViewModelBase : BindableBase
    {
        string status = "";

        /// <summary>Сообщает менеджеру, что связанное окно можно закрыть.</summary>
        public event Action? CloseRequested;

        /// <summary>Запрашивает закрытие окна после завершения работы с данными.</summary>
        protected void RequestClose()
        {
            CloseRequested?.Invoke();
        }

        /// <summary>Результат последней операции или причина, по которой она не выполнена.</summary>
        public string Status
        {
            get => status;
            protected set => SetProperty(ref status, value);
        }
    }
}
