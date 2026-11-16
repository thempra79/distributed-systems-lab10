using System.Text.Json;

namespace Shared;

public class RequestMessage
{
    public string ClientId { get; set; } = "";
    public string Operation { get; set; } = "";
    public JsonElement? Data { get; set; }
}

public class ResponseMessage
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public object? Data { get; set; }
    public string? Event { get; set; }
}
