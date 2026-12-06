using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wordbound
{
    internal sealed partial class MedievalCity : MonoBehaviour
    {
        private const float BlockSize = 24f;
        private const float ViewDistance = 180f;
        private const float OffscreenRetention = 5f;
        private const float StreetBend = 7.5f;
        private const float CobbledDetailDistance = 34f;
        private const float CobbledTileSize = 2.2f;
        private const float PavementWidth = 1.40f;
        private const float StreetSetback = 2.9f;
        private const float LaneSetback = .8f;
        private const int CitySeed = 7419;
        private static readonly float[] LaneEastings = { -10f, 5f, 16f };
        private static readonly float[] LaneNorthings = { -7f, 15f, 38f, 63f };

        private readonly Dictionary<Vector2Int, Transform> blocks = new();
        private readonly Dictionary<Vector2Int, float> lastVisible = new();
        private readonly List<Vector2Int> expired = new();
        private readonly List<(Vector2Int Id, float Distance)> visible = new();
        private readonly Plane[] viewPlanes = new Plane[6];
        private readonly List<MeshFilter> buildings = new();
        private readonly List<Matrix4x4> cobbledTiles = new();
        private readonly Dictionary<Transform, Mesh> pavementMeshes = new();
        private MeshFilter planter;
        private Mesh cobbledTile;
        private Material cobbledTileMaterial;
        private Mesh cube;
        private Mesh gable;
        private Material paving;
        private readonly Material[] pavementMaterials = new Material[7];
        private Material fallbackPavement;
        private Material walls;
        private Material roofs;

        public void Initialise(Camera camera, Vector3 playerPosition, Action<string, int> wildlifeAttack,
            bool storybook = false)
        {
            this.storybook = storybook;
            this.wildlifeAttack = wildlifeAttack;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "South lane boundary")
                {
                    root.SetActive(false);
                    continue;
                }
                if (root.name == "Cobblestone lane")
                {
                    // The original rectangular foundation extended well beyond the dressed street.
                    // Replace it with the same continuous paving used by the surrounding blocks.
                    if (root.TryGetComponent<BoxCollider>(out var foundation))
                        foundation.enabled = false;
                    var mortar = root.transform.Find("Mortar");
                    if (mortar != null && mortar.TryGetComponent<MeshRenderer>(out var bareGround))
                        bareGround.enabled = false;
                }
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.sharedMesh == null)
                        continue;

                    if (root.name.StartsWith("Paving section ", StringComparison.Ordinal) &&
                        filter.TryGetComponent<MeshRenderer>(out var pavingRenderer))
                    {
                        foreach (var material in pavingRenderer.sharedMaterials)
                        {
                            int slot = material == null ? -1 : material.name switch
                            {
                                "Limestone" => 0, "Weathered limestone" => 1, "Pale limestone" => 2,
                                "Light sett" => 3, "Mid sett" => 4, "Dark sett" => 5, "Pale sett" => 6,
                                _ => -1
                            };
                            if (slot >= 0)
                                pavementMaterials[slot] = material;
                        }
                    }
                    if (filter.sharedMesh.name == "MarketCobblestone" &&
                        filter.TryGetComponent<MeshRenderer>(out var cobbleRenderer))
                    {
                        cobbledTile = filter.sharedMesh;
                        cobbledTileMaterial = cobbleRenderer.sharedMaterial;
                    }
                    if ((filter.name.Contains("townhouse", StringComparison.OrdinalIgnoreCase) ||
                         filter.name.StartsWith("ReplacementClothMerchant", StringComparison.Ordinal)) &&
                        filter.TryGetComponent<MeshRenderer>(out _))
                        buildings.Add(filter);
                    else if (filter.name.StartsWith("Meshy Flower Planter", StringComparison.Ordinal) &&
                             filter.TryGetComponent<MeshRenderer>(out _))
                        planter = filter;
                }
            }

            var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            gable = CreateGable();
            var shader = Shader.Find(storybook ? "Universal Render Pipeline/Lit" : "Wordbound/Lane Etching");
            var fallback = sample.GetComponent<MeshRenderer>().sharedMaterial;
            paving = MakeMaterial(shader, fallback, "City cobbles", storybook ? new Color(.38f, .40f, .28f) : new Color(.56f, .55f, .51f), 4);
            forestGround = MakeMaterial(shader, fallback, "Woodland earth", storybook ? new Color(.38f, .49f, .29f) : new Color(.40f, .40f, .29f), 6);
            fallbackPavement = MakeMaterial(shader, fallback, "Street pavement fallback", new Color(.72f, .66f, .55f), 3);
            for (int i = 0; i < pavementMaterials.Length; i++)
                if (pavementMaterials[i] == null)
                    pavementMaterials[i] = fallbackPavement;
            walls = MakeMaterial(shader, fallback, "City lime plaster", new Color(.83f, .71f, .57f), 2);
            roofs = MakeMaterial(shader, fallback, "City roof tiles", new Color(.40f, .27f, .23f), 3);
            Destroy(sample);

            camera.farClipPlane = ViewDistance;
            laneOrigin = playerPosition;
            if (storybook)
            {
                cityPlan = StorybookCityPlan.Load();
                cityPlan.Prepare();
                SetStorybookLighting(camera);
                BuildStorybookStreet();
                PopulateStorybookVillage();
            }
            else
            {
                RenderSettings.fog = false;
                BuildLaneFrontages();
            }
            EnsureNearby(playerPosition);
        }

        public void EnsureNearby(Vector3 position)
        {
            Vector2Int centre = BlockAt(position);
            for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                    EnsureBlock(centre + new Vector2Int(x, z));
        }

        public void Stream(Vector3 position, Camera camera)
        {
            if (storybook)
                UpdateVillageResidents(position, Time.unscaledDeltaTime);

            Vector2Int centre = BlockAt(position);
            EnsureNearby(position);

            GeometryUtility.CalculateFrustumPlanes(camera, viewPlanes);
            Vector3 eye = camera.transform.position;
            float scanDistance = ViewDistance + StreetBend;
            var min = BlockAt(eye - new Vector3(scanDistance, 0, scanDistance));
            var max = BlockAt(eye + new Vector3(scanDistance, 0, scanDistance));
            float now = Time.unscaledTime;
            visible.Clear();
            for (int z = min.y; z <= max.y; z++)
            {
                float south = Boundary(z, LaneNorthings, 53);
                float north = Boundary(z + 1, LaneNorthings, 53);
                for (int x = min.x; x <= max.x; x++)
                {
                    var id = new Vector2Int(x, z);
                    float left = Boundary(x, LaneEastings, 17);
                    float right = Boundary(x + 1, LaneEastings, 17);
                    var bounds = new Bounds(new Vector3((left + right) * .5f, storybook ? 10f : 6f, (south + north) * .5f),
                        new Vector3(right - left + 2f * StreetBend + 4f, storybook ? 28f : 14f, north - south + 2f * StreetBend + 4f));
                    if (!GeometryUtility.TestPlanesAABB(viewPlanes, bounds))
                        continue;
                    if (blocks.ContainsKey(id))
                        lastVisible[id] = now;
                    else
                        visible.Add((id, bounds.SqrDistance(eye)));
                }
            }
            visible.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            for (int i = 0; i < Mathf.Min(visible.Count, 6); i++)
                EnsureBlock(visible[i].Id);

            foreach (var entry in blocks)
            {
                Vector2Int offset = entry.Key - centre;
                if (Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) <= 1 ||
                    HasNearbyHorse(entry.Key, position))
                    lastVisible[entry.Key] = now;
                else if (now - lastVisible[entry.Key] > OffscreenRetention)
                    expired.Add(entry.Key);
            }
            foreach (var id in expired)
            {
                var block = blocks[id];
                if (pavementMeshes.Remove(block, out var pavementMesh))
                    Destroy(pavementMesh);
                if (terrainMeshes.Remove(block, out var terrainMesh))
                    Destroy(terrainMesh);
                if (woodland.Remove(id, out var forest))
                    ClearWildlife(forest);
                Destroy(block.gameObject);
                blocks.Remove(id);
                lastVisible.Remove(id);
            }
            expired.Clear();
            UpdateWoodland(position, eye);
            DrawCobblestones(camera, eye);
        }

        private void DrawCobblestones(Camera camera, Vector3 eye)
        {
            if (cobbledTile == null || cobbledTileMaterial == null ||
                !cobbledTileMaterial.enableInstancing || !SystemInfo.supportsInstancing)
                return;

            // Use the original market tile at walking distance. The underlying paving carries
            // the cobble pattern into the distance without drawing thousands of detailed tiles.
            cobbledTiles.Clear();
            int firstRow = Mathf.FloorToInt((eye.z - CobbledDetailDistance) / CobbledTileSize);
            int lastRow = Mathf.CeilToInt((eye.z + CobbledDetailDistance) / CobbledTileSize);
            int firstColumn = Mathf.FloorToInt((eye.x - CobbledDetailDistance) / CobbledTileSize) - 1;
            int lastColumn = Mathf.CeilToInt((eye.x + CobbledDetailDistance) / CobbledTileSize);
            Bounds tileBounds = cobbledTile.bounds;
            var drawBounds = new Bounds(Vector3.zero, new Vector3(CobbledTileSize, .18f, CobbledTileSize));
            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = firstColumn; column <= lastColumn; column++)
                {
                    float x = (column + .5f * (row & 1)) * CobbledTileSize;
                    float z = row * CobbledTileSize;
                    float dx = x - eye.x;
                    float dz = z - eye.z;
                    float distance = Mathf.Sqrt(dx * dx + dz * dz);
                    if (distance > CobbledDetailDistance)
                        continue;
                    drawBounds.center = new Vector3(x, 0, z);
                    if (!GeometryUtility.TestPlanesAABB(viewPlanes, drawBounds) || IsWoodlandBlock(BlockAt(drawBounds.center)))
                        continue;

                    float relief = 1f - Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(CobbledDetailDistance - 10f, CobbledDetailDistance, distance));
                    // Sink the edge of the detailed area beneath the underlying paving.
                    float baseHeight = Mathf.Lerp(-.115f, -.056f, relief);
                    var scale = new Vector3(CobbledTileSize / tileBounds.size.x, 1.25f,
                        CobbledTileSize / tileBounds.size.z);
                    var rotation = (Seed(column, row) & 1) == 0 ? Quaternion.identity : Quaternion.Euler(0, 180, 0);
                    cobbledTiles.Add(Matrix4x4.TRS(new Vector3(x, baseHeight, z), rotation, scale));
                }
            }

            var render = new RenderParams(cobbledTileMaterial)
            {
                camera = camera,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true
            };
            const int batchSize = 511;
            for (int start = 0; start < cobbledTiles.Count; start += batchSize)
                Graphics.RenderMeshInstanced(render, cobbledTile, 0, cobbledTiles,
                    Mathf.Min(batchSize, cobbledTiles.Count - start), start);
        }

        private static Vector3 BendStreet(Vector3 point)
        {
            // Fade in outside the authored district, so all existing paths meet the new curves.
            float dx = Mathf.Max(0f, Mathf.Max(LaneEastings[0] - point.x, point.x - LaneEastings[LaneEastings.Length - 1]));
            float dz = Mathf.Max(0f, Mathf.Max(LaneNorthings[0] - point.z, point.z - LaneNorthings[LaneNorthings.Length - 1]));
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(dx * dx + dz * dz) / 30f);
            float x = Mathf.Sin(point.z * .081f + .85f) * .77f + Mathf.Sin(point.z * .137f) * .23f;
            float z = Mathf.Sin(point.x * .079f - .9f) * .79f + Mathf.Sin(point.x * .146f) * .21f;
            return point + new Vector3(x, 0f, z) * (StreetBend * blend);
        }

        private static Vector2Int BlockAt(Vector3 position) =>
            new(FindInterval(position.x, LaneEastings, 17), FindInterval(position.z, LaneNorthings, 53));

        private static int FindInterval(float position, float[] laneEdges, int salt)
        {
            int last = laneEdges.Length - 1;
            if (position >= laneEdges[0] && position < laneEdges[last])
            {
                int inner = 0;
                while (position >= laneEdges[inner + 1])
                    inner++;
                return inner;
            }

            int edge = position < laneEdges[0] ? 0 : last;
            int index = edge + Mathf.FloorToInt((position - laneEdges[edge]) / BlockSize);
            if (position < Boundary(index, laneEdges, salt))
                return index - 1;
            return position >= Boundary(index + 1, laneEdges, salt) ? index + 1 : index;
        }

        private static float Boundary(int index, float[] laneEdges, int salt)
        {
            int edge = Mathf.Clamp(index, 0, laneEdges.Length - 1);
            if (index == edge)
                return laneEdges[edge];
            float offset = (uint)Seed(index, salt) % 91 * .1f - 4.5f;
            return laneEdges[edge] + (index - edge) * BlockSize + offset;
        }

        private static int Seed(int x, int z) =>
            unchecked(CitySeed ^ (x * 73856093) ^ (z * 19349663));

        private void BuildLaneFrontages()
        {
            var frontage = new GameObject("Medieval Lane perimeter buildings").transform;
            frontage.SetParent(transform, false);
            var random = new System.Random(CitySeed);
            // The west market frontage leaves a 2.8 m side alley and a passage alongside the minster.
            BuildRange(frontage, random, 41.9f, -9.8f, 45.4f, -2.9f, true, true);
            BuildRange(frontage, random, 48.2f, -9.8f, 62.8f, -4.3f, true, true);
            // Short rows behind the early east houses leave two cross-street openings.
            BuildRange(frontage, random, -6.8f, 10.3f, 3.8f, 15.8f, true, false);
            BuildRange(frontage, random, 6.6f, 10.8f, 14.1f, 15.8f, true, false);
            BuildRange(frontage, random, 17f, 12f, 22.9f, 15.8f, true, false);
        }

        private void EnsureBlock(Vector2Int id)
        {
            if (blocks.ContainsKey(id))
                return;

            var block = new GameObject($"City block {id.x}, {id.y}").transform;
            block.SetParent(transform, false);
            blocks.Add(id, block);
            lastVisible.Add(id, Time.unscaledTime);
            float left = Boundary(id.x, LaneEastings, 17);
            float right = Boundary(id.x + 1, LaneEastings, 17);
            float south = Boundary(id.y, LaneNorthings, 53);
            float north = Boundary(id.y + 1, LaneNorthings, 53);
            bool alongLane = id.x >= 0 && id.x < LaneEastings.Length - 1;
            bool alongsideLane = id.y >= 0 && id.y < LaneNorthings.Length - 1;
            bool oldTown = alongLane && alongsideLane;
            const float groundDepth = .25f;
            const float visualDrop = .055f;
            var area = Rect.MinMaxRect(left, south, right, north);
            bool woods = IsWoodland(area);
            if (storybook)
            {
                BuildStorybookBlock(block, area, woods, id);
                if (woods)
                    woodland.Add(id, new WoodlandBlock(block, area));
                return;
            }
            var ground = AddBox(block, woods ? "Forest floor" : "Cobblestone paving", cube, woods ? forestGround : paving,
                new Vector3((left + right) * .5f, -groundDepth * .5f - visualDrop, (south + north) * .5f),
                new Vector3(right - left, groundDepth, north - south));
            ground.GetComponent<BoxCollider>().center = Vector3.up * (visualDrop / groundDepth);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (woods)
            {
                woodland.Add(id, new WoodlandBlock(block, area));
                return;
            }
            if (oldTown)
                return;

            var random = new System.Random(Seed(id.x, id.y));
            var pavingBatch = new PavementBatch(pavementMaterials.Length);
            // Connect the original street to the next junction.
            if (id.y == -1 && (id.x == 0 || id.x == 1))
            {
                bool west = id.x == 0;
                float face = west ? -4.45f : 5.65f;
                BuildRange(block, random, south + 2.9f, west ? left + 2.3f : face, north,
                    west ? face : right - 2.9f, true, west);
                BuildSouthPavement(pavingBatch, west, face, south + StreetSetback, north);
                AddStreetCrossing(pavingBatch, id, FrontageBounds(id), Vector2Int.right);
                FinishPavement(block, pavingBatch);
                return;
            }

            var plots = FrontageBounds(id);
            BuildStreetFrontages(block, random, plots, pavingBatch);
            AddStreetCrossing(pavingBatch, id, plots, Vector2Int.right);
            AddStreetCrossing(pavingBatch, id, plots, Vector2Int.up);
            FinishPavement(block, pavingBatch);
        }

        private static Rect FrontageBounds(Vector2Int id)
        {
            if (id.y == -1 && (id.x == 0 || id.x == 1))
                return Rect.MinMaxRect(
                    id.x == 0 ? LaneEastings[0] + 2.3f : 5.65f,
                    Boundary(-1, LaneNorthings, 53) + StreetSetback,
                    id.x == 0 ? -4.45f : LaneEastings[2] - StreetSetback,
                    LaneNorthings[0]);

            bool alongLane = id.x >= 0 && id.x < LaneEastings.Length - 1;
            bool alongsideLane = id.y >= 0 && id.y < LaneNorthings.Length - 1;
            return Rect.MinMaxRect(
                Boundary(id.x, LaneEastings, 17) + (alongsideLane && id.x == LaneEastings.Length - 1 ? LaneSetback : StreetSetback),
                Boundary(id.y, LaneNorthings, 53) + (alongLane && id.y == LaneNorthings.Length - 1 ? LaneSetback : StreetSetback),
                Boundary(id.x + 1, LaneEastings, 17) - (alongsideLane && id.x == -1 ? LaneSetback : StreetSetback),
                Boundary(id.y + 1, LaneNorthings, 53) - (alongLane && id.y == -1 ? LaneSetback : StreetSetback));
        }

        private void BuildStreetFrontages(Transform block, System.Random random, Rect plots, PavementBatch pavingBatch)
        {
            BuildPavementRing(pavingBatch, plots);

            // Perimeter frontages face the streets. Staggered openings connect them through the block.
            bool rotate = random.Next(2) == 0;
            if (rotate)
                plots = Rect.MinMaxRect(plots.yMin, plots.xMin, plots.yMax, plots.xMax);

            float depth = Mathf.Clamp(plots.height * .32f, 2.8f, 5.8f);
            float innerNear = plots.yMin + depth;
            float innerFar = plots.yMax - depth;
            BuildAlleyRow(block, random, plots.xMin, plots.yMin, plots.xMax, innerNear, rotate, false, .38f);
            BuildAlleyRow(block, random, plots.xMin, innerFar, plots.xMax, plots.yMax, rotate, true, .62f);

            float sideDepth = Mathf.Clamp(plots.width * .24f, 2.8f, 5.1f);
            BuildRange(block, random, innerNear, plots.xMin, innerFar, plots.xMin + sideDepth, !rotate, false);
            if (random.Next(3) == 0)
                BuildCourt(block, rotate, plots.xMax - sideDepth, plots.xMax, innerNear, innerFar);
            else
                BuildRange(block, random, innerNear, plots.xMax - sideDepth, innerFar, plots.xMax, !rotate, true);
        }

        private void BuildAlleyRow(Transform block, System.Random random, float left, float near, float right,
            float far, bool rotate, bool faceHigh, float junction)
        {
            if (right - left < 13f)
            {
                BuildRange(block, random, left, near, right, far, rotate, faceHigh);
                return;
            }

            float alley = Mathf.Lerp(left, right, junction);
            const float halfWidth = 1.15f;
            BuildRange(block, random, left, near, alley - halfWidth, far, rotate, faceHigh);
            BuildRange(block, random, alley + halfWidth, near, right, far, rotate, faceHigh);
        }

        private void BuildPavementRing(PavementBatch pavingBatch, Rect plot)
        {
            Vector2[] inside =
            {
                new(plot.xMin, plot.yMin), new(plot.xMax, plot.yMin),
                new(plot.xMax, plot.yMax), new(plot.xMin, plot.yMax)
            };
            Vector2[] outside =
            {
                inside[0] + new Vector2(-PavementWidth, -PavementWidth),
                inside[1] + new Vector2(PavementWidth, -PavementWidth),
                inside[2] + new Vector2(PavementWidth, PavementWidth),
                inside[3] + new Vector2(-PavementWidth, PavementWidth)
            };

            for (int i = 0; i < inside.Length; i++)
            {
                int next = (i + 1) % inside.Length;
                AddPavement(pavingBatch, inside[i], outside[i], inside[next], outside[next]);
            }
        }

        private void BuildSouthPavement(PavementBatch pavingBatch, bool west, float face, float south, float north)
        {
            float roadDirection = west ? 1f : -1f;
            float curb = face + roadDirection * PavementWidth;
            var southInside = new Vector2(face, south);
            var southOutside = new Vector2(curb, south - PavementWidth);
            var northInside = new Vector2(face, north);
            var northOutside = new Vector2(curb, north);
            AddPavement(pavingBatch, southInside, southOutside, northInside, northOutside);

            // Match the first authored slab and kerb row at its south edge.
            float side = -roadDirection;
            AddPavement(pavingBatch, northInside, northOutside,
                new Vector2(side * 4.608f, -6.153f), new Vector2(side * 3.205f, -6.153f));

            float back = west ? LaneEastings[0] + 2.3f : LaneEastings[2] - StreetSetback;
            var backInside = new Vector2(back, south);
            var backOutside = new Vector2(back - roadDirection * PavementWidth, south - PavementWidth);
            AddPavement(pavingBatch, backInside, backOutside, southInside, southOutside);
            AddPavement(pavingBatch, new Vector2(back, north),
                new Vector2(backOutside.x, north), backInside, backOutside);
        }

        private void AddStreetCrossing(PavementBatch pavingBatch, Vector2Int id, Rect from, Vector2Int direction)
        {
            Vector2Int next = id + direction;
            if (IsWoodlandBlock(next))
                return;
            bool touchesAuthoredLane = next.x >= 0 && next.x < LaneEastings.Length - 1 &&
                next.y >= 0 && next.y < LaneNorthings.Length - 1;
            if (touchesAuthoredLane)
                return;

            Rect to = FrontageBounds(next);
            const float halfWidth = .62f;
            if (direction.x != 0)
            {
                float z = (Mathf.Max(from.yMin, to.yMin) + Mathf.Min(from.yMax, to.yMax)) * .5f;
                float left = from.xMax + PavementWidth;
                float right = to.xMin - PavementWidth;
                if (right > left)
                    AddPavement(pavingBatch, new Vector2(left, z - halfWidth), new Vector2(left, z + halfWidth),
                        new Vector2(right, z - halfWidth), new Vector2(right, z + halfWidth), true);
            }
            else
            {
                float x = (Mathf.Max(from.xMin, to.xMin) + Mathf.Min(from.xMax, to.xMax)) * .5f;
                float south = from.yMax + PavementWidth;
                float north = to.yMin - PavementWidth;
                if (north > south)
                    AddPavement(pavingBatch, new Vector2(x - halfWidth, south), new Vector2(x + halfWidth, south),
                        new Vector2(x - halfWidth, north), new Vector2(x + halfWidth, north), true);
            }
        }

        private void AddPavement(PavementBatch pavingBatch, Vector2 insideStart, Vector2 outsideStart,
            Vector2 insideEnd, Vector2 outsideEnd, bool crossing = false)
        {
            var vertices = pavingBatch.Vertices;
            var faces = pavingBatch.Faces;
            Vector3 Point(Vector2 point, float height) => BendStreet(new Vector3(point.x, height, point.y));
            void Quad(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool reverse)
            {
                int start = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                var indices = faces[material];
                indices.Add(start);
                indices.Add(start + (reverse ? 2 : 1));
                indices.Add(start + (reverse ? 1 : 2));
                indices.Add(start);
                indices.Add(start + (reverse ? 3 : 2));
                indices.Add(start + (reverse ? 2 : 3));
            }

            float length = (Vector2.Distance(insideStart, insideEnd) + Vector2.Distance(outsideStart, outsideEnd)) * .5f;
            int rows = Mathf.Max(1, Mathf.RoundToInt(length / .32f));
            const float kerbFraction = .19f / PavementWidth;
            for (int row = 0; row < rows; row++)
            {
                float from = (float)row / rows;
                float to = (float)(row + 1) / rows;
                Vector2 innerFrom = Vector2.Lerp(insideStart, insideEnd, from);
                Vector2 innerTo = Vector2.Lerp(insideStart, insideEnd, to);
                Vector2 outerFrom = Vector2.Lerp(outsideStart, outsideEnd, from);
                Vector2 outerTo = Vector2.Lerp(outsideStart, outsideEnd, to);
                int colour = (int)((uint)Seed(Mathf.RoundToInt(innerFrom.x * 10), Mathf.RoundToInt(innerFrom.y * 10)) % 12);
                for (int column = 0; column < 4; column++)
                {
                    float f0 = column == 0 ? 0 : Mathf.Lerp(kerbFraction, 1f, (column - 1) / 3f);
                    float f1 = Mathf.Lerp(kerbFraction, 1f, column / 3f);
                    float height = crossing ? .024f : column == 0 ? .115f : .1095f;
                    int material = !crossing && column == 0 ? colour % 3 : 3 + (colour + column * 7) % 4;
                    Vector3 a = Point(Vector2.Lerp(outerFrom, innerFrom, f0), height);
                    Vector3 b = Point(Vector2.Lerp(outerTo, innerTo, f0), height);
                    Vector3 c = Point(Vector2.Lerp(outerTo, innerTo, f1), height);
                    Vector3 d = Point(Vector2.Lerp(outerFrom, innerFrom, f1), height);
                    bool reverse = Vector3.Cross(b - a, d - a).y < 0;
                    Quad(material, a, b, c, d, reverse);
                    if (column == 0 || column == 3)
                    {
                        var down = Vector3.up * (height + .06f);
                        if (column == 0)
                            Quad(material, b, a, a - down, b - down, reverse);
                        else
                            Quad(material, d, c, c - down, d - down, reverse);
                    }
                }
            }
        }

        private sealed class PavementBatch
        {
            public readonly List<Vector3> Vertices = new();
            public readonly List<int>[] Faces;

            public PavementBatch(int materialCount)
            {
                Faces = new List<int>[materialCount];
                for (int i = 0; i < Faces.Length; i++)
                    Faces[i] = new List<int>();
            }
        }

        private void FinishPavement(Transform block, PavementBatch pavingBatch)
        {
            var strip = new GameObject("Connected slab pavement");
            strip.transform.SetParent(block, false);
            var mesh = new Mesh { name = "Slab and limestone kerb geometry", subMeshCount = pavingBatch.Faces.Length };
            mesh.SetVertices(pavingBatch.Vertices);
            for (int i = 0; i < pavingBatch.Faces.Length; i++)
                mesh.SetTriangles(pavingBatch.Faces[i], i, false);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            strip.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = strip.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = pavementMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            pavementMeshes.Add(block, mesh);
        }

        private void BuildRange(Transform block, System.Random random, float left, float near, float right,
            float far, bool rotate, bool faceHigh)
        {
            float width = right - left;
            float depth = far - near;
            if (width < 2.8f || depth < 2.8f)
                return;

            int count = Mathf.Max(1, Mathf.RoundToInt(width / 6.5f));
            for (int i = 0; i < count; i++)
            {
                float lotWidth = width / count;
                float buildingWidth = lotWidth - Range(random, .28f, .52f);
                float buildingDepth = Mathf.Min(depth, Range(random, 6.2f, 9.2f));
                float height = Range(random, 4.5f, 8f);
                float frontage = left + (i + .5f) * lotWidth;
                float face = faceHigh ? far : near;
                var front = new Vector3(rotate ? face : frontage, 0, rotate ? frontage : face);
                float yaw = rotate ? (faceHigh ? -90f : 90f) : (faceHigh ? 180f : 0f);
                var along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                Vector3 tangent = BendStreet(front + along) - BendStreet(front - along);
                Vector3 inward = Vector3.Cross(tangent, Vector3.up).normalized;
                var origin = BendStreet(front) + inward * (buildingDepth * .5f);
                yaw = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;

                if (buildings.Count > 0)
                {
                    var model = buildings[random.Next(buildings.Count)];
                    var size = new Vector3(buildingWidth, height, buildingDepth);
                    var detail = PlaceModel(block, model, origin, yaw, size);
                    AddBuildingLod(detail);
                }
                else
                {
                    var orientation = Quaternion.Euler(0, yaw, 0);
                    var size = new Vector3(buildingWidth, height, buildingDepth);
                    AddBox(block, "Townhouse", cube, walls, origin + Vector3.up * (height * .5f), size)
                        .transform.rotation = orientation;
                    AddBox(block, "Roof", cube, roofs, origin + Vector3.up * height,
                        new Vector3(size.x + .2f, .3f, size.z + .2f)).transform.rotation = orientation;
                }
            }
        }

        private void BuildCourt(Transform block, bool rotate, float left, float right, float near, float far)
        {
            if (planter == null || right - left < 2.8f || far - near < 2.8f)
                return;
            float u = (left + right) * .5f;
            float v = (near + far) * .5f;
            var centre = new Vector3(rotate ? v : u, 0, rotate ? u : v);
            PlaceModel(block, planter, BendStreet(centre), 0, new Vector3(1.4f, .8f, 1.2f));
        }

        private static MeshRenderer PlaceModel(Transform block, MeshFilter source, Vector3 position, float yaw,
            Vector3 size)
        {
            var model = new GameObject(source.name);
            model.transform.SetParent(block, false);
            model.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var mesh = source.sharedMesh;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            Bounds bounds = mesh.bounds;
            Vector3 scale = new(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            model.transform.localScale = scale;
            var baseCentre = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.position -= model.transform.rotation * Vector3.Scale(baseCentre, scale);
            var collider = model.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
            return renderer;
        }

        private void AddBuildingLod(MeshRenderer detail)
        {
            var parent = detail.transform;
            Bounds bounds = detail.GetComponent<MeshFilter>().sharedMesh.bounds;
            // The proxy uses the imported model's local coordinates, including its original pivot.
            var proxy = new GameObject("Distant townhouse silhouette");
            proxy.transform.SetParent(parent, false);
            const float wallFraction = .70f;
            proxy.transform.localPosition = new Vector3(bounds.center.x,
                bounds.min.y + bounds.size.y * wallFraction * .5f, bounds.center.z);
            proxy.transform.localScale = new Vector3(bounds.size.x, bounds.size.y * wallFraction, bounds.size.z);
            proxy.AddComponent<MeshFilter>().sharedMesh = cube;
            var proxyRenderer = proxy.AddComponent<MeshRenderer>();
            proxyRenderer.sharedMaterial = walls;
            proxyRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var roof = new GameObject("Distant gabled roof").transform;
            roof.SetParent(parent, false);
            roof.localPosition = new Vector3(bounds.center.x,
                bounds.min.y + bounds.size.y * wallFraction, bounds.center.z);
            roof.localScale = new Vector3(bounds.size.x, bounds.size.y * (1f - wallFraction), bounds.size.z);
            roof.gameObject.AddComponent<MeshFilter>().sharedMesh = gable;
            var roofRenderer = roof.gameObject.AddComponent<MeshRenderer>();
            roofRenderer.sharedMaterial = roofs;
            roofRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var group = detail.gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[]
            {
                new LOD(.17f, new Renderer[] { detail }),
                new LOD(.001f, new Renderer[] { proxyRenderer, roofRenderer })
            });
            group.RecalculateBounds();
        }

        private static Mesh CreateGable()
        {
            Vector3[] corners =
            {
                new(-.5f, 0, -.5f), new(.5f, 0, -.5f), new(0, 1, -.5f),
                new(-.5f, 0, .5f), new(.5f, 0, .5f), new(0, 1, .5f)
            };
            int[] faces = { 0, 2, 1, 3, 4, 5, 0, 3, 5, 0, 5, 2, 2, 5, 4, 2, 4, 1 };
            var vertices = new Vector3[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = corners[faces[i]];
                triangles[i] = i;
            }
            var mesh = new Mesh { name = "City distant roof", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static GameObject AddBox(Transform block, string label, Mesh mesh, Material material,
            Vector3 centre, Vector3 size)
        {
            var body = new GameObject(label);
            body.transform.SetParent(block, false);
            body.transform.position = centre;
            body.transform.localScale = size;
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            body.AddComponent<MeshRenderer>().sharedMaterial = material;
            body.AddComponent<BoxCollider>();
            return body;
        }

        private static Material MakeMaterial(Shader shader, Material fallback, string label, Color colour, float pattern)
        {
            var material = shader == null ? new Material(fallback) : new Material(shader);
            material.name = label;
            material.SetColor("_BaseColor", colour);
            if (material.HasProperty("_SurfacePattern"))
                material.SetFloat("_SurfacePattern", pattern);
            return material;
        }

        private static float Range(System.Random random, float low, float high) =>
            Mathf.Lerp(low, high, (float)random.NextDouble());

        private void OnDestroy()
        {
            Destroy(paving);
            Destroy(forestGround);
            Destroy(fallbackPavement);
            Destroy(walls);
            Destroy(roofs);
            Destroy(gable);
            foreach (var mesh in cityPlanSurfaces)
                Destroy(mesh);
            foreach (var mesh in terrainMeshes.Values)
                Destroy(mesh);
            foreach (var material in storybookMaterials.Values)
                Destroy(material);
            foreach (var mesh in pavementMeshes.Values)
                Destroy(mesh);
        }
    }
}
