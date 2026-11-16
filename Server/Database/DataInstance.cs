using Microsoft.Data.SqlClient;

namespace Server.Database;

public class DataInstance
{
    public string Name { get; }
    public string ConnectionString { get; }
    public bool Available { get; set; } = true;

    public DataInstance(string name, string connectionString)
    {
        Name = name;
        ConnectionString = connectionString;
    }

    public string StatusText => Available ? "AVAILABLE" : "UNAVAILABLE";

    public SqlConnection Open()
    {
        if (!Available)
            throw new InvalidOperationException(Name + " UNAVAILABLE");

        var conn = new SqlConnection(ConnectionString);
        conn.Open();
        return conn;
    }

    public void Reset()
    {
        if (!Available)
            throw new InvalidOperationException(Name + " UNAVAILABLE");

        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
DELETE FROM Tickets;
DELETE FROM Customers;
DELETE FROM Seats;
DELETE FROM Events;

INSERT INTO Events (Id, Title, Venue, Price, AvailablePlaces)
VALUES (1, N'Концерт', N'DK Gorbunova', 1500, 3);
INSERT INTO Seats (Id, EventId, [Row], Number, Status) VALUES
(1, 1, N'A', 1, N'Free'),
(2, 1, N'A', 2, N'Free'),
(3, 1, N'A', 3, N'Free');";
        cmd.ExecuteNonQuery();
    }

    public object ReadSnapshot()
    {
        using var conn = Open();
        int available;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT AvailablePlaces FROM Events WHERE Id = 1";
            available = Convert.ToInt32(cmd.ExecuteScalar());
        }

        var seats = new List<object>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, Status FROM Seats ORDER BY Id";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                seats.Add(new { Id = r.GetInt32(0), Status = r.GetString(1) });
        }

        var tickets = new List<object>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, SeatId, Status FROM Tickets ORDER BY Id";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                tickets.Add(new { Id = r.GetInt32(0), SeatId = r.GetInt32(1), Status = r.GetString(2) });
        }

        return new { Instance = Name, Status = StatusText, AvailablePlaces = available, Seats = seats, Tickets = tickets };
    }

    public void CopyFrom(DataInstance source)
    {
        if (!Available)
            throw new InvalidOperationException(Name + " UNAVAILABLE");
        if (!source.Available)
            throw new InvalidOperationException(source.Name + " UNAVAILABLE");

        using var src = source.Open();
        using var dst = Open();

        var events = new List<(int Id, string Title, string Venue, decimal Price, int AvailablePlaces)>();
        using (var cmd = src.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, Title, Venue, Price, AvailablePlaces FROM Events";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                events.Add((r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetDecimal(3), r.GetInt32(4)));
        }

        var seats = new List<(int Id, int EventId, string Row, int Number, string Status)>();
        using (var cmd = src.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, EventId, [Row], Number, Status FROM Seats";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                seats.Add((r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetInt32(3), r.GetString(4)));
        }

        var customers = new List<(int Id, string Name, string Email)>();
        using (var cmd = src.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, Name, Email FROM Customers";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                customers.Add((r.GetInt32(0), r.GetString(1), r.GetString(2)));
        }

        var tickets = new List<(int Id, int EventId, int SeatId, int CustomerId, string Status)>();
        using (var cmd = src.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, EventId, SeatId, CustomerId, Status FROM Tickets";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                tickets.Add((r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetString(4)));
        }

        using var tx = dst.BeginTransaction();
        using (var cmd = dst.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = @"
DELETE FROM Tickets;
DELETE FROM Customers;
DELETE FROM Seats;
DELETE FROM Events;";
            cmd.ExecuteNonQuery();
        }

        foreach (var e in events)
        {
            using var cmd = dst.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO Events (Id, Title, Venue, Price, AvailablePlaces) VALUES (@id,@t,@v,@p,@a)";
            cmd.Parameters.AddWithValue("@id", e.Id);
            cmd.Parameters.AddWithValue("@t", e.Title);
            cmd.Parameters.AddWithValue("@v", e.Venue);
            cmd.Parameters.AddWithValue("@p", e.Price);
            cmd.Parameters.AddWithValue("@a", e.AvailablePlaces);
            cmd.ExecuteNonQuery();
        }

        foreach (var s in seats)
        {
            using var cmd = dst.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO Seats (Id, EventId, [Row], Number, Status) VALUES (@id,@e,@r,@n,@st)";
            cmd.Parameters.AddWithValue("@id", s.Id);
            cmd.Parameters.AddWithValue("@e", s.EventId);
            cmd.Parameters.AddWithValue("@r", s.Row);
            cmd.Parameters.AddWithValue("@n", s.Number);
            cmd.Parameters.AddWithValue("@st", s.Status);
            cmd.ExecuteNonQuery();
        }

        using (var cmd = dst.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SET IDENTITY_INSERT Customers ON";
            cmd.ExecuteNonQuery();
        }

        foreach (var c in customers)
        {
            using var cmd = dst.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO Customers (Id, Name, Email) VALUES (@id,@n,@e)";
            cmd.Parameters.AddWithValue("@id", c.Id);
            cmd.Parameters.AddWithValue("@n", c.Name);
            cmd.Parameters.AddWithValue("@e", c.Email);
            cmd.ExecuteNonQuery();
        }

        using (var cmd = dst.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SET IDENTITY_INSERT Customers OFF";
            cmd.ExecuteNonQuery();
        }

        using (var cmd = dst.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SET IDENTITY_INSERT Tickets ON";
            cmd.ExecuteNonQuery();
        }

        foreach (var t in tickets)
        {
            using var cmd = dst.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO Tickets (Id, EventId, SeatId, CustomerId, Status) VALUES (@id,@e,@s,@c,@st)";
            cmd.Parameters.AddWithValue("@id", t.Id);
            cmd.Parameters.AddWithValue("@e", t.EventId);
            cmd.Parameters.AddWithValue("@s", t.SeatId);
            cmd.Parameters.AddWithValue("@c", t.CustomerId);
            cmd.Parameters.AddWithValue("@st", t.Status);
            cmd.ExecuteNonQuery();
        }

        using (var cmd = dst.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SET IDENTITY_INSERT Tickets OFF";
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }
}
