namespace Server.Consensus;

public class ConsensusResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public string Proposed { get; set; } = "";
    public int LeaderId { get; set; }
    public int Yes { get; set; }
    public int No { get; set; }
    public int NoResponse { get; set; }
    public int Majority { get; set; }
    public int Available { get; set; }
    public string? ReservationStatus { get; set; }
    public List<VoteRecord> Votes { get; set; } = new();
}

public class VoteRecord
{
    public int NodeId { get; set; }
    public string Vote { get; set; } = "";
}
