using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wordbound
{
    internal sealed partial class MedievalCity
    {
        private StorybookCityPlan cityPlan;
        private readonly Dictionary<Transform, Mesh> terrainMeshes = new();
        private readonly List<Mesh> cityPlanSurfaces = new();

        private Vector3 marketPavingCentre;

        internal float GroundHeight(Vector3 position) => cityPlan?.Height(position.x, position.z) ?? 0;

        internal float WalkingSurfaceHeight(Vector3 position)
        {
            float offset = 0;
            Vector2 point = StorybookCityPlan.Flat(position);
            foreach (var segment in cityPlan.Segments)
            {
                float radius = segment.Road.width * .5f;
                if (segment.DistanceSquared(point, out _) <= radius * radius)
                    offset = Mathf.Max(offset, segment.Road.spacing > 0 ? .065f : .045f);
            }

            Vector3 market = marketPavingCentre;
            float marketZ = Mathf.InverseLerp(-7.75f, 7.75f, position.z - market.z);
            if (Mathf.Abs(position.z - market.z) <= 7.75f &&
                Mathf.Abs(position.x - market.x) <= Mathf.Lerp(7f, 9.7f, Mathf.Sin(marketZ * Mathf.PI)))
                offset = .085f;
            return GroundHeight(position) + offset;
        }

        internal Vector3 OnGround(Vector3 position, float offset = 0)
        {
            position.y = GroundHeight(position) + offset;
            return position;
        }

        internal Vector3 Landmark(string name, float xOffset = 0, float zOffset = 0)
        {
            foreach (var landmark in cityPlan.landmarks)
                if (landmark.name == name)
                    return OnGround(landmark.position + new Vector3(xOffset, 0, zOffset));
            return OnGround(new Vector3(xOffset, 0, zOffset));
        }

        private bool IsPlannedWoodland(Rect area)
        {
            return area.xMin >= 49f || area.xMax <= -44f || area.yMin >= 82f || area.yMax <= -18f;
        }

        private void BuildStorybookBlock(Transform block, Rect area, bool woods, Vector2Int id)
        {
            var ground = new GameObject(woods ? "Woodland terrain" : "Village terrain");
            ground.transform.SetParent(block, false);
            int columns = Mathf.CeilToInt(area.width / .9f);
            int rows = Mathf.CeilToInt(area.height / .9f);
            Mesh surface = CreateGroundGrid(ground.name, columns, rows,
                (x, z) => new Vector2(Mathf.Lerp(area.xMin, area.xMax, x), Mathf.Lerp(area.yMin, area.yMax, z)), 0);
            ground.AddComponent<MeshFilter>().sharedMesh = surface;
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = forestGround;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ground.AddComponent<MeshCollider>().sharedMesh = surface;
            terrainMeshes.Add(block, surface);

            if (woods)
                return;
            foreach (var lot in cityPlan.Lots)
            {
                if (!area.Contains(StorybookCityPlan.Flat(lot.Pad.position)))
                    continue;
                BuildStorybookCottage(block, lot.Pad.position, lot.Yaw,
                    new Vector3(lot.Width, 0, lot.Width + .65f), lot.Variant);
            }
            PlantVillageBlock(block, area, id);
        }

        private void PlantVillageBlock(Transform block, Rect area, Vector2Int id)
        {
            var random = new System.Random(Seed(id.x, id.y) ^ cityPlan.seed ^ 0x39d6);
            var planting = new WoodlandBlock(block, area);
            const float grid = 3.45f;
            for (float z = area.yMin + grid * .5f; z < area.yMax; z += grid)
                for (float x = area.xMin + grid * .5f; x < area.xMax; x += grid)
                {
                    var centre = new Vector3(x + Range(random, -.95f, .95f), 0, z + Range(random, -.95f, .95f));
                    if (!cityPlan.CanLandscape(StorybookCityPlan.Flat(centre), .7f))
                        continue;
                    bool tree = random.NextDouble() < .20 &&
                        centre.x > area.xMin + 1.2f && centre.x < area.xMax - 1.2f &&
                        centre.z > area.yMin + 1.2f && centre.z < area.yMax - 1.2f &&
                        cityPlan.CanLandscape(StorybookCityPlan.Flat(centre), 2.4f);
                    if (tree)
                        PlaceForestPlant(planting, random.Next(4) == 0 ? "willow" : "oak", centre,
                            Range(random, 3.1f, 5.4f), 1f, random, true);
                    else if (random.Next(3) == 0)
                        StorybookPiece(block, "Nature/Rock_Medium_2", OnGround(centre, -.14f),
                            new Vector3(Range(random, .68f, 1.5f), Range(random, .36f, .88f), Range(random, .62f, 1.2f)),
                            Range(random, 0, 360));
                    else
                        StorybookPiece(block, "Nature/Bush_Common_Flowers", OnGround(centre, -.045f),
                            new Vector3(Range(random, .85f, 1.65f), Range(random, .54f, 1.12f), 1.17f), Range(random, 0, 360));

                    for (int i = 0; i < 2; i++)
                    {
                        var edge = centre + new Vector3(Range(random, -.95f, .95f), 0, Range(random, -.95f, .95f));
                        if (cityPlan.CanLandscape(StorybookCityPlan.Flat(edge), .55f))
                            PlaceForestPlant(planting, i == 0 ? "grass" : "moss", edge, Range(random, .25f, .49f), 1.2f, random);
                    }
                }
        }

        private Mesh CreateGroundGrid(string label, int columns, int rows,
            System.Func<float, float, Vector2> sample, float offset)
        {
            int stride = columns + 1;
            var vertices = new Vector3[stride * (rows + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[columns * rows * 6];
            int f = 0;
            for (int z = 0; z <= rows; z++)
                for (int x = 0; x <= columns; x++)
                {
                    int v = z * stride + x;
                    Vector2 p = sample(x / (float)columns, z / (float)rows);
                    vertices[v] = new Vector3(p.x, cityPlan.Height(p.x, p.y) + offset, p.y);
                    uv[v] = p / 3.4f;
                    if (z == rows || x == columns)
                        continue;
                    triangles[f++] = v;
                    triangles[f++] = v + stride;
                    triangles[f++] = v + 1;
                    triangles[f++] = v + 1;
                    triangles[f++] = v + stride;
                    triangles[f++] = v + stride + 1;
                }

            var mesh = new Mesh { name = label, vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            if (offset == 0)
            {
                // Evaluate normals from the shared height field so adjoining chunks get identical lighting.
                var normals = new Vector3[vertices.Length];
                const float d = .2f;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var p = vertices[i];
                    normals[i] = new Vector3(cityPlan.Height(p.x - d, p.z) - cityPlan.Height(p.x + d, p.z),
                        2 * d, cityPlan.Height(p.x, p.z - d) - cityPlan.Height(p.x, p.z + d)).normalized;
                }
                mesh.normals = normals;
            }
            return mesh;
        }

        private void BuildPlannedRoads(Transform root)
        {
            var cobbles = QuaterniusMaterial("MI_UnevenBrick");
            foreach (var road in cityPlan.roads)
            {
                var points = road.points;
                var offsets = new Vector2[points.Length];
                var lengths = new float[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 incoming = StorybookCityPlan.Flat(points[i] - points[Mathf.Max(0, i - 1)]).normalized;
                    Vector2 outgoing = StorybookCityPlan.Flat(points[Mathf.Min(points.Length - 1, i + 1)] - points[i]).normalized;
                    Vector2 tangent = (incoming + outgoing).normalized;
                    float miter = Mathf.Max(.72f, Vector2.Dot(tangent, i == 0 ? outgoing : incoming));
                    offsets[i] = new Vector2(tangent.y, -tangent.x) * (road.width * .5f / miter);
                    if (i > 0)
                        lengths[i] = lengths[i - 1] + Vector2.Distance(StorybookCityPlan.Flat(points[i - 1]), StorybookCityPlan.Flat(points[i]));
                }

                float length = lengths[lengths.Length - 1];
                if (length < .01f)
                    continue;
                AddPlannedSurface(root, CreateGroundGrid(road.name, 6, Mathf.CeilToInt(length * 2f), (x, z) =>
                {
                    float distance = z * length;
                    int edge = 1;
                    while (edge < lengths.Length - 1 && lengths[edge] < distance)
                        edge++;
                    float t = Mathf.InverseLerp(lengths[edge - 1], lengths[edge], distance);
                    return Vector2.Lerp(StorybookCityPlan.Flat(points[edge - 1]), StorybookCityPlan.Flat(points[edge]), t)
                        + Vector2.Lerp(offsets[edge - 1], offsets[edge], t) * (x * 2 - 1);
                }, road.spacing > 0 ? .065f : .045f), road.spacing > 0 ? cobbles : path);
            }

            foreach (var lot in cityPlan.Lots)
            {
                if (lot.StreetAccess is not Vector2 entrance)
                    continue;
                Vector2 centre = StorybookCityPlan.Flat(lot.Pad.position);
                Vector2 towardHouse = (centre - entrance).normalized;
                Vector2 across = new Vector2(towardHouse.y, -towardHouse.x) * .64f;
                Vector2 doorstep = centre - towardHouse * (lot.Width * .32f);
                AddPlannedSurface(root, CreateGroundGrid("House approach", 4, 12, (x, z) =>
                    Vector2.Lerp(entrance, doorstep, z) + across * (x * 2 - 1), .042f), path);
            }

            Vector3 market = Landmark("Market square");
            marketPavingCentre = market;
            AddPlannedSurface(root, CreateGroundGrid("Market square paving", 25, 24, (x, z) =>
                new Vector2(market.x + (x * 2 - 1) * Mathf.Lerp(7f, 9.7f, Mathf.Sin(z * Mathf.PI)),
                    market.z + (z * 2 - 1) * 7.75f), .085f), cobbles);
            Vector3 training = Landmark("Training yard");
            AddPlannedSurface(root, CreateGroundGrid("Training yard", 14, 14, (x, z) =>
                new Vector2(training.x + (x * 2 - 1) * 4.8f, training.z + (z * 2 - 1) * 4.2f), .035f), path);
        }

        private void AddPlannedSurface(Transform root, Mesh mesh, Material material)
        {
            var surface = new GameObject(mesh.name);
            surface.transform.SetParent(root, false);
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            surface.AddComponent<MeshRenderer>().sharedMaterial = material;
            cityPlanSurfaces.Add(mesh);
        }
    }
}
