namespace Server.Consensus;

public enum NodeStatus
{
    AVAILABLE,
    FAILED
}

public enum NodeRole
{
    FOLLOWER,
    LEADER
}

public class ClusterNode
{
    public int Id { get; }
    public NodeStatus Status { get; set; } = NodeStatus.AVAILABLE;
    public NodeRole Role { get; set; } = NodeRole.FOLLOWER;
    public bool VoteYes { get; set; } = true;
    public string? AcceptedValue { get; set; }

    public ClusterNode(int id)
    {
        Id = id;
    }

    public bool IsAvailable => Status == NodeStatus.AVAILABLE;

    public string StatusText => Status.ToString();
    public string RoleText => Role.ToString();

    public override string ToString()
        => $"Node {Id} Status={StatusText} Role={RoleText}";
}
