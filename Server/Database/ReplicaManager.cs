using Microsoft.Data.SqlClient;

namespace Server.Database;

public class ReplicaManager
{
    public static string PrimaryCs => DbConfig.PrimaryCs;
    public static string ReplicaCs => DbConfig.ReplicaCs;

    public DataInstance Primary { get; }
    public DataInstance Replica { get; }
    public DataInstance Active { get; private set; }

    public ReplicaManager()
    {
        if (string.IsNullOrEmpty(DbConfig.PrimaryCs))
            DbConfig.Init();

        Primary = new DataInstance("Primary", DbConfig.PrimaryCs);
        Replica = new DataInstance("Replica", DbConfig.ReplicaCs);
        Active = Primary;
    }

    public void ResetBoth()
    {
        if (!Primary.Available && !Replica.Available)
            throw new InvalidOperationException("Оба экземпляра UNAVAILABLE");

        if (Primary.Available)
            Primary.Reset();
        if (Replica.Available)
            Replica.Reset();

        if (Primary.Available && Replica.Available)
            Replica.CopyFrom(Primary);

        Active = Primary.Available ? Primary : Replica;
    }

    public void ReplicateAfterWrite(string clientId)
    {
        if (Active.Name != "Primary")
            return;
        if (!Replica.Available)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Replication → SKIP (Replica UNAVAILABLE)");
            return;
        }

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → Replication START");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Replica → UPDATE");
        Replica.CopyFrom(Primary);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Replication → SUCCESS");
    }

    public DataInstance ResolveForRequest(string clientId)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → Primary CHECK {Primary.StatusText}");

        if (Primary.Available)
        {
            Active = Primary;
            return Active;
        }

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → Primary UNAVAILABLE");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Failover → START");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Replica CHECK {Replica.StatusText}");

        if (!Replica.Available)
            throw new InvalidOperationException("Оба экземпляра UNAVAILABLE");

        Active = Replica;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Failover → Request redirected to Replica");
        return Active;
    }

    public void FailPrimary(string clientId)
    {
        Primary.Available = false;
        if (Active.Name == "Primary")
            Active = Replica.Available ? Replica : Primary;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → Primary → UNAVAILABLE");
    }

    public void RecoverPrimary(string clientId)
    {
        Primary.Available = true;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → Primary → AVAILABLE (ещё без sync)");
    }

    public void SyncAfterRecovery(string clientId)
    {
        if (!Primary.Available || !Replica.Available)
            throw new InvalidOperationException("Для sync нужны оба AVAILABLE");

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → Sync START (Replica → Primary)");
        Primary.CopyFrom(Replica);
        Active = Primary;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Sync → SUCCESS, Active=Primary");
    }

    public bool SeatsMatch()
    {
        if (!Primary.Available || !Replica.Available)
            return false;

        using var p = Primary.Open();
        using var r = Replica.Open();

        string Fingerprint(SqlConnection conn)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT AvailablePlaces FROM Events WHERE Id = 1";
            string a = Convert.ToString(cmd.ExecuteScalar()) ?? "";
            cmd.CommandText = "SELECT CAST(Id AS NVARCHAR) + ':' + Status FROM Seats ORDER BY Id";
            var parts = new List<string>();
            using var rd = cmd.ExecuteReader();
            while (rd.Read())
                parts.Add(rd.GetString(0));
            return a + "|" + string.Join(",", parts);
        }

        return Fingerprint(p) == Fingerprint(r);
    }
}
