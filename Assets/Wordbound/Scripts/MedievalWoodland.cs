using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wordbound
{
    internal sealed partial class MedievalCity
    {
        private const float CityExtent = 100f;
        private const float GroveSpacing = 52f;
        private const float WildlifeAlertDistance = 12f;
        private static readonly string[] ForestTrees = { "oak", "birch", "pine", "willow" };
        internal static bool IsWoodlandTree(string word) => Array.IndexOf(ForestTrees, word) >= 0;
        private static readonly string[] ForestAnimals = { "rabbit", "horse", "boar", "fox", "wolf" };
        private readonly Dictionary<Vector2Int, WoodlandBlock> woodland = new();
        private readonly Dictionary<Transform, WildAnimal> liveWildlife = new();
        internal IEnumerable<Transform> WildTargets => liveWildlife.Keys;

        internal WildAnimal FindWildAnimal(Transform body) =>
            body != null && liveWildlife.TryGetValue(body, out var animal) ? animal : null;
        private readonly Dictionary<string, (GameObject Prefab, Material Material)> forestPlants = new();
        private Vector3 laneOrigin;
        private Material forestGround;
        private Action<string, int> wildlifeAttack;

        private sealed class WoodlandBlock
        {
            public readonly Transform Root;
            public readonly Rect Area;
            public readonly List<WildAnimal> Animals = new();
            public bool Planted;
            public bool HasWildlife;
            public bool AnimalKilled;

            public WoodlandBlock(Transform root, Rect area)
            {
                Root = root;
                Area = area;
            }
        }

        internal sealed class WildAnimal
        {
            public string Species;
            public Transform Body;
            public WordboundAnimalSketch Model;
            public Vector3 Home, Destination, Heading;
            public bool Predator, Alert;
            public bool Roaming;
            public float NextRoam, NextAttack;
            public int Health, MaxHealth;
            public double RestrainedUntil, MarkedUntil, BurnUntil, NextBurnTick;
            public float BurnDamage;
        }

        private void ClearWildlife(WoodlandBlock chunk)
        {
            foreach (var animal in chunk.Animals)
            {
                liveWildlife.Remove(animal.Body);
                Destroy(animal.Body.gameObject);
            }
            chunk.Animals.Clear();
            chunk.HasWildlife = false;
        }

        private bool IsWoodland(Rect area)
        {
            if (storybook)
                return IsPlannedWoodland(area);
            Vector2 centre = area.center;
            float laneZ = Mathf.Clamp(centre.y, laneOrigin.z, 53f);
            float dx = centre.x - WordboundPrototype.StreetCentre(laneZ);
            float dz = centre.y - laneZ;
            return dx * dx + dz * dz >= CityExtent * CityExtent;
        }

        private bool IsWoodlandBlock(Vector2Int id) =>
            IsWoodland(Rect.MinMaxRect(Boundary(id.x, LaneEastings, 17), Boundary(id.y, LaneNorthings, 53),
                Boundary(id.x + 1, LaneEastings, 17), Boundary(id.y + 1, LaneNorthings, 53)));

        private bool HasNearbyHorse(Vector2Int id, Vector3 playerPosition) =>
            woodland.TryGetValue(id, out var chunk) && HasNearbyHorse(chunk, playerPosition);

        private static bool HasNearbyHorse(WoodlandBlock chunk, Vector3 playerPosition)
        {
            foreach (var animal in chunk.Animals)
                if (animal.Species == "horse" && (animal.Body.position - playerPosition).sqrMagnitude < 65f * 65f)
                    return true;
            return false;
        }

        private void UpdateWoodland(Vector3 playerPosition, Vector3 eye)
        {
            KeyValuePair<Vector2Int, WoodlandBlock> nearest = default;
            float closest = float.PositiveInfinity;
            foreach (var entry in woodland)
            {
                var chunk = entry.Value;
                float distance = DistanceToArea(chunk.Area, playerPosition);
                if (!chunk.Planted && distance < closest)
                {
                    nearest = entry;
                    closest = distance;
                }
                if (!chunk.Planted)
                    continue;
                if (!chunk.HasWildlife && !chunk.AnimalKilled && distance < 34f)
                    SpawnWildlife(chunk, new System.Random(Seed(entry.Key.x + 193, entry.Key.y)));
                else if (chunk.HasWildlife && distance > 50f && !HasNearbyHorse(chunk, playerPosition))
                {
                    ClearWildlife(chunk);
                }
                for (int i = chunk.Animals.Count - 1; i >= 0; i--)
                {
                    var animal = chunk.Animals[i];
                    if (Time.unscaledTimeAsDouble < animal.BurnUntil && Time.unscaledTimeAsDouble >= animal.NextBurnTick)
                    {
                        animal.NextBurnTick = Time.unscaledTimeAsDouble + .55;
                        animal.Health -= Mathf.RoundToInt(animal.BurnDamage);
                    }
                    if (animal.Health <= 0)
                    {
                        liveWildlife.Remove(animal.Body);
                        Destroy(animal.Body.gameObject);
                        chunk.Animals.RemoveAt(i);
                        chunk.AnimalKilled = true;
                        continue;
                    }
                    TickWildAnimal(animal, playerPosition, eye);
                }
            }
            if (nearest.Value != null)
                PlantWoodland(nearest.Value, new System.Random(Seed(nearest.Key.x, nearest.Key.y)));
        }

        private static float DistanceToArea(Rect rect, Vector3 point)
        {
            float x = point.x - Mathf.Clamp(point.x, rect.xMin, rect.xMax);
            float z = point.z - Mathf.Clamp(point.z, rect.yMin, rect.yMax);
            return Mathf.Sqrt(x * x + z * z);
        }

        private static Vector3 ForestPoint(Rect area, System.Random random, float margin) =>
            new(Range(random, area.xMin + margin, area.xMax - margin), 0,
                Range(random, area.yMin + margin, area.yMax - margin));

        private static string GroveSpecies(Vector3 position)
        {
            int column = Mathf.FloorToInt(position.x / GroveSpacing);
            int row = Mathf.FloorToInt(position.z / GroveSpacing);
            float closest = float.PositiveInfinity;
            int species = 0;
            // Sample shared grove centres in world space, including across streaming block edges.
            for (int z = row - 1; z <= row + 1; z++)
            {
                for (int x = column - 1; x <= column + 1; x++)
                {
                    uint seed = (uint)Seed(x + 419, z - 257);
                    float centreX = (x + .25f + (seed & 255) / 510f) * GroveSpacing;
                    float centreZ = (z + .25f + ((seed >> 8) & 255) / 510f) * GroveSpacing;
                    float dx = position.x - centreX;
                    float dz = position.z - centreZ;
                    float distance = dx * dx + dz * dz;
                    if (distance >= closest)
                        continue;
                    closest = distance;
                    species = (int)((seed >> 16) % (uint)ForestTrees.Length);
                }
            }
            return ForestTrees[species];
        }

        private void PlantWoodland(WoodlandBlock chunk, System.Random random)
        {
            chunk.Planted = true;
            var area = chunk.Area;
            float density = Mathf.PerlinNoise(area.center.x * .022f + 74f, area.center.y * .022f + 74f);
            int trees = Mathf.RoundToInt(area.width * area.height * Mathf.Lerp(.009f, .032f, density));
            var trunks = new List<Vector3>();
            for (int i = 0; i < trees * 3 && trunks.Count < trees; i++)
            {
                Vector3 position = ForestPoint(area, random, 2.3f);
                if (storybook && cityPlan.NearRoad(StorybookCityPlan.Flat(position), 1.65f))
                    continue;
                if (trunks.Exists(trunk => (trunk - position).sqrMagnitude < 20f))
                    continue;
                string species = GroveSpecies(position);
                float height = Range(random, 5.6f, species == "pine" ? 12.5f : 9.5f);
                PlaceForestPlant(chunk, species, position, height, 1f, random, true);
                trunks.Add(position);
            }

            for (int i = 0; i < Mathf.Max(4, trees / 2); i++)
            {
                Vector3 centre = ForestPoint(area, random, 1.3f);
                if (storybook && cityPlan.NearRoad(StorybookCityPlan.Flat(centre), 1.1f))
                    continue;
                // Layer the existing foliage meshes to make low bushes.
                PlaceForestPlant(chunk, "grass", centre, Range(random, .65f, 1.05f), 1.5f, random);
                PlaceForestPlant(chunk, "moss", centre + new Vector3(.45f, 0, .32f),
                    Range(random, .32f, .63f), 1.5f, random);
                if (random.Next(3) == 0)
                {
                    for (int mushroom = 0; mushroom < 3; mushroom++)
                    {
                        var offset = new Vector3(Range(random, -.65f, .65f), 0, Range(random, -.65f, .65f));
                        PlaceForestPlant(chunk, "mushroom", centre + offset, Range(random, .12f, .27f), 1f, random);
                    }
                }
            }
        }

        private void PlaceForestPlant(WoodlandBlock chunk, string species, Vector3 position,
            float height, float spread, System.Random random, bool tree = false)
        {
            if (!forestPlants.TryGetValue(species, out var asset))
            {
                string model = storybook ? StorybookPlantModel(species) : null;
                asset = model == null ? default : (StorybookModel("Nature/" + model), null);
                if (asset.Prefab == null)
                    asset = (Resources.Load<GameObject>("Plants3D/" + species),
                        Resources.Load<Material>("Plants3D/Materials/" + species));
                forestPlants.Add(species, asset);
            }
            if (asset.Prefab == null)
                return;

            var root = CreateForestPlantVisual(chunk.Root, species, OnGround(position), height, spread,
                asset.Prefab, asset.Material, tree, storybook, out var renderers);
            if (root == null)
                return;

            root.rotation = Quaternion.Euler(0f, Range(random, 0, 360), 0f);
            var lod = root.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(tree ? .018f : .026f, renderers) });
            lod.RecalculateBounds();

            if (tree)
            {
                var trunk = root.gameObject.AddComponent<CapsuleCollider>();
                trunk.height = Mathf.Min(height, 4.5f);
                trunk.radius = Mathf.Clamp(height * .049f, .25f, .55f);
                trunk.center = Vector3.up * (trunk.height * .5f);
            }
        }

        internal Transform CreateSummonedTree(Transform parent, string species, Vector3 position, float height)
        {
            var prefab = StorybookModel("Nature/" + StorybookPlantModel(species));
            return prefab == null ? null :
                CreateForestPlantVisual(parent, species, position, height, 1f, prefab, null, true, true, out _);
        }

        private Transform CreateForestPlantVisual(Transform parent, string species, Vector3 position,
            float height, float spread, GameObject prefab, Material material, bool tree,
            bool useStorybookMaterials, out MeshRenderer[] renderers)
        {
            var root = new GameObject(species).transform;
            root.SetParent(parent, false);
            root.position = position;
            var plant = Instantiate(prefab, root, false).transform;
            renderers = plant.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
            {
                Destroy(root.gameObject);
                return null;
            }
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                if (material != null)
                    renderer.sharedMaterial = material;
                else if (useStorybookMaterials)
                    ApplyQuaterniusMaterials(renderer);
                if (!tree)
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Vector3 foot = new(bounds.center.x, bounds.min.y, bounds.center.z);
            float scale = height / Mathf.Max(.01f, bounds.size.y);
            var stretch = new Vector3(spread * scale, scale, spread * scale);
            plant.localScale = Vector3.Scale(plant.localScale, stretch);
            plant.position = position + Vector3.Scale(plant.position - foot, stretch);
            return root;
        }

        private void SpawnWildlife(WoodlandBlock chunk, System.Random random)
        {
            chunk.HasWildlife = true;
            int count = random.Next(5) < 2 ? 0 : 1;
            for (int i = 0; i < count; i++)
            {
                string species = ForestAnimals[random.Next(ForestAnimals.Length)];
                Vector3 home = OnGround(ForestPoint(chunk.Area, random, 3f));
                if (Physics.CheckSphere(home + Vector3.up, .7f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    continue;
                var body = new GameObject("Wild " + species).transform;
                body.SetParent(chunk.Root, false);
                body.position = home;
                body.localScale *= species == "rabbit" ? .28f : species == "fox" ? .6f : 1f;
                var model = body.gameObject.AddComponent<WordboundAnimalSketch>();
                if (!model.Initialise(species, Color.white))
                {
                    Destroy(body.gameObject);
                    continue;
                }
                int health = species switch { "rabbit" => 25, "fox" => 45, "wolf" => 70, _ => 85 };
                var animal = new WildAnimal
                {
                    Body = body, Model = model, Species = species, Home = home, Destination = home,
                    Predator = species == "fox" || species == "wolf", Heading = Vector3.forward,
                    Health = health, MaxHealth = health
                };
                chunk.Animals.Add(animal);
                liveWildlife.Add(body, animal);
            }
        }

        private void TickWildAnimal(WildAnimal animal, Vector3 playerPosition, Vector3 eye)
        {
            Vector3 position = animal.Body.position;
            Vector3 ground = OnGround(position);
            if (position.y > ground.y + .02f)
            {
                animal.Body.position = Vector3.MoveTowards(position, ground,
                    Time.deltaTime * 6f);
                return;
            }
            if (Time.unscaledTimeAsDouble < animal.RestrainedUntil)
            {
                animal.Model.Animate(eye, animal.Heading, false, moving: false);
                return;
            }
            Vector3 towardPlayer = playerPosition - position;
            towardPlayer.y = 0f;
            float distance = towardPlayer.magnitude;
            animal.Alert = distance <= (animal.Alert ? 18f : WildlifeAlertDistance) &&
                (position - animal.Home).sqrMagnitude < 32f * 32f;
            Vector3 biteOrigin = position + Vector3.up * .65f;
            if (animal.Alert && animal.Predator && (playerPosition - biteOrigin).sqrMagnitude < 1.8f * 1.8f &&
                (!Physics.Linecast(biteOrigin, playerPosition, out var hit,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider is CharacterController))
            {
                Bite(animal);
            }

            bool horse = animal.Species == "horse";
            if (horse)
                ChooseHorseDestination(animal, position);
            else if (Time.time >= animal.NextRoam)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * 9f;
                animal.Destination = animal.Home + new Vector3(offset.x, 0, offset.y);
                animal.NextRoam = Time.time + UnityEngine.Random.Range(3f, 7f);
            }
            Vector3 move = animal.Alert
                ? (animal.Predator ? towardPlayer : -towardPlayer)
                : animal.Destination - position;
            move.y = 0;
            Vector3 heading = move.normalized;
            bool bitingRange = animal.Alert && animal.Predator && distance < 1.45f;
            float speed = horse ? (animal.Alert ? 3.8f : 1.05f) :
                animal.Alert ? (animal.Predator ? 4.7f : 5.7f) : 1.15f;
            float step = Mathf.Min(move.magnitude, speed * Time.deltaTime);
            bool moved = false;
            if (!bitingRange && move.sqrMagnitude > .14f)
            {
                if (horse)
                    heading = Vector3.RotateTowards(animal.Heading, heading, Time.deltaTime * 2.1f, 0f);
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    Vector3 next = position + heading * step;
                    if (IsWoodlandBlock(BlockAt(next)) &&
                        !Physics.SphereCast(position + Vector3.up * .55f, .25f, heading, out _,
                            step + .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        animal.Body.position = OnGround(next);
                        moved = step > 0f;
                        break;
                    }
                    heading = Quaternion.Euler(0, attempt == 0 ? 65 : -130, 0) * heading;
                }
            }
            if (horse ? moved : move.sqrMagnitude > .14f)
                animal.Heading = bitingRange ? towardPlayer.normalized : heading;
            animal.Model.Animate(eye, animal.Heading, animal.Alert && !bitingRange,
                moving: !horse || moved, fleeing: horse && animal.Alert);
        }

        private void ChooseHorseDestination(WildAnimal animal, Vector3 position)
        {
            float now = Time.time;
            if (animal.Alert)
            {
                animal.Roaming = false;
                animal.Destination = position;
                animal.NextRoam = now + 2f;
                return;
            }

            if (animal.Roaming && (now >= animal.NextRoam || (animal.Destination - position).sqrMagnitude < .25f))
            {
                animal.Roaming = false;
                animal.Destination = position;
                animal.NextRoam = now + UnityEngine.Random.Range(2f, 5f);
            }
            if (animal.Roaming || now < animal.NextRoam)
                return;

            animal.NextRoam = now + 2f;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * 9f;
                var destination = OnGround(animal.Home + new Vector3(offset.x, 0, offset.y));
                if ((destination - position).sqrMagnitude < 4f || !IsWoodlandBlock(BlockAt(destination)) ||
                    Physics.Linecast(position + Vector3.up * .6f, destination + Vector3.up * .6f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                animal.Destination = destination;
                animal.Roaming = true;
                animal.NextRoam = now + 20f;
                break;
            }
        }

        private void Bite(WildAnimal animal)
        {
            if (Time.time < animal.NextAttack)
                return;
            animal.NextAttack = Time.time + 1.4f;
            if (animal.Model.PlayImpactAttack(animal.Heading) <= 0f)
                animal.Model.Attack();
            wildlifeAttack?.Invoke(animal.Species, animal.Species == "wolf" ? 15 : 8);
        }
    }
}
