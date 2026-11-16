namespace Server.PubSub;

public class PubSubSetup
{
    public EventBroker Broker1 { get; }
    public EventBroker Broker2 { get; }
    public EventPublisher Publisher { get; }

    public LoggerSubscriber Logger { get; } = new();
    public SeatServiceSubscriber SeatService { get; } = new();
    public NotificationServiceSubscriber Notification { get; } = new();
    public AnalyticsServiceSubscriber Analytics { get; } = new();
    public AuditServiceSubscriber? Audit { get; private set; }

    public PubSubSetup()
    {
        Broker1 = new EventBroker("Broker1");
        Broker2 = new EventBroker("Broker2");
        Publisher = new EventPublisher(Broker1, Broker2);
        RegisterDefault(Broker1);
        RegisterDefault(Broker2);
    }

    void RegisterDefault(EventBroker broker)
    {
        broker.Subscribe("SeatReserved", Logger);
        broker.Subscribe("TicketPurchased", Logger);
        broker.Subscribe("TicketCancelled", Logger);

        broker.Subscribe("SeatReserved", SeatService);
        broker.Subscribe("TicketCancelled", SeatService);

        broker.Subscribe("SeatReserved", Notification);
        broker.Subscribe("TicketPurchased", Notification);
        broker.Subscribe("TicketCancelled", Notification);

        broker.Subscribe("SeatReserved", Analytics);
        broker.Subscribe("TicketPurchased", Analytics);
        broker.Subscribe("TicketCancelled", Analytics);
    }

    public void EnableAudit()
    {
        if (Audit != null)
            return;

        Audit = new AuditServiceSubscriber();
        Broker1.Subscribe("SeatReserved", Audit);
        Broker1.Subscribe("TicketPurchased", Audit);
        Broker2.Subscribe("SeatReserved", Audit);
        Broker2.Subscribe("TicketPurchased", Audit);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] AuditService → registered (Publisher не меняли)");
    }
}
