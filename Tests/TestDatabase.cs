using System.Data.SQLite;
using System.IO;
using DataAccessLayer;

namespace Tests
{
    /// <summary>Отдельный файл SQLite на время запуска тестов журнала.</summary>
    public sealed class TestDatabase : IDisposable
    {
        readonly string file = Path.Combine(Path.GetTempPath(), $"records-{Guid.NewGuid():N}.db");
        readonly string original = DBConnection.str;
        readonly string connectionString;

        /// <summary>Подменяет подключение до создания первого репозитория.</summary>
        public TestDatabase()
        {
            connectionString = $"Data Source={file};Pooling=False";
            DBConnection.str = connectionString;
            DBConnection.CreateTable();
        }

        /// <summary>Очищает только временную таблицу между сценариями.</summary>
        public void Clear()
        {
            using var db = new SQLiteConnection(connectionString);
            db.Open();
            using var command = new SQLiteCommand("DELETE FROM Records", db);
            command.ExecuteNonQuery();
        }

        /// <summary>Возвращает исходную строку подключения и удаляет временный файл.</summary>
        public void Dispose()
        {
            DBConnection.str = original;
            // В Windows незавершённые команды SQLite могут удерживать файл до финализации.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            File.Delete(file);
        }
    }
}
