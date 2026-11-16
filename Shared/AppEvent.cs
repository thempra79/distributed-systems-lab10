namespace Shared;

public class AppEvent
{
    public string EventType { get; set; } = "";
    public int EntityId { get; set; }
    public string ClientId { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Payload { get; set; } = "";
}
