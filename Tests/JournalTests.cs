using BusinessLogic;
using DataAccessLayer;
using Record = Model.Record;
using ViewModels;
using Xunit;

namespace Tests
{
    /// <summary>Проверки карточки и журнала с настоящей бизнес-логикой и временной SQLite.</summary>
    public sealed class JournalTests : IClassFixture<TestDatabase>
    {
        readonly Logic logic;

        /// <summary>Начинает каждый сценарий с пустого журнала.</summary>
        /// <param name="database">Тестовая база для этого класса.</param>
        public JournalTests(TestDatabase database)
        {
            database.Clear();
            var reader = new DapperReadRepository();
            var repository = new Repository<Record>(reader, new DapperWriteRepository());
            logic = new Logic(repository, new CellService(reader), new RecordValidator());
        }

        /// <summary>Создаёт подготовленную карточку для проверки ввода и команд.</summary>
        /// <param name="id">Номер записи или ноль для добавления.</param>
        /// <returns>Карточка, сообщившая о готовности.</returns>
        RecordViewModel Open(int id = 0)
        {
            var card = new RecordViewModel(logic);
            int signals = 0;
            card.Initialize(id, () => signals++);
            Assert.Equal(1, signals);
            return card;
        }

        /// <summary>Принимает готовые модели вместо окон WPF и проверяет владельца карточки.</summary>
        /// <param name="manager">Менеджер текущего теста.</param>
        /// <param name="showCard">Действия с подготовленной карточкой.</param>
        /// <returns>Модель открытого журнала.</returns>
        static RecordsViewModel StartJournal(ViewModelManager manager, Action<RecordViewModel> showCard)
        {
            RecordsViewModel? journal = null;
            manager.Ready += (model, owner) =>
            {
                if (owner == null)
                {
                    journal = Assert.IsType<RecordsViewModel>(model);
                    return;
                }

                Assert.Same(journal, owner);
                showCard(Assert.IsType<RecordViewModel>(model));
            };

            manager.Start(_ => true);
            Assert.NotNull(journal);
            return journal;
        }

        /// <summary>Проверяет порядок сигналов менеджера, общий экземпляр логики и запись через EF.</summary>
        [Fact]
        public void ManagersOpenPreparedCardsAndRefreshJournalOnce()
        {
            using var manager = new ViewModelManager();
            int opened = 0;
            int updates = 0;
            var journal = StartJournal(manager, card =>
            {
                card.CloseRequested += () => manager.Release(card);
                opened++;
                Assert.NotEmpty(card.Cells);
                if (opened == 1)
                {
                    Assert.Equal(0, card.Draft.ID);
                    card.Draft.Name = " Иванов ";
                    card.Draft.Age = "0";
                    card.Draft.Cell = 2;
                    card.Draft.Cause = " Травма ";
                    card.DateText = "01.01.1900";
                }
                else
                {
                    Assert.True(card.Draft.ID > 0);
                    Assert.Equal("Иванов", card.Draft.Name);
                    card.Draft.Cell = 3;
                }
                card.SaveCommand.Execute();
                Assert.Empty(card.Status);
            });
            Assert.Empty(journal.Records);
            Assert.Equal(10, journal.Free.Count);
            journal.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(journal.Records))
                    updates++;
            };
            journal.AddCommand.Execute();
            journal.SelectedRecord = Assert.Single(journal.Records);
            Assert.Equal(2, Assert.Single(journal.Busy));
            Assert.Equal("Травма", journal.SelectedRecord.Cause);
            Assert.Equal(new DateTime(1900, 1, 1), journal.SelectedRecord.Date);
            journal.EditCommand.Execute();
            Assert.Equal(2, opened);
            Assert.Equal(3, Assert.Single(journal.Busy));
            Assert.Equal(3, Assert.Single(logic.GetAll()).Cell);
            journal.SelectedRecord = Assert.Single(journal.Records);
            journal.DeleteCommand.Execute();
            Assert.Empty(journal.Records);
            Assert.Empty(logic.GetAll());
            Assert.Equal(3, updates);
        }

        /// <summary>Повторный запрос возвращает тот же журнал и сохраняет введённый фильтр.</summary>
        [Fact]
        public void ReopeningJournalKeepsItsModel()
        {
            using var manager = new ViewModelManager();
            var journals = new List<RecordsViewModel>();
            manager.Ready += (model, owner) =>
            {
                Assert.Null(owner);
                journals.Add(Assert.IsType<RecordsViewModel>(model));
            };

            manager.Start(_ => false);
            var first = Assert.Single(journals);
            first.Query = "травма";
            manager.Start(_ => false);

            Assert.Equal(2, journals.Count);
            Assert.Same(first, journals[1]);
            Assert.Equal("травма", journals[1].Query);
        }

        /// <summary>Скрытая карточка сохраняет ввод. После закрытия создаётся чистая карточка.</summary>
        [Fact]
        public void DraftLivesUntilCardIsClosed()
        {
            using var manager = new ViewModelManager();
            var cards = new List<RecordViewModel>();
            var journal = StartJournal(manager, cards.Add);

            journal.AddCommand.Execute();
            var first = Assert.Single(cards);
            first.Draft.Name = "Сидоров";
            journal.AddCommand.Execute();
            Assert.Same(first, cards[1]);
            Assert.Equal("Сидоров", cards[1].Draft.Name);

            manager.Release(first);
            journal.AddCommand.Execute();
            Assert.NotSame(first, cards[2]);
            Assert.Empty(cards[2].Draft.Name);
            manager.Release(first);
            journal.AddCommand.Execute();
            Assert.Same(cards[2], cards[3]);
            Assert.Empty(logic.GetAll());
        }

        /// <summary>Черновики разных записей не перезаписывают друг друга.</summary>
        [Fact]
        public void EachRecordHasItsOwnDraft()
        {
            logic.Add("Петров", 40, DateTime.Today, "Травма", 1);
            logic.Add("Иванов", 50, DateTime.Today, "Инфаркт", 2);
            using var manager = new ViewModelManager();
            var cards = new List<RecordViewModel>();
            var journal = StartJournal(manager, cards.Add);

            journal.SelectedRecord = journal.Records[0];
            journal.EditCommand.Execute();
            cards[0].Draft.Age = "43";
            journal.SelectedRecord = journal.Records[1];
            journal.EditCommand.Execute();
            Assert.NotSame(cards[0], cards[1]);
            Assert.Equal("50", cards[1].Draft.Age);

            journal.SelectedRecord = journal.Records[0];
            journal.EditCommand.Execute();
            Assert.Same(cards[0], cards[2]);
            Assert.Equal("43", cards[2].Draft.Age);
            Assert.Equal(40, logic.GetById(cards[0].Draft.ID).Age);
        }

        /// <summary>Проверяет отмену после редактирования и повторное открытие без старого ввода.</summary>
        [Fact]
        public void CancelKeepsOriginalData()
        {
            logic.Add("Петров", 50, DateTime.Today, "Травма", 1);
            int id = logic.GetAll().Single().ID;
            int closed = 0;
            for (int i = 0; i < 10; i++)
            {
                var card = Open(id);
                Assert.Equal("Петров", card.Draft.Name);
                card.CloseRequested += () => closed++;
                card.Draft.Name = "Другое имя";
                card.CancelCommand.Execute();
            }
            Assert.Equal(10, closed);
            Assert.Equal("Петров", logic.GetById(id).Name);
        }

        /// <summary>Проверяет исправление ошибки без закрытия карточки и повторного добавления.</summary>
        /// <param name="age">Недопустимый ввод возраста.</param>
        [Theory]
        [InlineData("")]
        [InlineData("12а")]
        [InlineData("-1")]
        [InlineData("121")]
        [InlineData("12345678901234567890")]
        public void InvalidAgeCanBeCorrected(string age)
        {
            var card = Open();
            int closed = 0;
            card.CloseRequested += () => closed++;
            card.Draft.Name = "Иванов";
            card.Draft.Cause = "Травма";
            card.Draft.Age = age;
            card.Draft.Cell = 4;
            card.SaveCommand.Execute();
            Assert.NotEmpty(card.Status);
            Assert.Equal(0, closed);
            Assert.Empty(logic.GetAll());
            card.Draft.Age = "120";
            card.SaveCommand.Execute();
            Assert.False(card.SaveCommand.CanExecute());
            Assert.Equal(1, closed);
            Assert.Equal(120, Assert.Single(logic.GetAll()).Age);
        }

        /// <summary>Неполный ввод даты не должен сохранять прежнее значение.</summary>
        [Fact]
        public void InvalidDateDoesNotReusePreviousDay()
        {
            var card = Open();
            card.Draft.Name = "Иванов";
            card.Draft.Age = "32";
            card.Draft.Cause = "Травма";
            card.Draft.Cell = 1;
            foreach (string text in new[] { "", "31.12.1899", "29.02.2023", "1.1." })
            {
                card.DateText = text;
                card.SaveCommand.Execute();
                Assert.NotEmpty(card.Status);
                Assert.Empty(logic.GetAll());
            }
            card.SelectedDate = new DateTime(2024, 2, 29);
            Assert.Equal("29.02.2024", card.DateText);
            card.SaveCommand.Execute();
            Assert.Equal(card.SelectedDate, Assert.Single(logic.GetAll()).Date);
        }

        /// <summary>Поиск не освобождает камеры скрытых записей. Изменение сбрасывает фильтр.</summary>
        [Fact]
        public void SearchAndSelectionFollowChanges()
        {
            logic.Add("Иванов", 40, DateTime.Today, "Инфаркт", 2);
            logic.Add("Петров", 60, DateTime.Today, "Травма", 5);
            bool confirm = false;
            using var journal = new RecordsViewModel(logic, _ => confirm);
            journal.Initialize(() => { });
            journal.Query = "  ИНФАР  ";
            journal.SearchCommand.Execute();
            journal.SelectedRecord = Assert.Single(journal.Records);
            Assert.Equal(new[] { 2, 5 }, journal.Busy);
            journal.DeleteCommand.Execute();
            Assert.Equal(2, logic.GetAll().Count);
            var card = Open(journal.SelectedRecord.ID);
            Assert.DoesNotContain(5, card.Cells);
            card.Draft.Cell = 5;
            card.SaveCommand.Execute();
            Assert.NotEmpty(card.Status);
            Assert.Equal(2, journal.SelectedRecord.Cell);
            card.Draft.Cell = 7;
            card.SaveCommand.Execute();
            Assert.Empty(journal.Query);
            Assert.Null(journal.SelectedRecord);
            Assert.Equal(new[] { 5, 7 }, journal.Busy);
            Assert.Contains(2, journal.Free);
            Assert.False(journal.DeleteCommand.CanExecute());
            journal.Query = "Другое";
            journal.SearchCommand.Execute();
            Assert.Empty(journal.Records);
            Assert.False(journal.EditCommand.CanExecute());
            journal.ShowAllCommand.Execute();
            confirm = true;
            journal.SelectedRecord = journal.Records[0];
            journal.DeleteCommand.Execute();
            Assert.Single(journal.Records);
            Assert.Equal(5, Assert.Single(journal.Busy));
            Assert.Contains(7, journal.Free);
        }

        /// <summary>При заполненном хранилище можно редактировать запись в её камере.</summary>
        [Fact]
        public void FullStorageAllowsEditingInOwnCell()
        {
            using var journal = new RecordsViewModel(logic, _ => true);
            journal.Initialize(() => { });
            for (int i = 1; i <= logic.Cells; i++)
                Assert.Empty(logic.Add("Иванов", i, DateTime.Today, "Травма", i));

            Assert.False(journal.AddCommand.CanExecute());
            Assert.Empty(journal.Free);
            var card = Open(journal.Records[0].ID);
            Assert.Equal(1, Assert.Single(card.Cells));
            card.Draft.Name = "Петров";
            card.SaveCommand.Execute();
            Assert.Equal("Петров", journal.Records[0].Name);
            Assert.Equal(10, journal.Records.Count);
        }

        /// <summary>Проверяет пустые поля и пробелы без подмены пропущенного возраста нулём.</summary>
        [Fact]
        public void RequiredFieldsKeepDraftOpen()
        {
            var card = Open();
            card.Draft.Age = "0";
            card.Draft.Name = "   ";
            card.Draft.Cause = "Травма";
            card.SaveCommand.Execute();
            Assert.Contains("камеру", card.Status);
            card.Draft.Cell = 1;
            card.SaveCommand.Execute();
            Assert.Contains("ФИО", card.Status);
            card.Draft.Name = "Иванов";
            card.Draft.Cause = "  ";
            card.SaveCommand.Execute();
            Assert.Contains("причину", card.Status);
            Assert.Empty(logic.GetAll());
            Assert.True(card.SaveCommand.CanExecute());
        }

        /// <summary>Если запись прошла, но сообщение об изменениях не дошло, повторять добавление нельзя.</summary>
        [Fact]
        public void NotificationFailureDoesNotRepeatInsert()
        {
            var card = Open();
            card.Draft.Name = "Иванов";
            card.Draft.Age = "33";
            card.Draft.Cause = "Травма";
            card.Draft.Cell = 7;
            logic.RecordsChanged += _ => throw new InvalidOperationException("Сбой обновления журнала");
            card.SaveCommand.Execute();
            Assert.True(card.NeedsRefresh);
            Assert.False(card.SaveCommand.CanExecute());
            Assert.Contains("проверьте результат", card.Status);
            Assert.Single(logic.GetAll());
        }

        /// <summary>После закрытия журнала события модели не должны менять его состояние.</summary>
        [Fact]
        public void ClosedJournalStopsReceivingUpdates()
        {
            var journal = new RecordsViewModel(logic, _ => false);
            journal.Initialize(() => { });
            journal.Dispose();
            logic.Add("Петров", 27, DateTime.Today, "Травма", 2);
            Assert.Single(logic.GetAll());
            Assert.Empty(journal.Records);
        }

        /// <summary>Если камеру успели занять, можно выбрать другую без повторного ввода данных.</summary>
        [Fact]
        public void OccupiedCellIsRemovedFromOpenCard()
        {
            var card = Open();
            card.Draft.Name = "Петров";
            card.Draft.Age = "25";
            card.Draft.Cause = "Травма";
            card.Draft.Cell = 3;

            logic.Add("Иванов", 40, DateTime.Today, "Инфаркт", 3);
            card.SaveCommand.Execute();

            Assert.DoesNotContain(3, card.Cells);
            Assert.True(card.NeedsRefresh);
            Assert.Null(card.Draft.Cell);
            Assert.NotEmpty(card.Status);
            Assert.True(card.SaveCommand.CanExecute());
            card.Draft.Cell = 4;
            card.SaveCommand.Execute();
            Assert.False(card.NeedsRefresh);
            Assert.Equal("Петров", logic.GetAll().Single(r => r.Cell == 4).Name);
        }

        /// <summary>При отмене после конфликта журнал показывает запись, внесённую другим оператором.</summary>
        [Fact]
        public void CancelAfterConflictRefreshesJournal()
        {
            using var manager = new ViewModelManager();
            var journal = StartJournal(manager, card =>
            {
                card.CloseRequested += () => manager.Release(card);
                card.Draft.Name = "Сидоров";
                card.Draft.Age = "25";
                card.Draft.Cause = "Травма";
                card.Draft.Cell = 3;
                logic.Add("Петров", 40, DateTime.Today, "Инфаркт", 3);
                card.SaveCommand.Execute();
                card.CancelCommand.Execute();
            });

            journal.AddCommand.Execute();

            Assert.Equal("Петров", Assert.Single(journal.Records).Name);
            Assert.Equal(3, Assert.Single(journal.Busy));
            Assert.DoesNotContain(3, journal.Free);
        }

        /// <summary>Блокирует сохранение, если свободных камер больше нет.</summary>
        [Fact]
        public void LastCellCanBeTakenWhileCardIsOpen()
        {
            for (int i = 1; i < logic.Cells; i++)
                logic.Add("Иванов", i, DateTime.Today, "Травма", i);

            var card = Open();
            card.Draft.Name = "Петров";
            card.Draft.Age = "25";
            card.Draft.Cause = "Травма";
            card.Draft.Cell = Assert.Single(card.Cells);
            logic.Add("Сидоров", 40, DateTime.Today, "Травма", logic.Cells);
            card.SaveCommand.Execute();

            Assert.Empty(card.Cells);
            Assert.True(card.NeedsRefresh);
            Assert.False(card.SaveCommand.CanExecute());
            Assert.Equal(logic.Cells, logic.GetAll().Count);
        }

        /// <summary>Удаление из другого окна не превращает изменение в новую запись.</summary>
        [Fact]
        public void MissingRecordCannotBeRecreatedByEdit()
        {
            logic.Add("Иванов", 42, DateTime.Today, "Травма", 3);
            int id = logic.GetAll().Single().ID;
            var card = Open(id);
            logic.Delete(id);
            card.SaveCommand.Execute();
            Assert.NotEmpty(card.Status);
            Assert.True(card.NeedsRefresh);
            Assert.False(card.SaveCommand.CanExecute());
            Assert.Empty(logic.GetAll());
            var another = new RecordViewModel(logic);
            another.Initialize(id, () => Assert.Fail("Карточка удалённой записи не должна открываться."));
            Assert.NotEmpty(another.Status);
        }
    }
}
