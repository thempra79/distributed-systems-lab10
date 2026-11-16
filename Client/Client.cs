using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Shared;

namespace Client;

public class TicketClient
{
    HttpClient http = new HttpClient();
    string url;
    string clientId;

    public TicketClient(string serverUrl, string clientId)
    {
        url = serverUrl.TrimEnd('/');
        this.clientId = clientId;
        http.Timeout = TimeSpan.FromSeconds(60);
    }

    public string Url => url;

    public static string DefaultUrl()
        => Environment.GetEnvironmentVariable("SERVER_URL")?.TrimEnd('/')
           ?? "http://localhost:8080";

    public async Task<ResponseMessage> Send(RequestMessage request)
    {
        request.ClientId = clientId;
        try
        {
            var response = await http.PostAsJsonAsync(url + "/api", request);
            var result = await response.Content.ReadFromJsonAsync<ResponseMessage>();
            if (result == null)
                return new ResponseMessage { Success = false, Message = "Пустой ответ" };
            return result;
        }
        catch (Exception)
        {
            return new ResponseMessage { Success = false, Message = "Сервер недоступен" };
        }
    }

    public async Task<string> GetHealthRaw()
    {
        try
        {
            return await http.GetStringAsync(url + "/health");
        }
        catch (Exception ex)
        {
            return "{\"error\":\"" + ex.Message + "\"}";
        }
    }

    public async Task<(int ok, int fail, long ms)> LoadGetEvents(int count, int parallelism = 8)
    {
        var sw = Stopwatch.StartNew();
        int ok = 0, fail = 0;
        var tasks = new List<Task>();
        using var gate = new SemaphoreSlim(parallelism);
        for (int i = 0; i < count; i++)
        {
            await gate.WaitAsync();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var r = await Send(RequestBuilder.GetEvents());
                    if (r.Success) Interlocked.Increment(ref ok);
                    else Interlocked.Increment(ref fail);
                }
                catch
                {
                    Interlocked.Increment(ref fail);
                }
                finally
                {
                    gate.Release();
                }
            }));
        }
        await Task.WhenAll(tasks);
        sw.Stop();
        return (ok, fail, sw.ElapsedMilliseconds);
    }

    public async Task<(int ok, int fail, long ms)> LoadPropose(int count, int parallelism = 5)
    {
        var sw = Stopwatch.StartNew();
        int ok = 0, fail = 0;
        var tasks = new List<Task>();
        using var gate = new SemaphoreSlim(parallelism);
        for (int i = 0; i < count; i++)
        {
            await gate.WaitAsync();
            int n = i;
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var r = await Send(RequestBuilder.Propose("Load" + n));
                    if (r.Success) Interlocked.Increment(ref ok);
                    else Interlocked.Increment(ref fail);
                }
                catch
                {
                    Interlocked.Increment(ref fail);
                }
                finally
                {
                    gate.Release();
                }
            }));
        }
        await Task.WhenAll(tasks);
        sw.Stop();
        return (ok, fail, sw.ElapsedMilliseconds);
    }
}
