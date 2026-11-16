using System.Text.Encodings.Web;
using System.Text.Json;
using Client;
using Shared;

string clientId = args.Length > 0 ? args[0] : "Client 1";

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};

string serverUrl = TicketClient.DefaultUrl();
TicketClient client = new TicketClient(serverUrl, clientId);
Console.WriteLine(clientId + " → " + serverUrl);

while (true)
{
    Console.WriteLine();
    Console.WriteLine("=== билеты / репликация ===");
    Console.WriteLine("1 - GetEvents");
    Console.WriteLine("2 - ReserveSeat (+ SeatReserved + Propose Reserved)");
    Console.WriteLine("3 - BuyTicket (+ TicketPurchased)");
    Console.WriteLine("4 - CancelTicket (+ TicketCancelled)");
    Console.WriteLine("5 - Состояние БД");
    Console.WriteLine("6 - Сброс БД");
    Console.WriteLine("=== Pub/Sub ===");
    Console.WriteLine("7  - Статус Pub/Sub");
    Console.WriteLine("8  - Fail Subscriber");
    Console.WriteLine("9  - Recover Subscriber");
    Console.WriteLine("10 - Подключить AuditService");
    Console.WriteLine("11 - Переключить Broker");
    Console.WriteLine("12 - Fail Broker1");
    Console.WriteLine("13 - Recover Broker1");
    Console.WriteLine("14 - Analytics");
    Console.WriteLine("=== Leader / Consensus (ЛР7) ===");
    Console.WriteLine("15 - Статус кластера (5 узлов)");
    Console.WriteLine("16 - Выборы лидера");
    Console.WriteLine("17 - Fail Node");
    Console.WriteLine("18 - Recover Node");
    Console.WriteLine("19 - Heartbeat check");
    Console.WriteLine("20 - Propose ReservationStatus");
    Console.WriteLine("21 - Журнал кластера");
    Console.WriteLine("22 - Эксперимент 1..4");
    Console.WriteLine("23 - SetNodeVote (YES/NO)");
    Console.WriteLine("24 - Reset Cluster");
    Console.WriteLine("=== Демо / нагрузка (ЛР8–10) ===");
    Console.WriteLine("25 - Health (APP_MODE / CI_BUILD / DB)");
    Console.WriteLine("26 - Нагрузка GetEvents");
    Console.WriteLine("27 - Нагрузка Propose (консенсус)");
    Console.WriteLine("28 - Авто-демо сдачи (билеты+кластер)");
    Console.WriteLine("0  - выход");
    Console.Write("> ");
    string? choice = Console.ReadLine();

    if (choice == "0")
        break;

    ResponseMessage response = new() { Success = true, Message = "" };

    try
    {
        if (choice == "25")
        {
            string health = await client.GetHealthRaw();
            Console.WriteLine(health);
            continue;
        }
        if (choice == "26")
        {
            Console.Write("сколько запросов (например 50): ");
            int n = int.Parse(Console.ReadLine() ?? "50");
            Console.WriteLine("нагрузка GetEvents × " + n + " ...");
            var (ok, fail, ms) = await client.LoadGetEvents(n);
            Console.WriteLine($"OK={ok} FAIL={fail} time={ms} ms (~{(n * 1000.0 / Math.Max(ms, 1)):F1} req/s)");
            continue;
        }
        if (choice == "27")
        {
            Console.Write("сколько Propose (например 20): ");
            int n = int.Parse(Console.ReadLine() ?? "20");
            Console.WriteLine("нагрузка Propose × " + n + " ...");
            var (ok, fail, ms) = await client.LoadPropose(n);
            Console.WriteLine($"OK={ok} FAIL={fail} time={ms} ms");
            continue;
        }
        if (choice == "28")
        {
            Console.WriteLine("--- авто-демо ---");
            Console.WriteLine("health: " + await client.GetHealthRaw());
            response = await client.Send(RequestBuilder.GetEvents());
            Console.WriteLine("GetEvents: " + (response.Success ? "OK" : response.Message));
            response = await client.Send(RequestBuilder.GetClusterStatus());
            Console.WriteLine("Cluster: " + (response.Success ? "OK" : response.Message));
            response = await client.Send(RequestBuilder.Propose("Reserved"));
            Console.WriteLine("Propose: " + response.Message);
            response = await client.Send(RequestBuilder.GetPubSubStatus());
            Console.WriteLine("Pub/Sub: " + (response.Success ? "OK" : response.Message));
            var load = await client.LoadGetEvents(20, 5);
            Console.WriteLine($"Load GetEvents×20: OK={load.ok} FAIL={load.fail} {load.ms}ms");
            Console.WriteLine("--- конец демо ---");
            continue;
        }
        if (choice == "1")
            response = await client.Send(RequestBuilder.GetEvents());
        else if (choice == "2")
        {
            Console.Write("eventId: ");
            int eventId = int.Parse(Console.ReadLine() ?? "0");
            Console.Write("seatId: ");
            int seatId = int.Parse(Console.ReadLine() ?? "0");
            Console.Write("имя: ");
            string name = Console.ReadLine() ?? "";
            Console.Write("email: ");
            string email = Console.ReadLine() ?? "";
            response = await client.Send(RequestBuilder.ReserveSeat(eventId, seatId, name, email));
        }
        else if (choice == "3")
        {
            Console.Write("ticketId: ");
            int ticketId = int.Parse(Console.ReadLine() ?? "0");
            response = await client.Send(RequestBuilder.BuyTicket(ticketId));
        }
        else if (choice == "4")
        {
            Console.Write("ticketId: ");
            int ticketId = int.Parse(Console.ReadLine() ?? "0");
            response = await client.Send(RequestBuilder.CancelTicket(ticketId));
        }
        else if (choice == "5")
            response = await client.Send(RequestBuilder.GetReplicasState());
        else if (choice == "6")
            response = await client.Send(RequestBuilder.ResetDb());
        else if (choice == "7")
            response = await client.Send(RequestBuilder.GetPubSubStatus());
        else if (choice == "8")
        {
            Console.Write("имя (SeatService/Logger/NotificationService): ");
            string n = Console.ReadLine() ?? "SeatService";
            response = await client.Send(RequestBuilder.FailSubscriber(n));
        }
        else if (choice == "9")
        {
            Console.Write("имя: ");
            string n = Console.ReadLine() ?? "SeatService";
            response = await client.Send(RequestBuilder.RecoverSubscriber(n));
        }
        else if (choice == "10")
            response = await client.Send(RequestBuilder.EnableAudit());
        else if (choice == "11")
        {
            Console.Write("Broker2? (y/n): ");
            bool sec = (Console.ReadLine() ?? "").Trim().ToLower() == "y";
            response = await client.Send(RequestBuilder.SwitchBroker(sec));
        }
        else if (choice == "12")
            response = await client.Send(RequestBuilder.FailBroker("Broker1"));
        else if (choice == "13")
            response = await client.Send(RequestBuilder.RecoverBroker("Broker1"));
        else if (choice == "14")
            response = await client.Send(RequestBuilder.GetAnalytics());
        else if (choice == "15")
            response = await client.Send(RequestBuilder.GetClusterStatus());
        else if (choice == "16")
            response = await client.Send(RequestBuilder.ElectLeader());
        else if (choice == "17")
        {
            Console.Write("NodeId (1-5): ");
            int id = int.Parse(Console.ReadLine() ?? "5");
            response = await client.Send(RequestBuilder.FailNode(id));
        }
        else if (choice == "18")
        {
            Console.Write("NodeId (1-5): ");
            int id = int.Parse(Console.ReadLine() ?? "5");
            response = await client.Send(RequestBuilder.RecoverNode(id));
        }
        else if (choice == "19")
            response = await client.Send(RequestBuilder.CheckHeartbeats());
        else if (choice == "20")
        {
            Console.Write("ReservationStatus (Reserved/Paid/Cancelled/...): ");
            string v = Console.ReadLine() ?? "Reserved";
            response = await client.Send(RequestBuilder.Propose(v));
        }
        else if (choice == "21")
            response = await client.Send(RequestBuilder.GetClusterLog());
        else if (choice == "22")
        {
            Console.Write("номер эксперимента (1-4): ");
            int n = int.Parse(Console.ReadLine() ?? "1");
            response = await client.Send(RequestBuilder.RunExperiment(n));
        }
        else if (choice == "23")
        {
            Console.Write("NodeId: ");
            int id = int.Parse(Console.ReadLine() ?? "1");
            Console.Write("YES? (y/n): ");
            bool yes = (Console.ReadLine() ?? "y").Trim().ToLower() != "n";
            response = await client.Send(RequestBuilder.SetNodeVote(id, yes));
        }
        else if (choice == "24")
            response = await client.Send(RequestBuilder.ResetCluster());
        else
        {
            Console.WriteLine("нет такого пункта");
            continue;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine("ОШИБКА: " + ex.Message);
        continue;
    }

    Console.WriteLine(response.Success ? "OK" : "ОШИБКА");
    Console.WriteLine(response.Message);
    if (response.Event != null)
        Console.WriteLine("event: " + response.Event);
    if (response.Data != null)
        Console.WriteLine(JsonSerializer.Serialize(response.Data, jsonOptions));
}
