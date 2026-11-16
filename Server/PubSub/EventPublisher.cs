using Shared;

namespace Server.PubSub;

public class EventPublisher
{
    readonly EventBroker broker1;
    readonly EventBroker broker2;

    public bool UseSecondary { get; set; }
    public bool Available { get; set; } = true;

    public EventPublisher(EventBroker broker1, EventBroker broker2)
    {
        this.broker1 = broker1;
        this.broker2 = broker2;
    }

    public EventBroker ActiveBroker => UseSecondary ? broker2 : broker1;

    public string Publish(AppEvent ev)
    {
        if (!Available)
            throw new InvalidOperationException("Publisher UNAVAILABLE");

        var broker = ActiveBroker;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Publisher → PUBLISH {ev.EventType} → {broker.Name}");

        if (!broker.Available)
        {
            var alt = broker == broker1 ? broker2 : broker1;
            if (!alt.Available)
                throw new InvalidOperationException("Все Broker UNAVAILABLE");

            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Publisher → failover to {alt.Name}");
            alt.Publish(ev);
            return alt.Name;
        }

        broker.Publish(ev);
        return broker.Name;
    }
}
