using System.Text.Json;
using Microsoft.Data.SqlClient;
using Server.Consensus;
using Server.Database;
using Server.PubSub;
using Shared;

namespace Server.BusinessLogic;

public class TicketService
{
    readonly object sync = new();
    readonly ReplicaManager rm;
    readonly PubSubSetup pubSub;
    readonly Cluster cluster;
    readonly int delayMs;

    public TicketService(ReplicaManager rm, PubSubSetup pubSub, Cluster cluster, int delayMs = 500)
    {
        this.rm = rm;
        this.pubSub = pubSub;
        this.cluster = cluster;
        this.delayMs = delayMs;
    }

    public ReplicaManager Manager => rm;
    public PubSubSetup PubSub => pubSub;
    public Cluster Cluster => cluster;

    public ResponseMessage Handle(RequestMessage request)
    {
        try
        {
            if (request.Operation == "GetEvents")
                return GetEvents(request);
            if (request.Operation == "ReserveSeat")
                return ReserveSeat(request);
            if (request.Operation == "BuyTicket")
                return BuyTicket(request);
            if (request.Operation == "CancelTicket")
                return CancelTicket(request);
            if (request.Operation == "GetReplicasState")
                return GetReplicasState();
            if (request.Operation == "GetInstancesStatus")
                return GetInstancesStatus();
            if (request.Operation == "FailPrimary")
                return FailPrimary(request);
            if (request.Operation == "RecoverPrimary")
                return RecoverPrimary(request);
            if (request.Operation == "Sync")
                return Sync(request);
            if (request.Operation == "ResetDb")
                return ResetDb(request);

            if (request.Operation == "FailSubscriber")
                return FailSubscriber(request);
            if (request.Operation == "RecoverSubscriber")
                return RecoverSubscriber(request);
            if (request.Operation == "EnableAudit")
                return EnableAudit();
            if (request.Operation == "SwitchBroker")
                return SwitchBroker(request);
            if (request.Operation == "FailBroker")
                return FailBroker(request);
            if (request.Operation == "RecoverBroker")
                return RecoverBroker(request);
            if (request.Operation == "GetAnalytics")
                return GetAnalytics();
            if (request.Operation == "GetPubSubStatus")
                return GetPubSubStatus();

            if (request.Operation == "GetClusterStatus")
                return GetClusterStatus();
            if (request.Operation == "ElectLeader")
                return DoElectLeader();
            if (request.Operation == "FailNode")
                return FailNode(request);
            if (request.Operation == "RecoverNode")
                return RecoverNode(request);
            if (request.Operation == "CheckHeartbeats")
                return CheckHeartbeats();
            if (request.Operation == "Propose")
                return Propose(request);
            if (request.Operation == "GetClusterLog")
                return GetClusterLog();
            if (request.Operation == "RunExperiment")
                return RunExperiment(request);
            if (request.Operation == "SetNodeVote")
                return SetNodeVote(request);
            if (request.Operation == "ResetCluster")
                return ResetCluster();

            return Fail("Неизвестная операция");
        }
        catch (SqlException ex)
        {
            return Fail("Ошибка БД: " + ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(ex.Message);
        }
        catch (Exception ex)
        {
            return Fail("Ошибка: " + ex.Message);
        }
    }

    void Publish(string type, int entityId, string clientId, string payload = "")
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Server → {type} entity={entityId}");
        var ev = new AppEvent
        {
            EventType = type,
            EntityId = entityId,
            ClientId = clientId,
            Timestamp = DateTime.Now,
            Payload = payload
        };
        string broker = pubSub.Publisher.Publish(ev);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Server → published via {broker}");
    }

    ResponseMessage GetInstancesStatus()
    {
        return Ok("Статус экземпляров", new
        {
            Primary = rm.Primary.StatusText,
            Replica = rm.Replica.StatusText,
            Active = rm.Active.Name,
            Match = rm.Primary.Available && rm.Replica.Available ? rm.SeatsMatch() : (bool?)null
        });
    }

    ResponseMessage GetReplicasState()
    {
        object? primaryState = null;
        object? replicaState = null;
        string? primaryErr = null;
        string? replicaErr = null;
        try { primaryState = rm.Primary.ReadSnapshot(); } catch (Exception ex) { primaryErr = ex.Message; }
        try { replicaState = rm.Replica.ReadSnapshot(); } catch (Exception ex) { replicaErr = ex.Message; }

        return Ok("Состояние Primary / Replica", new
        {
            Primary = primaryState,
            PrimaryError = primaryErr,
            Replica = replicaState,
            ReplicaError = replicaErr,
            Active = rm.Active.Name,
            Match = rm.Primary.Available && rm.Replica.Available && rm.SeatsMatch()
        });
    }

    ResponseMessage GetEvents(RequestMessage request)
    {
        string clientId = Id(request);
        var db = rm.ResolveForRequest(clientId);
        using var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Id, Title, Venue, Price, AvailablePlaces FROM Events";
        var list = new List<object>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new
            {
                Id = r.GetInt32(0),
                Title = r.GetString(1),
                Venue = r.GetString(2),
                Price = r.GetDecimal(3),
                AvailablePlaces = r.GetInt32(4)
            });
        }
        return Ok("Список мероприятий (" + db.Name + ")", list);
    }

    ResponseMessage ReserveSeat(RequestMessage request)
    {
        if (request.Data == null)
            return Fail("Некорректные данные");

        var data = request.Data.Value;
        int eventId = data.GetProperty("EventId").GetInt32();
        int seatId = data.GetProperty("SeatId").GetInt32();
        string name = data.GetProperty("CustomerName").GetString() ?? "";
        string email = data.GetProperty("CustomerEmail").GetString() ?? "";
        string clientId = Id(request);

        if (eventId <= 0 || seatId <= 0 || name == "" || email == "")
            return Fail("Некорректные входные данные");

        lock (sync)
        {
            var db = rm.ResolveForRequest(clientId);
            using var conn = db.Open();

            int available;
            string seatStatus;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT AvailablePlaces FROM Events WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", eventId);
                object? v = cmd.ExecuteScalar();
                if (v == null || v is DBNull)
                    return Fail("Мероприятие не найдено");
                available = Convert.ToInt32(v);
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Status FROM Seats WHERE Id = @id AND EventId = @eid";
                cmd.Parameters.AddWithValue("@id", seatId);
                cmd.Parameters.AddWithValue("@eid", eventId);
                object? v = cmd.ExecuteScalar();
                if (v == null || v is DBNull)
                    return Fail("Место не найдено");
                seatStatus = (string)v;
            }

            if (available < 1 || seatStatus != "Free")
                return Fail("Место занято");

            Thread.Sleep(delayMs);

            int customerId;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id FROM Customers WHERE Email = @e";
                cmd.Parameters.AddWithValue("@e", email);
                object? v = cmd.ExecuteScalar();
                if (v == null || v is DBNull)
                {
                    cmd.Parameters.Clear();
                    cmd.CommandText = "INSERT INTO Customers (Name, Email) VALUES (@n, @e); SELECT CAST(SCOPE_IDENTITY() AS INT);";
                    cmd.Parameters.AddWithValue("@n", name);
                    cmd.Parameters.AddWithValue("@e", email);
                    customerId = Convert.ToInt32(cmd.ExecuteScalar());
                }
                else
                    customerId = Convert.ToInt32(v);
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Events SET AvailablePlaces = AvailablePlaces - 1 WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", eventId);
                cmd.ExecuteNonQuery();
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Seats SET Status = N'Reserved' WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", seatId);
                cmd.ExecuteNonQuery();
            }

            int ticketId;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"INSERT INTO Tickets (EventId, SeatId, CustomerId, Status)
VALUES (@e, @s, @c, N'Reserved'); SELECT CAST(SCOPE_IDENTITY() AS INT);";
                cmd.Parameters.AddWithValue("@e", eventId);
                cmd.Parameters.AddWithValue("@s", seatId);
                cmd.Parameters.AddWithValue("@c", customerId);
                ticketId = Convert.ToInt32(cmd.ExecuteScalar());
            }

            rm.ReplicateAfterWrite(clientId);
            Publish("SeatReserved", ticketId, clientId, "seat=" + seatId);

            var consensus = cluster.Propose("Reserved");
            return Ok(
                "Место забронировано через " + db.Name,
                new { TicketId = ticketId, Instance = db.Name, Consensus = consensus },
                "SeatReserved");
        }
    }

    ResponseMessage BuyTicket(RequestMessage request)
    {
        if (request.Data == null)
            return Fail("Некорректные данные");

        int ticketId = request.Data.Value.GetProperty("TicketId").GetInt32();
        string clientId = Id(request);

        lock (sync)
        {
            var db = rm.ResolveForRequest(clientId);
            using var conn = db.Open();

            string status;
            int seatId;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Status, SeatId FROM Tickets WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", ticketId);
                using var r = cmd.ExecuteReader();
                if (!r.Read())
                    return Fail("Билет не найден");
                status = r.GetString(0);
                seatId = r.GetInt32(1);
            }

            if (status != "Reserved")
                return Fail("Купить можно только забронированный билет");

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Tickets SET Status = N'Purchased' WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", ticketId);
                cmd.ExecuteNonQuery();
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Seats SET Status = N'Sold' WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", seatId);
                cmd.ExecuteNonQuery();
            }

            rm.ReplicateAfterWrite(clientId);
            Publish("TicketPurchased", ticketId, clientId, "seat=" + seatId);

            return Ok("Билет куплен", new { TicketId = ticketId }, "TicketPurchased");
        }
    }

    ResponseMessage CancelTicket(RequestMessage request)
    {
        if (request.Data == null)
            return Fail("Некорректные данные");

        int ticketId = request.Data.Value.GetProperty("TicketId").GetInt32();
        string clientId = Id(request);

        lock (sync)
        {
            var db = rm.ResolveForRequest(clientId);
            using var conn = db.Open();

            string status;
            int seatId;
            int eventId;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Status, SeatId, EventId FROM Tickets WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", ticketId);
                using var r = cmd.ExecuteReader();
                if (!r.Read())
                    return Fail("Билет не найден");
                status = r.GetString(0);
                seatId = r.GetInt32(1);
                eventId = r.GetInt32(2);
            }

            if (status == "Cancelled")
                return Fail("Уже отменён");

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Tickets SET Status = N'Cancelled' WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", ticketId);
                cmd.ExecuteNonQuery();
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Seats SET Status = N'Free' WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", seatId);
                cmd.ExecuteNonQuery();
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE Events SET AvailablePlaces = AvailablePlaces + 1 WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", eventId);
                cmd.ExecuteNonQuery();
            }

            rm.ReplicateAfterWrite(clientId);
            Publish("TicketCancelled", ticketId, clientId, "seat=" + seatId);

            return Ok("Билет отменён", new { TicketId = ticketId }, "TicketCancelled");
        }
    }

    ResponseMessage FailPrimary(RequestMessage request)
    {
        lock (sync) { rm.FailPrimary(Id(request)); }
        return Ok("Primary UNAVAILABLE", new { Primary = rm.Primary.StatusText, Active = rm.Active.Name });
    }

    ResponseMessage RecoverPrimary(RequestMessage request)
    {
        lock (sync) { rm.RecoverPrimary(Id(request)); }
        return Ok("Primary AVAILABLE", new { Match = rm.SeatsMatch() });
    }

    ResponseMessage Sync(RequestMessage request)
    {
        lock (sync) { rm.SyncAfterRecovery(Id(request)); }
        return Ok("Sync OK", new { Match = rm.SeatsMatch(), Active = rm.Active.Name });
    }

    ResponseMessage ResetDb(RequestMessage request)
    {
        lock (sync)
        {
            rm.ResetBoth();
            pubSub.Analytics.Stats.Clear();
        }
        return Ok("БД сброшены", new { Match = rm.SeatsMatch() });
    }

    ResponseMessage FailSubscriber(RequestMessage request)
    {
        string name = request.Data?.GetProperty("Name").GetString() ?? "SeatService";
        var sub = FindSub(name);
        if (sub == null)
            return Fail("Subscriber не найден: " + name);
        sub.Available = false;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {sub.Name} → UNAVAILABLE");
        return Ok(sub.Name + " UNAVAILABLE", new { Name = sub.Name, Available = false });
    }

    ResponseMessage RecoverSubscriber(RequestMessage request)
    {
        string name = request.Data?.GetProperty("Name").GetString() ?? "SeatService";
        var sub = FindSub(name);
        if (sub == null)
            return Fail("Subscriber не найден: " + name);
        sub.Available = true;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {sub.Name} → AVAILABLE");
        return Ok(sub.Name + " AVAILABLE", new { Name = sub.Name, Available = true });
    }

    ResponseMessage EnableAudit()
    {
        pubSub.EnableAudit();
        return Ok("AuditService подключён (Publisher не меняли)", new { Audit = true });
    }

    ResponseMessage SwitchBroker(RequestMessage request)
    {
        bool secondary = request.Data != null
            && request.Data.Value.TryGetProperty("Secondary", out var p)
            && p.GetBoolean();
        pubSub.Publisher.UseSecondary = secondary;
        return Ok("Active Broker = " + pubSub.Publisher.ActiveBroker.Name, new
        {
            Broker = pubSub.Publisher.ActiveBroker.Name
        });
    }

    ResponseMessage FailBroker(RequestMessage request)
    {
        string name = request.Data?.GetProperty("Name").GetString() ?? "Broker1";
        var b = name == "Broker2" ? pubSub.Broker2 : pubSub.Broker1;
        b.Available = false;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {b.Name} → UNAVAILABLE");
        return Ok(b.Name + " UNAVAILABLE", null);
    }

    ResponseMessage RecoverBroker(RequestMessage request)
    {
        string name = request.Data?.GetProperty("Name").GetString() ?? "Broker1";
        var b = name == "Broker2" ? pubSub.Broker2 : pubSub.Broker1;
        b.Available = true;
        return Ok(b.Name + " AVAILABLE", null);
    }

    ResponseMessage GetAnalytics()
    {
        return Ok("Статистика AnalyticsService", pubSub.Analytics.Stats);
    }

    ResponseMessage GetPubSubStatus()
    {
        return Ok("Pub/Sub статус", new
        {
            ActiveBroker = pubSub.Publisher.ActiveBroker.Name,
            Broker1 = pubSub.Broker1.Available ? "AVAILABLE" : "UNAVAILABLE",
            Broker2 = pubSub.Broker2.Available ? "AVAILABLE" : "UNAVAILABLE",
            Logger = pubSub.Logger.Available ? "AVAILABLE" : "UNAVAILABLE",
            SeatService = pubSub.SeatService.Available ? "AVAILABLE" : "UNAVAILABLE",
            Notification = pubSub.Notification.Available ? "AVAILABLE" : "UNAVAILABLE",
            Analytics = pubSub.Analytics.Available ? "AVAILABLE" : "UNAVAILABLE",
            Audit = pubSub.Audit == null ? "NOT_REGISTERED" : (pubSub.Audit.Available ? "AVAILABLE" : "UNAVAILABLE"),
            AuditReceived = pubSub.Audit?.Received ?? 0,
            Stats = pubSub.Analytics.Stats
        });
    }

    ResponseMessage GetClusterStatus()
        => Ok("Статус кластера", cluster.StatusSnapshot());

    ResponseMessage DoElectLeader()
    {
        int id = cluster.ElectLeader("manual");
        if (id < 0)
            return Fail("Нет доступных узлов для выборов");
        return Ok("Leader = Node " + id, cluster.StatusSnapshot());
    }

    ResponseMessage FailNode(RequestMessage request)
    {
        if (request.Data == null)
            return Fail("Укажи NodeId");
        int id = request.Data.Value.GetProperty("NodeId").GetInt32();
        if (!cluster.FailNode(id))
            return Fail("Узел не найден");
        return Ok("Node " + id + " FAILED", cluster.StatusSnapshot());
    }

    ResponseMessage RecoverNode(RequestMessage request)
    {
        if (request.Data == null)
            return Fail("Укажи NodeId");
        int id = request.Data.Value.GetProperty("NodeId").GetInt32();
        if (!cluster.RecoverNode(id))
            return Fail("Узел не найден");
        return Ok("Node " + id + " AVAILABLE", cluster.StatusSnapshot());
    }

    ResponseMessage CheckHeartbeats()
        => Ok("Heartbeat check", cluster.CheckHeartbeats());

    ResponseMessage Propose(RequestMessage request)
    {
        string value = "Reserved";
        if (request.Data != null && request.Data.Value.TryGetProperty("Value", out var p))
            value = p.GetString() ?? value;

        var result = cluster.Propose(value);
        return new ResponseMessage { Success = result.Success, Message = result.Message, Data = result };
    }

    ResponseMessage GetClusterLog()
        => Ok("Журнал кластера", cluster.Log.Snapshot());

    ResponseMessage RunExperiment(RequestMessage request)
    {
        int n = 1;
        if (request.Data != null && request.Data.Value.TryGetProperty("Number", out var p))
            n = p.GetInt32();
        var result = cluster.RunExperiment(n);
        return new ResponseMessage
        {
            Success = result.Success,
            Message = result.Message,
            Data = result
        };
    }

    ResponseMessage SetNodeVote(RequestMessage request)
    {
        if (request.Data == null)
            return Fail("Укажи NodeId и Yes");
        int id = request.Data.Value.GetProperty("NodeId").GetInt32();
        bool yes = request.Data.Value.GetProperty("Yes").GetBoolean();
        cluster.SetVote(id, yes);
        return Ok("Node " + id + " VoteYes=" + yes, cluster.StatusSnapshot());
    }

    ResponseMessage ResetCluster()
    {
        cluster.Reset();
        return Ok("Кластер сброшен", cluster.StatusSnapshot());
    }

    ISubscriber? FindSub(string name)
    {
        if (name.Equals("Logger", StringComparison.OrdinalIgnoreCase)) return pubSub.Logger;
        if (name.Equals("SeatService", StringComparison.OrdinalIgnoreCase)) return pubSub.SeatService;
        if (name.Equals("NotificationService", StringComparison.OrdinalIgnoreCase) || name.Equals("Notification", StringComparison.OrdinalIgnoreCase))
            return pubSub.Notification;
        if (name.Equals("AnalyticsService", StringComparison.OrdinalIgnoreCase) || name.Equals("Analytics", StringComparison.OrdinalIgnoreCase))
            return pubSub.Analytics;
        if (name.Equals("AuditService", StringComparison.OrdinalIgnoreCase) || name.Equals("Audit", StringComparison.OrdinalIgnoreCase))
            return pubSub.Audit;
        return null;
    }

    static string Id(RequestMessage r) => r.ClientId == "" ? "Client" : r.ClientId;

    static ResponseMessage Ok(string message, object? data, string? ev = null)
        => new() { Success = true, Message = message, Data = data, Event = ev };

    static ResponseMessage Fail(string message)
        => new() { Success = false, Message = message };
}
