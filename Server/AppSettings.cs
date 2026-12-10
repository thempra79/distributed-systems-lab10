namespace Server;

/// <summary>
/// ЛР10 (то же, что ЛР9) — читает APP_MODE из env.
///
/// Цепочка в кластере:
///   ConfigMap → Deployment env → Environment.GetEnvironmentVariable → AppMode
/// </summary>
public static class AppSettings
{
    // Значение по умолчанию до вызова Load()
    public static string AppMode { get; private set; } = "default";

    /// <summary>Один раз при старте сервера.</summary>
    public static void Load()
    {
        // null → "default"; в k8s будет "kubernetes"
        AppMode = Environment.GetEnvironmentVariable("APP_MODE") ?? "default";
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] Application mode: {AppMode}");
    }
}
