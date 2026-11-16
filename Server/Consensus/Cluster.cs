namespace Server.Consensus;

public class Cluster
{
    readonly object sync = new();
    readonly List<ClusterNode> nodes;
    readonly ClusterLog log = new();

    public int TotalNodes => nodes.Count;
    public int Majority => (TotalNodes / 2) + 1;
    public ClusterLog Log => log;
    public string? LastConsensusValue { get; private set; }
    public string? ReservationStatus { get; private set; }

    public Cluster(int count = 5)
    {
        if (count < 3)
            throw new ArgumentException("Нужно минимум 3 узла");

        nodes = new List<ClusterNode>();
        for (int i = 1; i <= count; i++)
            nodes.Add(new ClusterNode(i));

        ElectLeader("init");
    }

    public IReadOnlyList<ClusterNode> Nodes
    {
        get
        {
            lock (sync)
                return nodes.ToList();
        }
    }

    public ClusterNode? Leader
    {
        get
        {
            lock (sync)
                return nodes.FirstOrDefault(n => n.Role == NodeRole.LEADER && n.IsAvailable);
        }
    }

    public List<ClusterNode> AvailableNodes()
    {
        lock (sync)
            return nodes.Where(n => n.IsAvailable).ToList();
    }

    public ClusterNode? GetNode(int id)
    {
        lock (sync)
            return nodes.FirstOrDefault(n => n.Id == id);
    }

    public object StatusSnapshot()
    {
        lock (sync)
        {
            return new
            {
                Total = TotalNodes,
                Majority,
                Available = nodes.Count(n => n.IsAvailable),
                LeaderId = Leader?.Id,
                ReservationStatus,
                LastConsensusValue,
                Nodes = nodes.Select(n => new
                {
                    n.Id,
                    Status = n.StatusText,
                    Role = n.RoleText,
                    n.VoteYes,
                    n.AcceptedValue
                }).ToList()
            };
        }
    }

    public int ElectLeader(string reason = "manual")
    {
        lock (sync)
        {
            log.Write(reason == "init" ? "Election started" : "New election started");

            foreach (var n in nodes)
            {
                if (n.IsAvailable)
                    log.Write($"Node {n.Id} AVAILABLE");
                else
                    log.Write($"Node {n.Id} FAILED (excluded)");
            }

            foreach (var n in nodes)
                n.Role = NodeRole.FOLLOWER;

            var available = nodes.Where(n => n.IsAvailable).ToList();
            if (available.Count == 0)
            {
                log.Write("Election failed: no AVAILABLE nodes");
                return -1;
            }

            var winner = available.OrderByDescending(n => n.Id).First();
            winner.Role = NodeRole.LEADER;
            log.Write($"Node {winner.Id} elected as LEADER");
            return winner.Id;
        }
    }

    public bool FailNode(int id)
    {
        lock (sync)
        {
            var node = nodes.FirstOrDefault(n => n.Id == id);
            if (node == null)
            {
                log.Write($"ERROR: Node {id} not found");
                return false;
            }

            bool wasLeader = node.Role == NodeRole.LEADER;
            if (wasLeader)
                log.Write($"Node {id} is LEADER");

            node.Status = NodeStatus.FAILED;
            node.Role = NodeRole.FOLLOWER;
            log.Write($"Node {id} → FAILED");

            if (wasLeader)
            {
                log.Write($"Node {id} heartbeat timeout");
                ElectLeaderLocked();
            }

            return true;
        }
    }

    public bool RecoverNode(int id)
    {
        lock (sync)
        {
            var node = nodes.FirstOrDefault(n => n.Id == id);
            if (node == null)
            {
                log.Write($"ERROR: Node {id} not found");
                return false;
            }

            node.Status = NodeStatus.AVAILABLE;
            node.Role = NodeRole.FOLLOWER;
            log.Write($"Node {id} → AVAILABLE");
            return true;
        }
    }

    public object CheckHeartbeats()
    {
        lock (sync)
        {
            var results = new List<object>();
            var leader = nodes.FirstOrDefault(n => n.Role == NodeRole.LEADER);

            foreach (var from in nodes.Where(n => n.IsAvailable))
            {
                foreach (var to in nodes)
                {
                    if (from.Id == to.Id)
                        continue;

                    if (to.IsAvailable)
                    {
                        log.Write($"Node {from.Id} → HEARTBEAT → Node {to.Id}");
                        log.Write($"Node {to.Id} → ALIVE");
                        results.Add(new { From = from.Id, To = to.Id, Response = "ALIVE" });
                    }
                    else
                    {
                        log.Write($"Node {from.Id} → HEARTBEAT → Node {to.Id}");
                        log.Write($"Node {to.Id} → NO RESPONSE");
                        log.Write($"Node {to.Id} → HEARTBEAT TIMEOUT");
                        results.Add(new { From = from.Id, To = to.Id, Response = "NO RESPONSE" });
                    }
                }
            }

            bool leaderFailed = leader != null && !leader.IsAvailable;
            if (leaderFailed)
            {
                log.Write($"Node {leader!.Id} → FAILED (detected by heartbeat)");
                ElectLeaderLocked();
            }
            else if (nodes.Count(n => n.Role == NodeRole.LEADER && n.IsAvailable) == 0)
            {
                ElectLeaderLocked();
            }

            return new
            {
                LeaderId = Leader?.Id,
                Results = results,
                Nodes = nodes.Select(n => new { n.Id, Status = n.StatusText, Role = n.RoleText }).ToList()
            };
        }
    }

    public ConsensusResult Propose(string value)
    {
        lock (sync)
            return ProposeLocked(value);
    }

    public ConsensusResult RunExperiment(int number)
    {
        lock (sync)
        {
            ResetNodesLocked();
            log.Write($"=== Experiment {number} ===");

            if (number == 1)
            {
                ElectLeaderLocked();
                return ProposeLocked("Confirmed");
            }

            if (number == 2)
            {
                ElectLeaderLocked();
                FailNodeLocked(5);
                return ProposeLocked("Paid");
            }

            if (number == 3)
            {
                ElectLeaderLocked();
                FailNodeLocked(5);
                FailNodeLocked(4);
                return ProposeLocked("Cancelled");
            }

            if (number == 4)
            {
                ElectLeaderLocked();
                FailNodeLocked(5);
                FailNodeLocked(4);
                FailNodeLocked(3);
                return ProposeLocked("Expired");
            }

            return new ConsensusResult
            {
                Success = false,
                Message = "Неизвестный эксперимент (1-4)"
            };
        }
    }

    ConsensusResult ProposeLocked(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            log.Write("ERROR: empty proposal");
            return new ConsensusResult
            {
                Success = false,
                Message = "Пустое предложение",
                Proposed = value,
                Majority = Majority
            };
        }

        EnsureSingleLeaderLocked();
        var leader = nodes.FirstOrDefault(n => n.Role == NodeRole.LEADER && n.IsAvailable);
        if (leader == null)
        {
            log.Write("ERROR: no LEADER available");
            return new ConsensusResult
            {
                Success = false,
                Message = "Нет доступного лидера",
                Proposed = value,
                Majority = Majority
            };
        }

        log.Write($"Leader Node {leader.Id} → PROPOSE ReservationStatus={value}");

        int yes = 0;
        int no = 0;
        int noResponse = 0;
        var votes = new List<VoteRecord>();

        foreach (var n in nodes)
        {
            if (!n.IsAvailable)
            {
                log.Write($"Node {n.Id} → NO RESPONSE");
                noResponse++;
                votes.Add(new VoteRecord { NodeId = n.Id, Vote = "NO RESPONSE" });
                continue;
            }

            if (n.VoteYes)
            {
                n.AcceptedValue = value;
                log.Write($"Node {n.Id} → YES");
                yes++;
                votes.Add(new VoteRecord { NodeId = n.Id, Vote = "YES" });
            }
            else
            {
                log.Write($"Node {n.Id} → NO");
                no++;
                votes.Add(new VoteRecord { NodeId = n.Id, Vote = "NO" });
            }
        }

        log.Write($"YES = {yes}");
        log.Write($"NO = {no}");
        log.Write($"NO RESPONSE = {noResponse}");
        log.Write($"Majority = {Majority}");

        bool achieved = yes >= Majority;
        if (achieved)
        {
            LastConsensusValue = value;
            ReservationStatus = value;
            log.Write("CONSENSUS ACHIEVED");
        }
        else
        {
            log.Write("CONSENSUS NOT ACHIEVED");
        }

        return new ConsensusResult
        {
            Success = achieved,
            Message = achieved ? "CONSENSUS ACHIEVED" : "CONSENSUS NOT ACHIEVED",
            Proposed = value,
            LeaderId = leader.Id,
            Yes = yes,
            No = no,
            NoResponse = noResponse,
            Majority = Majority,
            Available = nodes.Count(n => n.IsAvailable),
            ReservationStatus = ReservationStatus,
            Votes = votes
        };
    }

    public void SetVote(int nodeId, bool yes)
    {
        lock (sync)
        {
            var n = nodes.FirstOrDefault(x => x.Id == nodeId);
            if (n == null)
                return;
            n.VoteYes = yes;
            log.Write($"Node {nodeId} VoteYes={yes}");
        }
    }

    public void Reset()
    {
        lock (sync)
        {
            ResetNodesLocked();
            log.Clear();
            LastConsensusValue = null;
            ReservationStatus = null;
            ElectLeaderLocked();
            log.Write("Cluster reset");
        }
    }

    void ResetNodesLocked()
    {
        foreach (var n in nodes)
        {
            n.Status = NodeStatus.AVAILABLE;
            n.Role = NodeRole.FOLLOWER;
            n.VoteYes = true;
            n.AcceptedValue = null;
        }
        LastConsensusValue = null;
        ReservationStatus = null;
    }

    void FailNodeLocked(int id)
    {
        var node = nodes.First(n => n.Id == id);
        bool wasLeader = node.Role == NodeRole.LEADER;
        if (wasLeader)
            log.Write($"Node {id} is LEADER");
        node.Status = NodeStatus.FAILED;
        node.Role = NodeRole.FOLLOWER;
        log.Write($"Node {id} → FAILED");
        if (wasLeader)
        {
            log.Write($"Node {id} heartbeat timeout");
            ElectLeaderLocked();
        }
    }

    void ElectLeaderLocked()
    {
        log.Write("Election started");
        foreach (var n in nodes)
        {
            if (n.IsAvailable)
                log.Write($"Node {n.Id} AVAILABLE");
            else
                log.Write($"Node {n.Id} excluded");
        }

        foreach (var n in nodes)
            n.Role = NodeRole.FOLLOWER;

        var available = nodes.Where(n => n.IsAvailable).ToList();
        if (available.Count == 0)
        {
            log.Write("Election failed: no AVAILABLE nodes");
            return;
        }

        var winner = available.OrderByDescending(n => n.Id).First();
        winner.Role = NodeRole.LEADER;
        log.Write($"Node {winner.Id} elected as LEADER");
        EnsureSingleLeaderLocked();
    }

    void EnsureSingleLeaderLocked()
    {
        var leaders = nodes.Where(n => n.Role == NodeRole.LEADER && n.IsAvailable).ToList();
        if (leaders.Count <= 1)
            return;

        var keep = leaders.OrderByDescending(n => n.Id).First();
        foreach (var n in leaders)
        {
            if (n.Id != keep.Id)
                n.Role = NodeRole.FOLLOWER;
        }
        log.Write($"Single leader enforced: Node {keep.Id}");
    }
}
