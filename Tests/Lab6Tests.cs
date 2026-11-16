using Client;
using Microsoft.Data.SqlClient;
using Server;
using Server.BusinessLogic;
using Server.Consensus;
using Server.Database;
using Server.PubSub;
using Shared;
using Xunit;

namespace Tests;

[Collection("SqlServer")]
public class Lab6CompatTests
{
    static bool SqlOk()
    {
        try
        {
            DbConfig.Init();
            using var c = new SqlConnection(ReplicaManager.PrimaryCs);
            c.Open();
            return true;
        }
        catch
        {
            return false;
        }
    }

    static (PubSubSetup ps, TicketService service, RequestHandler handler) Create()
    {
        DbConfig.Init();
        DbBootstrap.Ensure();
        var rm = new ReplicaManager();
        rm.Primary.Available = true;
        rm.Replica.Available = true;
        rm.ResetBoth();
        var ps = new PubSubSetup();
        ps.Logger.DelayMs = 10;
        ps.SeatService.DelayMs = 10;
        ps.Notification.DelayMs = 10;
        ps.Analytics.DelayMs = 5;
        var cluster = new Cluster(5);
        var service = new TicketService(rm, ps, cluster, 20);
        return (ps, service, new RequestHandler(service));
    }

    [Fact]
    public void Event_CreatedCorrectly()
    {
        var ev = new AppEvent { EventType = "SeatReserved", EntityId = 1, ClientId = "C1" };
        Assert.Equal("SeatReserved", ev.EventType);
        Assert.Equal(1, ev.EntityId);
    }

    [Fact]
    public void Subscribe_AndPublish_Delivered()
    {
        var ps = new PubSubSetup();
        Fast(ps);
        ps.Publisher.Publish(new AppEvent { EventType = "SeatReserved", EntityId = 7, ClientId = "C1" });
        Assert.Equal(1, ps.Analytics.Stats["SeatReserved"]);
    }

    [SkippableFact]
    public async Task Reserve_PublishesAndConsensus()
    {
        Skip.If(!SqlOk(), "SQL Server недоступен — включи MSSQLSERVER и schema.sql");
        var (ps, service, handler) = Create();
        var r = await handler.ProcessAsync(RequestBuilder.ReserveSeat(1, 1, "A", "a7@mail.ru"));
        Assert.True(r.Success);
        Assert.True(ps.Analytics.Stats.ContainsKey("SeatReserved"));
        Assert.Equal("Reserved", service.Cluster.ReservationStatus);
    }

    static void Fast(PubSubSetup ps)
    {
        ps.Logger.DelayMs = 5;
        ps.SeatService.DelayMs = 5;
        ps.Notification.DelayMs = 5;
        ps.Analytics.DelayMs = 5;
    }
}

[CollectionDefinition("SqlServer", DisableParallelization = true)]
public class SqlServerCollection { }
