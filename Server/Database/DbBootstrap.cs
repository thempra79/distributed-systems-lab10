using Microsoft.Data.SqlClient; // клиент SQL Server для .NET

namespace Server.Database;

/// <summary>
/// ЛР9 — дождаться SQL в кластере и создать базы/таблицы.
///
/// Почему ждём циклом:
///   Pod сервера может стартовать раньше, чем SQL внутри своего Pod
///   уже принимает соединения.
///   Kubernetes «запустил контейнер» ≠ «SQL уже готов».
///   Поэтому: пробуем подключиться → ошибка → спим → снова,
///   пока не получится (или не кончатся попытки).
/// </summary>
public static class DbBootstrap
{
    /// <summary>Ждать SQL. По умолчанию до ~1.5 минут (45 × 2 сек).</summary>
    /// <param name="attempts">сколько раз пробовать</param>
    /// <param name="delayMs">пауза между попытками, мс</param>
    /// <returns>true — БД готова; false — так и не дождались</returns>
    public static bool WaitAndEnsure(int attempts = 45, int delayMs = 2000)
    {
        for (int i = 1; i <= attempts; i++) // попытки 1..attempts
        {
            try
            {
                Ensure(); // создать БД/таблицы (или убедиться, что уже есть)
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB ready (attempt {i})");
                return true; // успех — выходим сразу
            }
            catch (Exception ex)
            {
                // SQL ещё не слушает порт / сеть / пароль — логируем и ждём
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB wait {i}/{attempts}: {ex.Message}");
                Thread.Sleep(delayMs); // пауза перед следующей попыткой
            }
        }

        // Все попытки исчерпаны
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB NOT ready after {attempts} attempts");
        return false; // в /health будет Db=false
    }

    /// <summary>Создать Primary/Replica и таблицы, если их ещё нет.</summary>
    public static void Ensure()
    {
        // Подключаемся к master на SQL Server (создание баз)
        using (var conn = new SqlConnection(DbConfig.MasterCs))
        {
            conn.Open(); // если SQL ещё не готов — упадём сюда, WaitAndEnsure повторит
            CreateDb(conn, DbConfig.PrimaryDb); // создать основную БД при отсутствии
            CreateDb(conn, DbConfig.ReplicaDb); // создать реплику при отсутствии
        }

        // В каждой БД создать таблицы и демо-данные (идемпотентно)
        CreateSchema(DbConfig.PrimaryCs);
        CreateSchema(DbConfig.ReplicaCs);
    }

    /// <summary>CREATE DATABASE, если базы с таким именем ещё нет.</summary>
    static void CreateDb(SqlConnection master, string name)
    {
        using var cmd = master.CreateCommand();
        // DB_ID IS NULL = базы с таким именем ещё нет → создаём
        cmd.CommandText = $@"
IF DB_ID(N'{name}') IS NULL
    CREATE DATABASE [{name}];";
        cmd.ExecuteNonQuery(); // выполнить DDL
    }

    /// <summary>Создать таблицы Events/Seats/Customers/Tickets и демо-строки.</summary>
    static void CreateSchema(string cs)
    {
        using var conn = new SqlConnection(cs); // строка к конкретной БД (Primary или Replica)
        conn.Open();
        using var cmd = conn.CreateCommand();

        // IF OBJECT_ID IS NULL — при каждом старте Pod безопасно:
        // существующие таблицы не трогаем (данные на PVC переживают пересоздание Pod)
        cmd.CommandText = @"
IF OBJECT_ID('dbo.Events') IS NULL
CREATE TABLE dbo.Events (
  Id INT PRIMARY KEY,
  Title NVARCHAR(200) NOT NULL,
  Venue NVARCHAR(200) NOT NULL,
  Price DECIMAL(18,2) NOT NULL,
  AvailablePlaces INT NOT NULL
);

IF OBJECT_ID('dbo.Seats') IS NULL
CREATE TABLE dbo.Seats (
  Id INT PRIMARY KEY,
  EventId INT NOT NULL REFERENCES dbo.Events(Id),
  [Row] NVARCHAR(10) NOT NULL,
  Number INT NOT NULL,
  Status NVARCHAR(50) NOT NULL
);

IF OBJECT_ID('dbo.Customers') IS NULL
CREATE TABLE dbo.Customers (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  Name NVARCHAR(200) NOT NULL,
  Email NVARCHAR(200) NOT NULL UNIQUE
);

IF OBJECT_ID('dbo.Tickets') IS NULL
CREATE TABLE dbo.Tickets (
  Id INT IDENTITY(1,1) PRIMARY KEY,
  EventId INT NOT NULL REFERENCES dbo.Events(Id),
  SeatId INT NOT NULL REFERENCES dbo.Seats(Id),
  CustomerId INT NOT NULL REFERENCES dbo.Customers(Id),
  Status NVARCHAR(50) NOT NULL
);

-- демо-данные только если таблица Events пуста (Id=1 ещё нет)
IF NOT EXISTS (SELECT 1 FROM Events WHERE Id = 1)
BEGIN
  INSERT INTO Events (Id, Title, Venue, Price, AvailablePlaces)
  VALUES (1, N'Концерт', N'DK Gorbunova', 1500, 3);
  INSERT INTO Seats (Id, EventId, [Row], Number, Status) VALUES
  (1, 1, N'A', 1, N'Free'),
  (2, 1, N'A', 2, N'Free'),
  (3, 1, N'A', 3, N'Free');
END";
        cmd.ExecuteNonQuery(); // применить схему и seed
    }
}
