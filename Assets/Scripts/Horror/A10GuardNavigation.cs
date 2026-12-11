using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class A10GuardNavigation : MonoBehaviour
{
    private const float Spacing = 0.20f;
    private const float Radius = 0.20f;
    private const float Height = 1.45f;
    private const float ZoneMargin = 0.45f;
    private const float PatrolAreaSize = 2.5f;

    // Keep the existing branch destinations in addition to floor-wide coverage.
    private static readonly string[] MainHallNames =
    {
        "Hanh lang dai phia bac", "Hanh lang dai phia nam"
    };

    private static readonly string[] BranchNames =
    {
        "Loi di ben cau thang A",
        "Sanh A doi dien cau thang", "Loi noi sanh B", "Noi hanh lang B",
        "Sanh B phia sau cau thang", "Sanh truoc B"
    };

    private static readonly string[] AdditionalFloorNames =
    {
        "Loi noi ngoai sanh A", "Mep san ngoai cau thang A", "San phong bac", "San phong nam",
        "CAU_THANG_A chieu nghi tren"
    };

    private static readonly Vector2Int[] Directions =
    {
        Vector2Int.right, Vector2Int.up, new(1, 1), new(1, -1)
    };

    [SerializeField] private Transform floor;
    [SerializeField] private string floorRootName;
    [SerializeField] private bool forbidStairs;

    private sealed class Cell
    {
        public Vector3 Position;
        public readonly List<int> Neighbors = new(8);
    }

    private readonly List<Cell> cells = new();
    private readonly Dictionary<Vector2Int, int> grid = new();
    private readonly HashSet<int> patrolStops = new();
    private readonly HashSet<int> branchStops = new();
    private readonly Queue<int> frontier = new();
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private readonly RaycastHit[] sweepHits = new RaycastHit[16];
    private readonly Collider[] overlaps = new Collider[16];
    private int[] previous;
    private int[] reachable;
    private int reachableCount;
    private Collider student;
    private float floorHeight;

    public Vector3 PositionOf(int cell) => cells[cell].Position;

    public bool Initialize(Vector3 spawn, Collider target, out Vector3 start)
    {
        start = spawn;
        if (!floor && !string.IsNullOrEmpty(floorRootName))
        {
            var floorObject = GameObject.Find(floorRootName);
            if (floorObject) floor = floorObject.transform;
        }
        if (!floor) return false;

        cells.Clear();
        grid.Clear();
        patrolStops.Clear();
        branchStops.Clear();
        student = target;
        var zones = new List<(string Name, Bounds Bounds, bool MainHall)>();
        bool foundHeight = false;
        foreach (var renderer in floor.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled) continue;
            if (forbidStairs && IsStairSurface(renderer.transform)) continue;
            string name = renderer.name.Split('.')[0];
            bool mainHall = Array.IndexOf(MainHallNames, name) >= 0;
            if (!mainHall && Array.IndexOf(BranchNames, name) < 0 &&
                Array.IndexOf(AdditionalFloorNames, name) < 0)
                continue;

            Bounds bounds = renderer.bounds;
            zones.Add((renderer.name, bounds, mainHall));
            if (!foundHeight && mainHall)
            {
                floorHeight = bounds.max.y;
                foundHeight = true;
            }
        }
        if (!foundHeight) return false;

        foreach (var zone in zones)
        {
            if (Mathf.Abs(zone.Bounds.max.y - floorHeight) > 0.4f) continue;
            AddCells(zone.Bounds);
        }
        if (cells.Count < 2) return false;

        foreach (var entry in grid)
        {
            int from = entry.Value;
            // Test each shared edge once and add it in both directions.
            foreach (Vector2Int direction in Directions)
            {
                if (!grid.TryGetValue(entry.Key + direction, out int to)) continue;
                if (!TryTraverseSegment(PositionOf(from), PositionOf(to))) continue;

                cells[from].Neighbors.Add(to);
                cells[to].Neighbors.Add(from);
            }
        }

        int first = -1;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < cells.Count; i++)
        {
            float distance = (PositionOf(i) - spawn).sqrMagnitude;
            if (cells[i].Neighbors.Count == 0 || distance >= nearest) continue;
            first = i;
            nearest = distance;
        }
        if (first < 0) return false;

        previous = new int[cells.Count];
        reachable = new int[cells.Count];
        Traverse(first, -1);
        var hallDistances = MeasureDistanceFromMainHall(zones);
        foreach (string branchName in BranchNames)
            AddBranchStops(branchName, zones, hallDistances);

        AddCoverageStops();
        if (patrolStops.Count < 2) return false;
        start = PositionOf(first);
        return true;
    }

    private void AddCells(Bounds bounds)
    {
        int left = Mathf.CeilToInt((bounds.min.x - ZoneMargin) / Spacing);
        int right = Mathf.FloorToInt((bounds.max.x + ZoneMargin) / Spacing);
        int near = Mathf.CeilToInt((bounds.min.z - ZoneMargin) / Spacing);
        int far = Mathf.FloorToInt((bounds.max.z + ZoneMargin) / Spacing);
        for (int x = left; x <= right; x++)
        {
            for (int z = near; z <= far; z++)
            {
                var key = new Vector2Int(x, z);
                var seed = new Vector3(x * Spacing, floorHeight, z * Spacing);
                if (grid.ContainsKey(key) || !TryGetGround(seed, out Vector3 ground) || !HasClearance(ground))
                    continue;

                grid.Add(key, cells.Count);
                cells.Add(new Cell { Position = ground });
            }
        }
    }

    private int[] MeasureDistanceFromMainHall(List<(string Name, Bounds Bounds, bool MainHall)> zones)
    {
        var distance = new int[cells.Count];
        Array.Fill(distance, -1);
        frontier.Clear();
        for (int i = 0; i < reachableCount; i++)
        {
            int cell = reachable[i];
            foreach (var zone in zones)
            {
                if (!zone.MainHall || !ContainsPoint(zone.Bounds, PositionOf(cell))) continue;
                distance[cell] = 0;
                frontier.Enqueue(cell);
                break;
            }
        }

        while (frontier.Count > 0)
        {
            int cell = frontier.Dequeue();
            foreach (int next in cells[cell].Neighbors)
            {
                if (distance[next] >= 0) continue;
                distance[next] = distance[cell] + 1;
                frontier.Enqueue(next);
            }
        }
        return distance;
    }

    private void AddBranchStops(string branchName, List<(string Name, Bounds Bounds, bool MainHall)> zones,
        int[] hallDistances)
    {
        foreach (var zone in zones)
        {
            if (zone.Name != branchName && !zone.Name.StartsWith(branchName + ".", StringComparison.Ordinal))
                continue;
            if (Mathf.Abs(zone.Bounds.max.y - floorHeight) > 0.4f) continue;

            // Each numbered copy is a separate entrance. Choose a point beyond the main hall.
            int deepest = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < reachableCount; i++)
            {
                int cell = reachable[i];
                Vector3 point = PositionOf(cell);
                if (hallDistances[cell] <= 0 || branchStops.Contains(cell) || !ContainsPoint(zone.Bounds, point))
                    continue;

                float edgeClearance = Mathf.Min(
                    Mathf.Min(point.x - zone.Bounds.min.x, zone.Bounds.max.x - point.x),
                    Mathf.Min(point.z - zone.Bounds.min.z, zone.Bounds.max.z - point.z));
                float score = hallDistances[cell] * Spacing + Mathf.Min(edgeClearance, 0.5f);
                if (score <= bestScore) continue;

                deepest = cell;
                bestScore = score;
            }

            if (deepest < 0) continue;
            patrolStops.Add(deepest);
            branchStops.Add(deepest);
        }
    }

    private static bool ContainsPoint(Bounds bounds, Vector3 point) =>
        point.x >= bounds.min.x && point.x <= bounds.max.x &&
        point.z >= bounds.min.z && point.z <= bounds.max.z &&
        Mathf.Abs(point.y - bounds.max.y) <= 0.45f;

    private void AddCoverageStops()
    {
        // Sample each reachable part of the floor, including rooms whose entrance is clear.
        var stopsByArea = new Dictionary<Vector2Int, (int Cell, float Distance)>();
        for (int i = 0; i < reachableCount; i++)
        {
            int cell = reachable[i];
            Vector3 point = PositionOf(cell);
            var area = new Vector2Int(Mathf.FloorToInt(point.x / PatrolAreaSize),
                Mathf.FloorToInt(point.z / PatrolAreaSize));
            var center = new Vector3((area.x + 0.5f) * PatrolAreaSize, point.y,
                (area.y + 0.5f) * PatrolAreaSize);
            float distance = (point - center).sqrMagnitude;
            if (!stopsByArea.TryGetValue(area, out var existing) || distance < existing.Distance)
                stopsByArea[area] = (cell, distance);
        }

        foreach (var stop in stopsByArea.Values)
            patrolStops.Add(stop.Cell);

        // Short isolated sections can still be patrolled end to end.
        if (patrolStops.Count < 2)
            patrolStops.Add(reachable[reachableCount - 1]);
    }

    public bool PlanPatrol(Vector3 from, HashSet<int> visited, int blocked, List<int> path)
    {
        int start = FindStart(from);
        if (start < 0) return false;

        Traverse(start, blocked);
        int nextStop = -1;
        for (int i = 0; i < reachableCount; i++)
        {
            int cell = reachable[i];
            if (cell == start || !patrolStops.Contains(cell) || visited.Contains(cell)) continue;

            if (nextStop < 0) nextStop = cell;
            if (!branchStops.Contains(cell)) continue;
            nextStop = cell;
            break;
        }
        if (nextStop < 0) return false;

        WritePath(nextStop, path);
        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        foreach (int stop in patrolStops)
            Gizmos.DrawSphere(PositionOf(stop) + Vector3.up * 0.1f, 0.10f);

        Gizmos.color = Color.yellow;
        foreach (int stop in branchStops)
            Gizmos.DrawSphere(PositionOf(stop) + Vector3.up * 0.12f, 0.18f);
    }

    public bool PlanChase(Vector3 from, Vector3 destination, int blocked, List<int> path)
    {
        int start = FindStart(from);
        if (start < 0) return false;

        Traverse(start, blocked);
        int closest = start;
        float best = (PositionOf(start) - destination).sqrMagnitude;
        for (int i = 1; i < reachableCount; i++)
        {
            int cell = reachable[i];
            float distance = (PositionOf(cell) - destination).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            closest = cell;
        }

        WritePath(closest, path);
        return true;
    }

    private int FindStart(Vector3 from)
    {
        int x = Mathf.RoundToInt(from.x / Spacing);
        int z = Mathf.RoundToInt(from.z / Spacing);
        int closest = -1;
        float best = float.PositiveInfinity;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                if (!grid.TryGetValue(new Vector2Int(x + dx, z + dz), out int cell)) continue;

                Vector3 point = PositionOf(cell);
                float distance = (point - from).sqrMagnitude;
                if (distance >= best || !TryTraverseSegment(from, point)) continue;

                best = distance;
                closest = cell;
            }
        }
        return closest;
    }

    private void Traverse(int start, int blocked)
    {
        Array.Fill(previous, -1);
        frontier.Clear();
        previous[start] = start;
        frontier.Enqueue(start);
        reachableCount = 0;
        while (frontier.Count > 0)
        {
            int current = frontier.Dequeue();
            reachable[reachableCount++] = current;
            foreach (int next in cells[current].Neighbors)
            {
                if (next == blocked || previous[next] >= 0) continue;
                previous[next] = current;
                frontier.Enqueue(next);
            }
        }
    }

    private void WritePath(int target, List<int> path)
    {
        path.Clear();
        path.Add(target);
        while (previous[target] != target)
        {
            target = previous[target];
            path.Add(target);
        }
        path.Reverse();
    }

    public bool TryFindForwardStep(Vector3 from, Vector3 direction, out Vector3 to)
    {
        Vector3 candidate = from + direction * (Spacing * 2f);
        return TryGetGround(candidate, out to) && TryTraverseSegment(from, to) && FindStart(to) >= 0;
    }

    public bool TryTraverseSegment(Vector3 from, Vector3 to)
    {
        if (Mathf.Abs(from.y - to.y) > 0.2f || !HasClearance(to))
            return false;

        // Sample between nodes too so a graph edge cannot bridge a stair opening.
        Vector3 offset = Vector3.ProjectOnPlane(to - from, Vector3.up);
        float distance = offset.magnitude;
        int samples = Mathf.Max(1, Mathf.CeilToInt(distance / 0.14f));
        for (int sample = 1; sample <= samples; sample++)
        {
            Vector3 point = Vector3.Lerp(from, to, (float)sample / samples);
            if (!TryGetGround(point, out _)) return false;
        }

        if (distance < 0.001f) return true;

        Capsule(from, out Vector3 bottom, out Vector3 top);
        int count = Physics.CapsuleCastNonAlloc(bottom, top, Radius, offset / distance,
            sweepHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!IsIgnoredCollider(sweepHits[i].collider)) return false;
        }
        return count < sweepHits.Length;
    }

    private bool TryGetGround(Vector3 point, out Vector3 ground)
    {
        ground = point;
        Vector3 origin = new Vector3(point.x, floorHeight + 0.27f, point.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 0.55f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float closest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (forbidStairs && (IsStairSurface(hit.transform) || Mathf.Abs(hit.point.y - floorHeight) > 0.08f)) continue;
            if (!hit.collider.transform.IsChildOf(floor) || hit.normal.y < 0.8f || hit.distance >= closest)
                continue;
            closest = hit.distance;
            ground.y = hit.point.y + 0.025f;
        }
        return closest < float.PositiveInfinity;
    }

    private bool HasClearance(Vector3 point)
    {
        Capsule(point, out Vector3 bottom, out Vector3 top);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, Radius, overlaps,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!IsIgnoredCollider(overlaps[i])) return false;
        }
        return count < overlaps.Length;
    }

    private bool IsStudent(Collider collider) =>
        student && (collider == student || collider.transform.IsChildOf(student.transform));

    private bool IsIgnoredCollider(Collider collider) =>
        collider.transform.IsChildOf(transform) || IsStudent(collider);

    private bool IsStairSurface(Transform surface)
    {
        for (Transform current = surface; current && current != floor; current = current.parent)
        {
            string name = current.name;
            if (name.StartsWith("CAU_THANG", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Cau thang", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Bac thang", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static void Capsule(Vector3 feet, out Vector3 bottom, out Vector3 top)
    {
        bottom = feet + Vector3.up * (Radius + 0.14f);
        top = feet + Vector3.up * (Height - Radius);
    }
}
