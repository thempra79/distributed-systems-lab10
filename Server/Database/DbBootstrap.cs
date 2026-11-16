using Microsoft.Data.SqlClient;

namespace Server.Database;

public static class DbBootstrap
{
    public static bool WaitAndEnsure(int attempts = 45, int delayMs = 2000)
    {
        for (int i = 1; i <= attempts; i++)
        {
            try
            {
                Ensure();
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB ready (attempt {i})");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB wait {i}/{attempts}: {ex.Message}");
                Thread.Sleep(delayMs);
            }
        }

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB NOT ready after {attempts} attempts");
        return false;
    }

    public static void Ensure()
    {
        using (var conn = new SqlConnection(DbConfig.MasterCs))
        {
            conn.Open();
            CreateDb(conn, DbConfig.PrimaryDb);
            CreateDb(conn, DbConfig.ReplicaDb);
        }

        CreateSchema(DbConfig.PrimaryCs);
        CreateSchema(DbConfig.ReplicaCs);
    }

    static void CreateDb(SqlConnection master, string name)
    {
        using var cmd = master.CreateCommand();
        cmd.CommandText = $@"
IF DB_ID(N'{name}') IS NULL
    CREATE DATABASE [{name}];";
        cmd.ExecuteNonQuery();
    }

    static void CreateSchema(string cs)
    {
        using var conn = new SqlConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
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

IF NOT EXISTS (SELECT 1 FROM Events WHERE Id = 1)
BEGIN
  INSERT INTO Events (Id, Title, Venue, Price, AvailablePlaces)
  VALUES (1, N'Концерт', N'DK Gorbunova', 1500, 3);
  INSERT INTO Seats (Id, EventId, [Row], Number, Status) VALUES
  (1, 1, N'A', 1, N'Free'),
  (2, 1, N'A', 2, N'Free'),
  (3, 1, N'A', 3, N'Free');
END";
        cmd.ExecuteNonQuery();
    }
}
