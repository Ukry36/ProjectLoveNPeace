using System.Collections.Generic;
using UnityEngine;

namespace KoreanCoast
{
    [DefaultExecutionOrder(-100)]
    public sealed class KoreaSailingArea : MonoBehaviour
    {
        [SerializeField] private MeshFilter[] landMeshes;
        [SerializeField] private Bounds sailingBounds;
        [SerializeField] private float northernDangerZ;
        [SerializeField, Min(1)] private float gridSize = 32;
        private readonly List<Triangle> triangles = new List<Triangle>();
        private readonly Dictionary<Vector2Int, List<int>> grid = new Dictionary<Vector2Int, List<int>>();
        private struct Triangle { public Vector2 a, b, c; }

        public Bounds SailingBounds => sailingBounds;
        public float NorthernDangerZ => northernDangerZ;
        public bool IsDangerous(Vector3 position) => position.z >= northernDangerZ;
        public float LandHeightAt(Vector3 position)
        {
            float height = 0;
            if (landMeshes == null) return height;
            foreach (var filter in landMeshes)
            {
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                var mesh = filter.sharedMesh; var vertices = mesh.vertices; var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = filter.transform.TransformPoint(vertices[indices[i]]), b = filter.transform.TransformPoint(vertices[indices[i + 1]]), c = filter.transform.TransformPoint(vertices[indices[i + 2]]);
                    Vector2 pa = Project(a), pb = Project(b), pc = Project(c), p = Project(position);
                    float cross = Cross(pb - pa, pc - pa);
                    if (Mathf.Abs(cross) < .00001f) continue;
                    float u = Cross(p - pa, pc - pa) / cross, v = Cross(pb - pa, p - pa) / cross;
                    if (u >= 0 && v >= 0 && u + v <= 1) height = Mathf.Max(height, a.y + u * (b.y - a.y) + v * (c.y - a.y));
                }
            }
            return height;
        }

        public void Initialize(MeshFilter[] meshes, Bounds bounds, float dangerZ)
        {
            landMeshes = meshes;
            sailingBounds = bounds;
            northernDangerZ = dangerZ;
            Rebuild();
        }

        private void Awake() => Rebuild();

        public void Rebuild()
        {
            triangles.Clear();
            grid.Clear();
            if (landMeshes == null) return;
            foreach (var filter in landMeshes)
            {
                if (filter == null || filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh;
                if (!mesh.isReadable)
                {
                    Debug.LogError("Korea land mesh must have Read/Write enabled.", filter);
                    continue;
                }
                var vertices = mesh.vertices;
                var indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var t = new Triangle {
                        a = Project(filter.transform.TransformPoint(vertices[indices[i]])),
                        b = Project(filter.transform.TransformPoint(vertices[indices[i + 1]])),
                        c = Project(filter.transform.TransformPoint(vertices[indices[i + 2]])) };
                    int index = triangles.Count;
                    triangles.Add(t);
                    var min = Cell(Vector2.Min(t.a, Vector2.Min(t.b, t.c)));
                    var max = Cell(Vector2.Max(t.a, Vector2.Max(t.b, t.c)));
                    for (int x = min.x; x <= max.x; x++)
                    for (int z = min.y; z <= max.y; z++)
                    {
                        var key = new Vector2Int(x, z);
                        if (!grid.TryGetValue(key, out var bucket)) grid.Add(key, bucket = new List<int>());
                        bucket.Add(index);
                    }
                }
            }
        }

        public Vector3 Move(Vector3 from, Vector3 displacement, float radius)
        {
            displacement.y = 0;
            var next = Clamp(from + displacement, radius);
            if (IsSeaPath(from, next, radius)) return next;
            var x = Clamp(from + new Vector3(displacement.x, 0, 0), radius);
            if (IsSeaPath(from, x, radius)) from = x;
            var z = Clamp(from + new Vector3(0, 0, displacement.z), radius);
            return IsSeaPath(from, z, radius) ? z : from;
        }

        private Vector3 Clamp(Vector3 position, float radius)
        {
            position.x = Mathf.Clamp(position.x, sailingBounds.min.x + radius, sailingBounds.max.x - radius);
            position.z = Mathf.Clamp(position.z, sailingBounds.min.z + radius, sailingBounds.max.z - radius);
            return position;
        }

        public bool IsSeaPath(Vector3 from, Vector3 to, float radius)
        {
            if (triangles.Count == 0) Rebuild();
            if (triangles.Count == 0) return false;
            var a = Project(from);
            var b = Project(to);
            var margin = Vector2.one * radius;
            var min = Cell(Vector2.Min(a, b) - margin);
            var max = Cell(Vector2.Max(a, b) + margin);
            for (int x = min.x; x <= max.x; x++)
            for (int z = min.y; z <= max.y; z++)
            {
                if (!grid.TryGetValue(new Vector2Int(x, z), out var bucket)) continue;
                foreach (int index in bucket)
                {
                    var t = triangles[index];
                    if (Inside(a, t) || Inside(b, t) || Distance(a, b, t.a, t.b) <= radius * radius ||
                        Distance(a, b, t.b, t.c) <= radius * radius || Distance(a, b, t.c, t.a) <= radius * radius)
                        return false;
                }
            }
            return true;
        }

        private Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / gridSize), Mathf.FloorToInt(p.y / gridSize));
        private static Vector2 Project(Vector3 p) => new Vector2(p.x, p.z);
        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        private static bool Inside(Vector2 p, Triangle t)
        {
            if (Mathf.Abs(Cross(t.b - t.a, t.c - t.a)) < 0.00001f) return false;
            float a = Cross(t.b - t.a, p - t.a), b = Cross(t.c - t.b, p - t.b), c = Cross(t.a - t.c, p - t.c);
            return !((a < 0 || b < 0 || c < 0) && (a > 0 || b > 0 || c > 0));
        }
        private static float PointDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var edge = b - a;
            float t = edge.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, edge) / edge.sqrMagnitude) : 0;
            return (p - a - edge * t).sqrMagnitude;
        }
        private static float Distance(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var ab = b - a;
            var cd = d - c;
            float denominator = Cross(ab, cd);
            if (Mathf.Abs(denominator) > 0.000001f)
            {
                float t = Cross(c - a, cd) / denominator, u = Cross(c - a, ab) / denominator;
                if (t >= 0 && t <= 1 && u >= 0 && u <= 1) return 0;
            }
            return Mathf.Min(Mathf.Min(PointDistance(a, c, d), PointDistance(b, c, d)),
                Mathf.Min(PointDistance(c, a, b), PointDistance(d, a, b)));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(sailingBounds.center, sailingBounds.size);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(new Vector3(sailingBounds.min.x, sailingBounds.center.y, northernDangerZ),
                new Vector3(sailingBounds.max.x, sailingBounds.center.y, northernDangerZ));
        }
    }
}
