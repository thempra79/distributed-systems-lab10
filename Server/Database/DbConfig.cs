namespace Server.Database;

/// <summary>
/// ЛР10 (как ЛР9) — строки подключения SQL из env.
/// В кластере SQL_SERVER=sqlserver (имя Service), не localhost.
/// </summary>
public static class DbConfig
{
    public static string PrimaryCs { get; private set; } = ""; // connection string Primary
    public static string ReplicaCs { get; private set; } = ""; // connection string Replica
    public static string MasterCs { get; private set; } = "";  // connection string master
    public static string PrimaryDb { get; private set; } = "TicketsLab9_Primary"; // имя Primary
    public static string ReplicaDb { get; private set; } = "TicketsLab9_Replica"; // имя Replica

    /// <summary>Один раз при старте.</summary>
    public static void Init()
    {
        string host = Env("SQL_SERVER", "localhost");           // в k8s: sqlserver
        string port = Env("SQL_PORT", "1433");                  // стандартный порт SQL
        string user = Env("SQL_USER", "");                      // sa в Deployment
        string password = Env("SQL_PASSWORD", "");              // пароль из Deployment
        PrimaryDb = Env("SQL_PRIMARY_DB", "TicketsLab9_Primary");
        ReplicaDb = Env("SQL_REPLICA_DB", "TicketsLab9_Replica");

        // SqlClient: localhost или host,port
        string dataSource = host == "localhost" && port == "1433"
            ? "localhost"
            : host + "," + port;

        if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(password))
        {
            // SQL-аутентификация (контейнер Linux)
            string auth = $"User Id={user};Password={password};";
            MasterCs = $"Data Source={dataSource};Initial Catalog=master;{auth}Encrypt=True;TrustServerCertificate=True;";
            PrimaryCs = $"Data Source={dataSource};Initial Catalog={PrimaryDb};{auth}Encrypt=True;TrustServerCertificate=True;";
            ReplicaCs = $"Data Source={dataSource};Initial Catalog={ReplicaDb};{auth}Encrypt=True;TrustServerCertificate=True;";
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] DB config → SQL auth, host={dataSource}");
        }
        else
        {
            // Локальный Windows без env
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
