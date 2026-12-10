using Server;                       // пространство имён AppSettings
using Server.BusinessLogic;         // TicketService
using Server.Consensus;             // Cluster (консенсус из прошлых ЛР)
using Server.Database;              // DbConfig, DbBootstrap, ReplicaManager
using Server.PubSub;                // PubSubSetup (из прошлых ЛР)
using Shared;                       // RequestMessage / ResponseMessage

// =============================================================================
// ЛР10 — точка входа сервера (тот же сервер, что ЛР9 + маркер CI_BUILD)
//
// Отличие от ЛР9:
//   Jenkins после Deploy ставит CI_BUILD=<номер сборки>.
//   /health возвращает поле CiBuild — так проверяем, какой билд сейчас в кластере.
// =============================================================================

// Прочитать APP_MODE из env (в k8s приходит из ConfigMap)
AppSettings.Load();

// CI_BUILD ставит Jenkins (kubectl set env ... CI_BUILD=%BUILD_NUMBER%).
// Если переменной нет (локальный запуск) — пишем "local".
string ciBuild = Environment.GetEnvironmentVariable("CI_BUILD") ?? "local";
// Лог при старте: видно в kubectl logs
Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] CI_BUILD={ciBuild}");

// Собрать строки подключения SQL из env (SQL_SERVER=sqlserver в кластере)
DbConfig.Init();

// Ждать SQL Pod и создать базы/таблицы, если их ещё нет.
// true = БД готова; false = сервер всё равно стартует, но операции к БД упадут.
bool dbOk = DbBootstrap.WaitAndEnsure();

// Менеджер Primary/Replica (логика репликации из прошлых ЛР)
var rm = new ReplicaManager();

if (dbOk) // БД поднялась — можно решать, чистить данные или нет
{
    try
    {
        // В Kubernetes несколько Pod сервера делят ОДНУ БД на PVC.
        // ResetBoth при каждом старте Pod затирал бы чужие данные.
        // Поэтому в режиме kubernetes сброс пропускаем.
        if (AppSettings.AppMode.Equals("kubernetes", StringComparison.OrdinalIgnoreCase))
            Console.WriteLine("APP_MODE=kubernetes → skip ResetBoth (общая БД)");
        else
            rm.ResetBoth(); // локально без k8s — можно очистить и засеять демо-данные
    }
    catch (Exception ex)
    {
        // Ошибка очистки не должна валить весь процесс сервера
        Console.WriteLine("Reset БД: " + ex.Message);
    }
}
else
{
    // SQL ещё не готов (или недоступен) — API поднимется, но БД-операции вернут ошибку
    Console.WriteLine("Сервер стартует без БД — операции к БД вернут ошибку.");
}

// Pub/Sub и кластер консенсуса живут ВНУТРИ процесса (не отдельные Pod)
var pubSub = new PubSubSetup();
var cluster = new Cluster(5); // 5 узлов консенсуса в памяти процесса

// Задержка бизнес-логики: из env DELAY_MS (ConfigMap) или 300 мс по умолчанию
int delayMs = 300;
if (int.TryParse(Environment.GetEnvironmentVariable("DELAY_MS"), out int d) && d >= 0)
    delayMs = d; // валидное число из env перезаписывает default

// Создать веб-приложение ASP.NET Core (minimal hosting)
var builder = WebApplication.CreateBuilder(args);

// Singleton = один общий объект на весь процесс (все запросы делят одни и те же службы)
builder.Services.AddSingleton(rm);
builder.Services.AddSingleton(pubSub);
builder.Services.AddSingleton(cluster);
builder.Services.AddSingleton(new TicketService(rm, pubSub, cluster, delayMs)); // бизнес-логика билетов
builder.Services.AddSingleton<RequestHandler>(); // разбор Operation из RequestMessage

var app = builder.Build(); // собрать DI-контейнер и pipeline HTTP

// GET /health:
//   - readinessProbe в Deployment дергает этот путь
//   - клиент ЛР10 (пункт 25) читает CiBuild / AppMode / Db
app.MapGet("/health", () => Results.Ok(new
{
    Status = "OK",                                                      // сервер жив
    AppMode = AppSettings.AppMode,                                      // "kubernetes" в кластере
    CiBuild = Environment.GetEnvironmentVariable("CI_BUILD") ?? "local", // номер сборки Jenkins
    Db = dbOk,                                                          // готова ли БД
    Primary = rm.Primary.StatusText,                                    // статус основной БД
    Replica = rm.Replica.StatusText,                                    // статус реплики
    Leader = cluster.Leader?.Id                                         // id лидера консенсуса
}));

// POST /api — единая точка входа всех операций клиента (GetEvents, ReserveSeat, ...)
app.MapPost("/api", async (RequestMessage request, RequestHandler handler) =>
{
    try
    {
        // RequestHandler выбирает метод TicketService по request.Operation
        return Results.Json(await handler.ProcessAsync(request));
    }
    catch (Exception ex)
    {
        // Любая необработанная ошибка → JSON с Success=false (клиент не падает)
        Console.WriteLine("ошибка: " + ex.Message);
        return Results.Json(new ResponseMessage { Success = false, Message = "Ошибка сервера: " + ex.Message });
    }
});

// В контейнере/Pod нельзя слушать только 127.0.0.1 — Service не достучится.
// ASPNETCORE_URLS задаётся в deployment.yaml как http://+:8080
string urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://0.0.0.0:8080";

Console.WriteLine("ЛР10 Server (CI/CD): " + urls);
Console.WriteLine("APP_MODE=" + AppSettings.AppMode + " CI_BUILD=" + ciBuild);
Console.WriteLine("Primary=" + rm.Primary.StatusText + " Replica=" + rm.Replica.StatusText);
Console.WriteLine("Cluster Leader=Node " + cluster.Leader?.Id);

// Блокирующий запуск HTTP-сервера (процесс живёт, пока его не остановят)
app.Run(urls);
