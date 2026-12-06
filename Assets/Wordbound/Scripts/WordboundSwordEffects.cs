using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private readonly Dictionary<Mesh, Vector3[]> swordEdgePoints = new();

        private static bool IsSwordMesh(Mesh mesh) => mesh != null &&
            string.Equals(mesh.name, "sword", System.StringComparison.OrdinalIgnoreCase);

        private static Vector3 SwordTipAxis(Transform root)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                if (IsSwordMesh(filter.sharedMesh))
                    return root.InverseTransformVector(filter.transform.TransformVector(Vector3.back)).normalized;
            return Vector3.zero;
        }

        private static void AimSword(Transform body, Vector3 tipAxis, Vector3 direction)
        {
            if (tipAxis.sqrMagnitude < .001f || direction.sqrMagnitude < .000001f)
                return;
            body.rotation = Quaternion.FromToRotation(body.TransformDirection(tipAxis), direction) * body.rotation;
        }

        private bool AddSwordEdgeEffects(Transform root, GameObject fire, GameObject lightning)
        {
            if (fire == null && lightning == null)
                return false;

            bool added = false;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!IsSwordMesh(mesh) || !mesh.isReadable)
                    continue;

                if (!swordEdgePoints.TryGetValue(mesh, out Vector3[] points))
                {
                    points = SampleBladeEdges(mesh);
                    swordEdgePoints.Add(mesh, points);
                }
                if (points == null)
                    continue;

                float swordLength = filter.transform.TransformVector(Vector3.forward * mesh.bounds.size.z).magnitude;
                for (int index = 0; index < points.Length; index++)
                {
                    bool electric = lightning != null && (fire == null || (index / 2) % 2 == 0);
                    var prefab = electric ? lightning : fire;
                    var position = filter.transform.TransformPoint(points[index]);
                    float scale = Mathf.Clamp(swordLength * (electric ? .075f : .095f), .012f, .16f);
                    var effect = PlayCartoonEffect(prefab, filter.transform, position, scale,
                        attached: true, edgeParticles: true);
                    effect.name = electric ? "Sword edge sparks" : "Sword edge flames";
                }
                added = true;
            }
            return added;
        }

        private static Vector3[] SampleBladeEdges(Mesh mesh)
        {
            const int pointsPerEdge = 10;
            var points = new Vector3[pointsPerEdge * 2];
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var bounds = mesh.bounds;

            for (int sample = 0; sample < pointsPerEdge; sample++)
            {
                // This sword's local Z runs from the blade tip towards the pommel.
                // The cutting edges end before the guard, roughly 63% down the mesh.
                float fraction = Mathf.Lerp(.025f, .61f, sample / (float)(pointsPerEdge - 1));
                float z = Mathf.Lerp(bounds.min.z, bounds.max.z, fraction);
                Vector3 left = new(float.PositiveInfinity, 0, z);
                Vector3 right = new(float.NegativeInfinity, 0, z);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    IncludeIntersection(a, b);
                    IncludeIntersection(b, c);
                    IncludeIntersection(c, a);
                }
                if (left.x > right.x)
                    return null;
                points[sample * 2] = left;
                points[sample * 2 + 1] = right;

                void IncludeIntersection(Vector3 a, Vector3 b)
                {
                    if ((a.z > z) == (b.z > z))
                        return;
                    var point = Vector3.LerpUnclamped(a, b, (z - a.z) / (b.z - a.z));
                    if (point.x < left.x)
                        left = point;
                    if (point.x > right.x)
                        right = point;
                }
            }
            return points;
        }
    }
}
