using System.Text.Json;
using Shared;

namespace Client;

public static class RequestBuilder
{
    public static RequestMessage GetEvents()
        => new() { Operation = "GetEvents" };

    public static RequestMessage ReserveSeat(int eventId, int seatId, string name, string email)
        => new()
        {
            Operation = "ReserveSeat",
            Data = JsonSerializer.SerializeToElement(new
            {
                EventId = eventId,
                SeatId = seatId,
                CustomerName = name,
                CustomerEmail = email
            })
        };

    public static RequestMessage BuyTicket(int ticketId)
        => new()
        {
            Operation = "BuyTicket",
            Data = JsonSerializer.SerializeToElement(new { TicketId = ticketId })
        };

    public static RequestMessage CancelTicket(int ticketId)
        => new()
        {
            Operation = "CancelTicket",
            Data = JsonSerializer.SerializeToElement(new { TicketId = ticketId })
        };

    public static RequestMessage GetReplicasState()
        => new() { Operation = "GetReplicasState" };

    public static RequestMessage GetInstancesStatus()
        => new() { Operation = "GetInstancesStatus" };

    public static RequestMessage FailPrimary()
        => new() { Operation = "FailPrimary" };

    public static RequestMessage RecoverPrimary()
        => new() { Operation = "RecoverPrimary" };

    public static RequestMessage Sync()
        => new() { Operation = "Sync" };

    public static RequestMessage ResetDb()
        => new() { Operation = "ResetDb" };

    public static RequestMessage FailSubscriber(string name)
        => new()
        {
            Operation = "FailSubscriber",
            Data = JsonSerializer.SerializeToElement(new { Name = name })
        };

    public static RequestMessage RecoverSubscriber(string name)
        => new()
        {
            Operation = "RecoverSubscriber",
            Data = JsonSerializer.SerializeToElement(new { Name = name })
        };

    public static RequestMessage EnableAudit()
        => new() { Operation = "EnableAudit" };

    public static RequestMessage SwitchBroker(bool secondary)
        => new()
        {
            Operation = "SwitchBroker",
            Data = JsonSerializer.SerializeToElement(new { Secondary = secondary })
        };

    public static RequestMessage FailBroker(string name)
        => new()
        {
            Operation = "FailBroker",
            Data = JsonSerializer.SerializeToElement(new { Name = name })
        };

    public static RequestMessage RecoverBroker(string name)
        => new()
        {
            Operation = "RecoverBroker",
            Data = JsonSerializer.SerializeToElement(new { Name = name })
        };

    public static RequestMessage GetAnalytics()
        => new() { Operation = "GetAnalytics" };

    public static RequestMessage GetPubSubStatus()
        => new() { Operation = "GetPubSubStatus" };

    public static RequestMessage GetClusterStatus()
        => new() { Operation = "GetClusterStatus" };

    public static RequestMessage ElectLeader()
        => new() { Operation = "ElectLeader" };

    public static RequestMessage FailNode(int nodeId)
        => new()
        {
            Operation = "FailNode",
            Data = JsonSerializer.SerializeToElement(new { NodeId = nodeId })
        };

    public static RequestMessage RecoverNode(int nodeId)
        => new()
        {
            Operation = "RecoverNode",
            Data = JsonSerializer.SerializeToElement(new { NodeId = nodeId })
        };

    public static RequestMessage CheckHeartbeats()
        => new() { Operation = "CheckHeartbeats" };

    public static RequestMessage Propose(string value)
        => new()
        {
            Operation = "Propose",
            Data = JsonSerializer.SerializeToElement(new { Value = value })
        };

    public static RequestMessage GetClusterLog()
        => new() { Operation = "GetClusterLog" };

    public static RequestMessage RunExperiment(int number)
        => new()
        {
            Operation = "RunExperiment",
            Data = JsonSerializer.SerializeToElement(new { Number = number })
        };

    public static RequestMessage SetNodeVote(int nodeId, bool yes)
        => new()
        {
            Operation = "SetNodeVote",
            Data = JsonSerializer.SerializeToElement(new { NodeId = nodeId, Yes = yes })
        };

    public static RequestMessage ResetCluster()
        => new() { Operation = "ResetCluster" };
}
