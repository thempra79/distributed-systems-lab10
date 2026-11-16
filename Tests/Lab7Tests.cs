using Server.Consensus;
using Xunit;

namespace Tests;

public class Lab7Tests
{
    [Fact]
    public void CreateNodes_FiveUniqueIds()
    {
        var c = new Cluster(5);
        Assert.Equal(5, c.Nodes.Count);
        var ids = c.Nodes.Select(n => n.Id).ToList();
        Assert.Equal(ids.Distinct().Count(), ids.Count);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, ids.OrderBy(x => x));
    }

    [Fact]
    public void AvailableNodes_AllAtStart()
    {
        var c = new Cluster(5);
        Assert.Equal(5, c.AvailableNodes().Count);
        Assert.All(c.Nodes, n => Assert.Equal(NodeStatus.AVAILABLE, n.Status));
    }

    [Fact]
    public void ElectLeader_MaxIdWins()
    {
        var c = new Cluster(5);
        Assert.Equal(5, c.Leader!.Id);
        Assert.Equal(NodeRole.LEADER, c.GetNode(5)!.Role);
        Assert.All(c.Nodes.Where(n => n.Id != 5), n => Assert.Equal(NodeRole.FOLLOWER, n.Role));
    }

    [Fact]
    public void ElectLeader_OnlyOneLeader()
    {
        var c = new Cluster(5);
        c.ElectLeader();
        Assert.Equal(1, c.Nodes.Count(n => n.Role == NodeRole.LEADER && n.IsAvailable));
    }

    [Fact]
    public void FailedNode_CannotBeLeader()
    {
        var c = new Cluster(5);
        c.FailNode(5);
        Assert.Equal(NodeStatus.FAILED, c.GetNode(5)!.Status);
        Assert.NotEqual(5, c.Leader!.Id);
        Assert.Equal(4, c.Leader.Id);
    }

    [Fact]
    public void DetectLeaderFailure_Reelect()
    {
        var c = new Cluster(5);
        Assert.Equal(5, c.Leader!.Id);
        c.FailNode(5);
        Assert.Equal(4, c.Leader!.Id);
        Assert.Equal(NodeRole.FOLLOWER, c.GetNode(5)!.Role);
    }

    [Fact]
    public void Majority_ForFiveIsThree()
    {
        var c = new Cluster(5);
        Assert.Equal(3, c.Majority);
    }

    [Fact]
    public void Consensus_AllAvailable_Achieved()
    {
        var c = new Cluster(5);
        var r = c.Propose("Reserved");
        Assert.True(r.Success);
        Assert.Equal("CONSENSUS ACHIEVED", r.Message);
        Assert.Equal(5, r.Yes);
        Assert.Equal("Reserved", c.ReservationStatus);
    }

    [Fact]
    public void Consensus_NegativeVotes()
    {
        var c = new Cluster(5);
        c.SetVote(1, false);
        c.SetVote(2, false);
        c.SetVote(3, false);
        var r = c.Propose("Paid");
        Assert.False(r.Success);
        Assert.Equal("CONSENSUS NOT ACHIEVED", r.Message);
        Assert.Equal(2, r.Yes);
        Assert.Equal(3, r.No);
    }

    [Fact]
    public void Consensus_PositiveWithOneFailure()
    {
        var c = new Cluster(5);
        c.FailNode(5);
        var r = c.Propose("Paid");
        Assert.True(r.Success);
        Assert.Equal(4, r.Yes);
        Assert.Equal(1, r.NoResponse);
    }

    [Fact]
    public void Consensus_TwoFailures_StillPossible()
    {
        var c = new Cluster(5);
        c.FailNode(5);
        c.FailNode(4);
        Assert.Equal(3, c.Leader!.Id);
        var r = c.Propose("Cancelled");
        Assert.True(r.Success);
        Assert.Equal(3, r.Yes);
    }

    [Fact]
    public void Consensus_ThreeFailures_Impossible()
    {
        var c = new Cluster(5);
        c.FailNode(5);
        c.FailNode(4);
        c.FailNode(3);
        var r = c.Propose("Expired");
        Assert.False(r.Success);
        Assert.Equal("CONSENSUS NOT ACHIEVED", r.Message);
        Assert.Equal(2, r.Yes);
        Assert.True(r.Yes < c.Majority);
    }

    [Fact]
    public void Heartbeat_DetectsFailedNode()
    {
        var c = new Cluster(5);
        c.GetNode(5)!.Status = NodeStatus.FAILED;
        c.GetNode(5)!.Role = NodeRole.FOLLOWER;
        c.GetNode(4)!.Role = NodeRole.LEADER;
        c.CheckHeartbeats();
        Assert.Contains(c.Log.Snapshot(), line => line.Contains("NO RESPONSE"));
    }

    [Fact]
    public void AfterLeaderChange_ProposeWorks()
    {
        var c = new Cluster(5);
        c.FailNode(5);
        Assert.Equal(4, c.Leader!.Id);
        var r = c.Propose("Confirmed");
        Assert.True(r.Success);
        Assert.Equal(4, r.LeaderId);
    }

    [Fact]
    public void Experiment1_Achieved()
    {
        var c = new Cluster(5);
        Assert.True(c.RunExperiment(1).Success);
    }

    [Fact]
    public void Experiment4_NotAchieved()
    {
        var c = new Cluster(5);
        Assert.False(c.RunExperiment(4).Success);
    }

    [Fact]
    public void RecoverNode_BackToAvailable()
    {
        var c = new Cluster(5);
        c.FailNode(2);
        Assert.Equal(NodeStatus.FAILED, c.GetNode(2)!.Status);
        c.RecoverNode(2);
        Assert.Equal(NodeStatus.AVAILABLE, c.GetNode(2)!.Status);
    }

    [Fact]
    public void Log_ContainsElection()
    {
        var c = new Cluster(5);
        c.ElectLeader();
        var log = c.Log.Snapshot();
        Assert.Contains(log, l => l.Contains("Election started") || l.Contains("elected as LEADER"));
    }

    [Fact]
    public void HandleNodeFailure_SystemContinues()
    {
        var c = new Cluster(5);
        c.FailNode(1);
        c.FailNode(5);
        Assert.NotNull(c.Leader);
        Assert.True(c.Propose("Reserved").Success);
    }
}
