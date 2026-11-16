namespace Server;

public static class AppSettings
{
    public static string AppMode { get; private set; } = "default";

    public static void Load()
    {
        AppMode = Environment.GetEnvironmentVariable("APP_MODE") ?? "default";
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Application mode: {AppMode}");
    }
}
