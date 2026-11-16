using Shared;

namespace Server.PubSub;

public class LoggerSubscriber : ISubscriber
{
    public string Name => "Logger";
    public bool Available { get; set; } = true;
    public int DelayMs { get; set; } = 500;

    public void Handle(AppEvent ev)
    {
        Thread.Sleep(DelayMs);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Logger → log {ev.EventType} entity={ev.EntityId} client={ev.ClientId}");
    }
}

public class SeatServiceSubscriber : ISubscriber
{
    public string Name => "SeatService";
    public bool Available { get; set; } = true;
    public int DelayMs { get; set; } = 1500;

    public void Handle(AppEvent ev)
    {
        Thread.Sleep(DelayMs);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] SeatService → update seat state for {ev.EventType} id={ev.EntityId}");
    }
}

public class NotificationServiceSubscriber : ISubscriber
{
    public string Name => "NotificationService";
    public bool Available { get; set; } = true;
    public int DelayMs { get; set; } = 1000;

    public void Handle(AppEvent ev)
    {
        Thread.Sleep(DelayMs);
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] NotificationService → notify client={ev.ClientId} about {ev.EventType}");
    }
}

public class AnalyticsServiceSubscriber : ISubscriber
{
    public string Name => "AnalyticsService";
    public bool Available { get; set; } = true;
    public int DelayMs { get; set; } = 300;

    public Dictionary<string, int> Stats { get; } = new();

    public void Handle(AppEvent ev)
    {
        Thread.Sleep(DelayMs);
        if (!Stats.ContainsKey(ev.EventType))
            Stats[ev.EventType] = 0;
        Stats[ev.EventType]++;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] AnalyticsService → {ev.EventType} count={Stats[ev.EventType]}");
    }
}

public class AuditServiceSubscriber : ISubscriber
{
    public string Name => "AuditService";
    public bool Available { get; set; } = true;
    public int DelayMs { get; set; } = 400;
    public int Received { get; private set; }

    public void Handle(AppEvent ev)
    {
        Thread.Sleep(DelayMs);
        Received++;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] AuditService → audit #{Received} {ev.EventType}");
    }
}
