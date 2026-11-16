namespace Server.Database;

public static class DbConfig
{
    public static string PrimaryCs { get; private set; } = "";
    public static string ReplicaCs { get; private set; } = "";
    public static string MasterCs { get; private set; } = "";
    public static string PrimaryDb { get; private set; } = "TicketsLab9_Primary";
    public static string ReplicaDb { get; private set; } = "TicketsLab9_Replica";

    public static void Init()
    {
        string host = Env("SQL_SERVER", "localhost");
        string port = Env("SQL_PORT", "1433");
        string user = Env("SQL_USER", "");
        string password = Env("SQL_PASSWORD", "");
        PrimaryDb = Env("SQL_PRIMARY_DB", "TicketsLab9_Primary");
        ReplicaDb = Env("SQL_REPLICA_DB", "TicketsLab9_Replica");

        string dataSource = host == "localhost" && port == "1433"
            ? "localhost"
            : host + "," + port;

        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(password))
        {
            string auth = $"User Id={user};Password={password};";
            MasterCs = $"Data Source={dataSource};Initial Catalog=master;{auth}Encrypt=True;TrustServerCertificate=True;";
            PrimaryCs = $"Data Source={dataSource};Initial Catalog={PrimaryDb};{auth}Encrypt=True;TrustServerCertificate=True;";
            ReplicaCs = $"Data Source={dataSource};Initial Catalog={ReplicaDb};{auth}Encrypt=True;TrustServerCertificate=True;";
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB config → SQL auth, host={dataSource}");
        }
        else
        {
            MasterCs = "Data Source=localhost;Initial Catalog=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;";
            PrimaryCs = $"Data Source=localhost;Initial Catalog={PrimaryDb};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;";
            ReplicaCs = $"Data Source=localhost;Initial Catalog={ReplicaDb};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;";
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB config → Integrated Security, localhost");
        }
    }

    static string Env(string name, string fallback)
    {
        string? v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(v) ? fallback : v.Trim();
    }
}
