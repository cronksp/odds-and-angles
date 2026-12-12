using OddsAndAngles.Core.Models;

namespace OddsAndAngles.Core.Map;

public sealed record MapNode(
    NodeId Id,
    string DisplayName,
    bool IsBombSite,
    IReadOnlyList<NodeId> AdjacentNodes,
    IReadOnlyList<NodeId> SightlineNodes);

public sealed class MapGraph
{
    private readonly Dictionary<NodeId, MapNode> _nodes;
    private readonly HashSet<(NodeId, NodeId)> _edges;
    private readonly HashSet<(NodeId, NodeId)> _sightlines;

    private MapGraph(
        Dictionary<NodeId, MapNode> nodes,
        HashSet<(NodeId, NodeId)> edges,
        HashSet<(NodeId, NodeId)> sightlines)
    {
        _nodes = nodes;
        _edges = edges;
        _sightlines = sightlines;
    }

    public IReadOnlyDictionary<NodeId, MapNode> Nodes => _nodes;

    public static MapGraph CreateThreeLaneArena()
    {
        var adjacencyMap = new Dictionary<NodeId, List<NodeId>>
        {
            [NodeId.AttackerBase] = [],
            [NodeId.WestLane] = [],
            [NodeId.CenterLane] = [],
            [NodeId.EastLane] = [],
            [NodeId.AlphaZone] = [],
            [NodeId.BravoZone] = [],
            [NodeId.DefenderBase] = []
        };

        var sightlineMap = new Dictionary<NodeId, List<NodeId>>
        {
            [NodeId.AttackerBase] = [],
            [NodeId.WestLane] = [],
            [NodeId.CenterLane] = [],
            [NodeId.EastLane] = [],
            [NodeId.AlphaZone] = [],
            [NodeId.BravoZone] = [],
            [NodeId.DefenderBase] = []
        };

        var edges = new HashSet<(NodeId, NodeId)>();
        var sightlines = new HashSet<(NodeId, NodeId)>();

        void AddEdge(NodeId a, NodeId b)
        {
            if (edges.Add((a, b)))
            {
                adjacencyMap[a].Add(b);
            }
            if (edges.Add((b, a)))
            {
                adjacencyMap[b].Add(a);
            }
        }

        void AddSightline(NodeId a, NodeId b)
        {
            if (sightlines.Add((a, b)))
            {
                sightlineMap[a].Add(b);
            }
            if (sightlines.Add((b, a)))
            {
                sightlineMap[b].Add(a);
            }
        }

        AddEdge(NodeId.AttackerBase, NodeId.WestLane);
        AddEdge(NodeId.AttackerBase, NodeId.CenterLane);
        AddEdge(NodeId.AttackerBase, NodeId.EastLane);
        AddEdge(NodeId.WestLane, NodeId.AlphaZone);
        AddEdge(NodeId.CenterLane, NodeId.AlphaZone);
        AddEdge(NodeId.CenterLane, NodeId.BravoZone);
        AddEdge(NodeId.CenterLane, NodeId.DefenderBase);
        AddEdge(NodeId.EastLane, NodeId.BravoZone);
        AddEdge(NodeId.AlphaZone, NodeId.DefenderBase);
        AddEdge(NodeId.BravoZone, NodeId.DefenderBase);

        AddSightline(NodeId.AttackerBase, NodeId.CenterLane);
        AddSightline(NodeId.CenterLane, NodeId.DefenderBase);
        AddSightline(NodeId.WestLane, NodeId.AlphaZone);
        AddSightline(NodeId.EastLane, NodeId.BravoZone);

        var nodes = new Dictionary<NodeId, MapNode>();
        foreach (var nodeId in Enum.GetValues<NodeId>())
        {
            adjacencyMap[nodeId].Sort();
            sightlineMap[nodeId].Sort();

            bool isBombSite = nodeId is NodeId.AlphaZone or NodeId.BravoZone;
            nodes[nodeId] = new MapNode(
                nodeId,
                nodeId.ToString(),
                isBombSite,
                adjacencyMap[nodeId].AsReadOnly(),
                sightlineMap[nodeId].AsReadOnly());
        }

        return new MapGraph(nodes, edges, sightlines);
    }

    public bool AreAdjacent(NodeId a, NodeId b) => _edges.Contains((a, b));

    public bool HasSightline(NodeId a, NodeId b) => _sightlines.Contains((a, b));

    public bool IsWithinSoundRadius(NodeId a, NodeId b) => a == b || _edges.Contains((a, b));

    public bool IsBombSite(NodeId node) => _nodes[node].IsBombSite;

    public IReadOnlyList<NodeId> GetAdjacent(NodeId node) => _nodes[node].AdjacentNodes;

    public IReadOnlyList<NodeId> GetSightlineTargets(NodeId node) => _nodes[node].SightlineNodes;

    public IReadOnlyList<NodeId> GetNodesWithinSteps(NodeId origin, int maxSteps)
    {
        if (maxSteps <= 0)
        {
            return [];
        }

        var visited = new Dictionary<NodeId, int> { [origin] = 0 };
        var queue = new Queue<NodeId>();
        queue.Enqueue(origin);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            int depth = visited[current];
            if (depth >= maxSteps)
            {
                continue;
            }

            foreach (var neighbor in _nodes[current].AdjacentNodes)
            {
                if (!visited.ContainsKey(neighbor))
                {
                    visited[neighbor] = depth + 1;
                    queue.Enqueue(neighbor);
                }
            }
        }

        return visited
            .Where(kv => kv.Value > 0 && kv.Value <= maxSteps)
            .Select(kv => kv.Key)
            .OrderBy(n => n)
            .ToList();
    }

    /// <summary>
    /// Returns the shortest path of nodes to step through after <paramref name="from"/> to reach <paramref name="to"/>.
    /// </summary>
    public IReadOnlyList<NodeId> FindShortestPath(NodeId from, NodeId to)
    {
        if (from == to)
        {
            return [];
        }

        var parent = new Dictionary<NodeId, NodeId> { [from] = from };
        var queue = new Queue<NodeId>();
        queue.Enqueue(from);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == to)
            {
                break;
            }

            foreach (var neighbor in _nodes[current].AdjacentNodes)
            {
                if (!parent.ContainsKey(neighbor))
                {
                    parent[neighbor] = current;
                    queue.Enqueue(neighbor);
                }
            }
        }

        if (!parent.ContainsKey(to))
        {
            return [];
        }

        var path = new List<NodeId>();
        var cursor = to;
        while (cursor != from)
        {
            path.Add(cursor);
            cursor = parent[cursor];
        }

        path.Reverse();
        return path;
    }
}
