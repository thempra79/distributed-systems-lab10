using Shared;

namespace Server.PubSub;

public interface ISubscriber
{
    string Name { get; }
    bool Available { get; set; }
    int DelayMs { get; }
    void Handle(AppEvent ev);
}
