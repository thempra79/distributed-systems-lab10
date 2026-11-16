namespace Server.Consensus;

public class ClusterLog
{
    readonly List<string> lines = new();
    readonly object sync = new();

    public void Write(string text)
    {
        string line = $"[{DateTime.Now:HH:mm:ss.fff}] {text}";
        lock (sync)
        {
            lines.Add(line);
        }
        Console.WriteLine(line);
    }

    public List<string> Snapshot()
    {
        lock (sync)
            return lines.ToList();
    }

    public void Clear()
    {
        lock (sync)
            lines.Clear();
    }
}
