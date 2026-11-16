using Server.BusinessLogic;
using Shared;

namespace Server;

public class RequestHandler
{
    TicketService service;

    public RequestHandler(TicketService service)
    {
        this.service = service;
    }

    public async Task<ResponseMessage> ProcessAsync(RequestMessage request)
    {
        string clientId = request.ClientId == "" ? "Client" : request.ClientId;
        string op = request.Operation;
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → START {op}");

        try
        {
            ResponseMessage result = await Task.Run(() => service.Handle(request));
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → END {op} ok={result.Success}");
            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {clientId} → ERROR {ex.Message}");
            return new ResponseMessage { Success = false, Message = "Ошибка: " + ex.Message };
        }
    }
}
