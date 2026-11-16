using Client;
using Server;
using Server.BusinessLogic;
using Server.Consensus;
using Server.Database;
using Server.PubSub;
using Shared;
using Xunit;

namespace Tests;

[Collection("EnvConfig")]
public class Lab8Tests
{
    [Fact]
    public void DbConfig_UsesEnvHost_NotLocalhostWhenSet()
    {
        Environment.SetEnvironmentVariable("SQL_SERVER", "sqlserver");
        Environment.SetEnvironmentVariable("SQL_PORT", "1433");
        Environment.SetEnvironmentVariable("SQL_USER", "sa");
        Environment.SetEnvironmentVariable("SQL_PASSWORD", "Lab9_Strong_Pass!");
        Environment.SetEnvironmentVariable("SQL_PRIMARY_DB", "TicketsLab9_Primary");
        Environment.SetEnvironmentVariable("SQL_REPLICA_DB", "TicketsLab9_Replica");

        DbConfig.Init();

        Assert.Contains("sqlserver", DbConfig.PrimaryCs);
        Assert.DoesNotContain("Integrated Security=True", DbConfig.PrimaryCs);
        Assert.Contains("TicketsLab9_Primary", DbConfig.PrimaryCs);
        Assert.Contains("TicketsLab9_Replica", DbConfig.ReplicaCs);

        Environment.SetEnvironmentVariable("SQL_SERVER", null);
        Environment.SetEnvironmentVariable("SQL_PORT", null);
        Environment.SetEnvironmentVariable("SQL_USER", null);
        Environment.SetEnvironmentVariable("SQL_PASSWORD", null);
    }

    [Fact]
    public void DbConfig_DefaultLocal_IntegratedSecurity()
    {
        Environment.SetEnvironmentVariable("SQL_SERVER", null);
        Environment.SetEnvironmentVariable("SQL_USER", null);
        Environment.SetEnvironmentVariable("SQL_PASSWORD", null);
        DbConfig.Init();
        Assert.Contains("localhost", DbConfig.PrimaryCs);
        Assert.Contains("Integrated Security=True", DbConfig.PrimaryCs);
    }

    [Fact]
    public void Client_DefaultUrl_FromEnv()
    {
        Environment.SetEnvironmentVariable("SERVER_URL", "http://localhost:8080");
        Assert.Equal("http://localhost:8080", TicketClient.DefaultUrl());
        Environment.SetEnvironmentVariable("SERVER_URL", null);
    }

    [Fact]
    public async Task InvalidOperation_ReturnsError()
    {
        var handler = CreateHandlerWithoutDb();
        var r = await handler.ProcessAsync(new RequestMessage { Operation = "NoSuchOp", ClientId = "T" });
        Assert.False(r.Success);
        Assert.Contains("Неизвестная", r.Message);
    }

    [Fact]
    public async Task DbUnavailable_ReturnsError()
    {
        var handler = CreateHandlerWithoutDb();
        var service = GetService(handler);
        service.Manager.Primary.Available = false;
        service.Manager.Replica.Available = false;
        var r = await handler.ProcessAsync(RequestBuilder.GetEvents());
        Assert.False(r.Success);
    }

    [Fact]
    public async Task ClusterPropose_WorksWithoutDb()
    {
        var handler = CreateHandlerWithoutDb();
        var r = await handler.ProcessAsync(RequestBuilder.Propose("Reserved"));
        Assert.True(r.Success);
        Assert.Equal("CONSENSUS ACHIEVED", r.Message);
    }

    [Fact]
    public async Task AfterResetCluster_OperationsWork()
    {
        var handler = CreateHandlerWithoutDb();
        await handler.ProcessAsync(RequestBuilder.FailNode(5));
        await handler.ProcessAsync(RequestBuilder.ResetCluster());
        var status = await handler.ProcessAsync(RequestBuilder.GetClusterStatus());
        Assert.True(status.Success);
        var propose = await handler.ProcessAsync(RequestBuilder.Propose("Paid"));
        Assert.True(propose.Success);
    }

    [Fact]
    public void Load_ConsensusVotes_UnderParallelPropose()
    {
        var cluster = new Cluster(5);
        var errors = 0;
        Parallel.For(0, 20, i =>
        {
            try
            {
                var r = cluster.Propose("Load" + i);
                if (!r.Success && r.Message != "CONSENSUS ACHIEVED" && r.Message != "CONSENSUS NOT ACHIEVED")
                    Interlocked.Increment(ref errors);
            }
            catch
            {
                Interlocked.Increment(ref errors);
            }
        });
        Assert.Equal(0, errors);
        Assert.NotNull(cluster.Leader);
    }

    [Fact]
    public void Dockerfile_Exists()
    {
        string root = FindLabRoot();
        Assert.True(File.Exists(Path.Combine(root, "Server", "Dockerfile")));
        Assert.True(File.Exists(Path.Combine(root, "compose.yaml")));
    }

    [Fact]
    public void Compose_UsesServiceNameNotLocalhost()
    {
        string text = File.ReadAllText(Path.Combine(FindLabRoot(), "compose.yaml"));
        Assert.Contains("SQL_SERVER: sqlserver", text);
        Assert.Contains("ticketsnet", text);
        Assert.Contains("mssql_data", text);
    }

    static RequestHandler CreateHandlerWithoutDb()
    {
        Environment.SetEnvironmentVariable("SQL_USER", null);
        Environment.SetEnvironmentVariable("SQL_PASSWORD", null);
        DbConfig.Init();
        var rm = new ReplicaManager();
        rm.Primary.Available = false;
        rm.Replica.Available = false;
        var ps = new PubSubSetup();
        var cluster = new Cluster(5);
        var service = new TicketService(rm, ps, cluster, 5);
        return new RequestHandler(service);
    }

    static TicketService GetService(RequestHandler handler)
    {
        var field = typeof(RequestHandler).GetField("service",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return (TicketService)field!.GetValue(handler)!;
    }

    static string FindLabRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "compose.yaml")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }
}

[CollectionDefinition("EnvConfig", DisableParallelization = true)]
public class EnvConfigCollection { }
