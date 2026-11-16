using System.Collections.Concurrent;
using Shared;

namespace Server.PubSub;

public class EventBroker
{
    public string Name { get; }
    public bool Available { get; set; } = true;

    readonly Dictionary<string, List<ISubscriber>> subs = new();
    readonly ConcurrentQueue<AppEvent> queue = new();
    readonly int maxRetries;

    public EventBroker(string name, int maxRetries = 3)
    {
        Name = name;
        this.maxRetries = maxRetries;
    }

    public int QueueCount => queue.Count;

    public void Subscribe(string eventType, ISubscriber subscriber)
    {
        if (!subs.ContainsKey(eventType))
            subs[eventType] = new List<ISubscriber>();

        if (!subs[eventType].Contains(subscriber))
            subs[eventType].Add(subscriber);

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {Name} → SUBSCRIBE {subscriber.Name} on {eventType}");
    }

    public IReadOnlyList<ISubscriber> GetSubscribers(string eventType)
    {
        if (!subs.TryGetValue(eventType, out var list))
            return Array.Empty<ISubscriber>();
        return list;
    }

    public void Publish(AppEvent ev)
    {
        if (!Available)
            throw new InvalidOperationException(Name + " UNAVAILABLE");

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {Name} → EVENT RECEIVED {ev.EventType} id={ev.EntityId}");

        queue.Enqueue(ev);
        DeliverFromQueue();
    }

    public void DeliverFromQueue()
    {
        while (queue.TryDequeue(out var ev))
            Deliver(ev);
    }

    void Deliver(AppEvent ev)
    {
        if (!subs.TryGetValue(ev.EventType, out var list) || list.Count == 0)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {Name} → нет подписчиков на {ev.EventType}");
            return;
        }

        var tasks = new List<Task>();
        foreach (var sub in list.ToList())
        {
            var s = sub;
            tasks.Add(Task.Run(() => DeliverToSubscriber(ev, s)));
        }
        Task.WaitAll(tasks.ToArray());
    }

    void DeliverToSubscriber(AppEvent ev, ISubscriber sub)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {Name} → {sub.Name}");

        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                if (!sub.Available)
                    throw new InvalidOperationException(sub.Name + " UNAVAILABLE");

                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {sub.Name} → START attempt={attempt}");
                sub.Handle(ev);
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {sub.Name} → SUCCESS");
                return;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {sub.Name} → FAIL attempt={attempt}: {ex.Message}");
                if (attempt == maxRetries)
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {Name} → delivery FAILED for {sub.Name} (остальные продолжают)");
                else
                    Thread.Sleep(100);
            }
        }
    }
}
