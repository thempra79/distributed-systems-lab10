using Server;
using Server.BusinessLogic;
using Server.Consensus;
using Server.Database;
using Server.PubSub;
using Shared;

AppSettings.Load();
string ciBuild = Environment.GetEnvironmentVariable("CI_BUILD") ?? "local";
Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] CI_BUILD={ciBuild}");
DbConfig.Init();

bool dbOk = DbBootstrap.WaitAndEnsure();
var rm = new ReplicaManager();
if (dbOk)
{
    try
    {
        // в Kubernetes несколько Pod делят одну БД — не очищаем её при каждом старте
        if (AppSettings.AppMode.Equals("kubernetes", StringComparison.OrdinalIgnoreCase))
            Console.WriteLine("APP_MODE=kubernetes → skip ResetBoth (общая БД)");
        else
            rm.ResetBoth();
    }
    catch (Exception ex)
    {
        Console.WriteLine("Reset БД: " + ex.Message);
    }
}
else
{
    Console.WriteLine("Сервер стартует без БД — операции к БД вернут ошибку.");
}

var pubSub = new PubSubSetup();
var cluster = new Cluster(5);

int delayMs = 300;
if (int.TryParse(Environment.GetEnvironmentVariable("DELAY_MS"), out int d) && d >= 0)
    delayMs = d;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(rm);
builder.Services.AddSingleton(pubSub);
builder.Services.AddSingleton(cluster);
builder.Services.AddSingleton(new TicketService(rm, pubSub, cluster, delayMs));
builder.Services.AddSingleton<RequestHandler>();
var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new
{
    Status = "OK",
    AppMode = AppSettings.AppMode,
    CiBuild = Environment.GetEnvironmentVariable("CI_BUILD") ?? "local",
    Db = dbOk,
    Primary = rm.Primary.StatusText,
    Replica = rm.Replica.StatusText,
    Leader = cluster.Leader?.Id
}));

app.MapPost("/api", async (RequestMessage request, RequestHandler handler) =>
{
    try
    {
        return Results.Json(await handler.ProcessAsync(request));
    }
    catch (Exception ex)
    {
        Console.WriteLine("ошибка: " + ex.Message);
        return Results.Json(new ResponseMessage { Success = false, Message = "Ошибка сервера: " + ex.Message });
    }
});

string urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://0.0.0.0:8080";
Console.WriteLine("ЛР10 Server (CI/CD): " + urls);
Console.WriteLine("APP_MODE=" + AppSettings.AppMode + " CI_BUILD=" + ciBuild);
Console.WriteLine("Primary=" + rm.Primary.StatusText + " Replica=" + rm.Replica.StatusText);
Console.WriteLine("Cluster Leader=Node " + cluster.Leader?.Id);
app.Run(urls);
