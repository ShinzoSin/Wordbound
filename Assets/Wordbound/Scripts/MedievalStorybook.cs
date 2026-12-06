using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wordbound
{
    internal sealed partial class MedievalCity
    {
        private const string StorybookAssets = "Storybook/";
        private bool storybook;
        private Material path;
        private readonly Dictionary<string, Material> storybookMaterials = new();
        private readonly Dictionary<string, GameObject> storybookModels = new();
        private readonly Dictionary<GameObject, Bounds> sourceHouseBounds = new();

        private void SetStorybookLighting(Camera camera)
        {
            var sun = new GameObject("Late afternoon sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.transform.rotation = Quaternion.Euler(34f, -52f, 0f);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .91f, .77f);
            sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .73f, .84f);
            RenderSettings.ambientEquatorColor = new Color(.46f, .54f, .53f);
            RenderSettings.ambientGroundColor = new Color(.32f, .33f, .25f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 58f;
            RenderSettings.fogEndDistance = 150f;
            camera.backgroundColor = RenderSettings.fogColor = new Color(.75f, .84f, .87f);
            if (!camera.TryGetComponent<AudioListener>(out _))
                camera.gameObject.AddComponent<AudioListener>();
            path = QuaterniusMaterial("Earth");
        }

        private static string StorybookPlantModel(string species) => species switch
        {
            "oak" => "CommonTree_1",
            "birch" => "CommonTree_4",
            "pine" => "Pine_1",
            "willow" => "TwistedTree_1",
            "grass" => "Grass_Common_Tall",
            "moss" => "Fern_1",
            "mushroom" => "Mushroom_Common",
            _ => null
        };

        private GameObject StorybookModel(string path)
        {
            if (!storybookModels.TryGetValue(path, out var model))
            {
                model = Resources.Load<GameObject>(StorybookAssets + path);
                storybookModels.Add(path, model);
            }
            return model;
        }

        private void ApplyQuaterniusMaterials(Renderer renderer)
        {
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                var material = slots[i];
                if (material != null)
                    slots[i] = QuaterniusMaterial(material.name) ?? material;
            }
            renderer.sharedMaterials = slots;
        }

        private Material QuaterniusMaterial(string name)
        {
            if (storybookMaterials.TryGetValue(name, out var cached))
                return cached;

            string texture = name switch
            {
                "MI_UnevenBrick" => "Village/T_UnevenBrick_BaseColor",
                "MI_Trim_Furniture" => "Props/T_Trim_Furniture_BaseColor",
                "MI_Trim_Metal" => "Props/T_Trim_Metal_BaseColor",
                "MI_Trim_Cloth" or "MI_Banner" => "Props/T_Trim_Cloth_BaseColor",
                "MI_Trim_Props_Vertex" => "Props/T_Trim_Props_BaseColor",
                "Bark_NormalTree" or "Bark_TwistedTree" or "Grass" or "Flowers" or "Leaves" or "Mushrooms" => "Nature/" + name,
                "Leaves_NormalTree" or "Leaves_TwistedTree" => "Nature/" + name + "_C",
                "Leaves_Pine" => "Nature/Leaf_Pine_C",
                "Rocks" => "Nature/Rocks_Diffuse",
                "PathRocks" => "Nature/PathRocks_Diffuse",
                _ => null
            };
            if (texture == null && name != "Earth")
            {
                storybookMaterials.Add(name, null);
                return null;
            }

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.color = name == "Earth" ? new Color(.44f, .36f, .27f) : Color.white;
            material.SetFloat("_Smoothness", .09f);
            if (texture != null)
                material.mainTexture = Resources.Load<Texture2D>(StorybookAssets + texture);
            if (name.StartsWith("Leaves", StringComparison.Ordinal) || name is "Flowers" or "Grass")
            {
                material.SetFloat("_AlphaClip", 1);
                material.SetFloat("_Cutoff", .42f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            storybookMaterials.Add(name, material);
            return material;
        }

        private Transform StorybookPiece(Transform parent, string asset, Vector3 foot, Vector3 size,
            float yaw = 0f)
        {
            var source = StorybookModel(asset);
            if (source == null)
                return null;

            // Measure and fit in world axes before rotating or attaching to the final parent.
            var root = new GameObject(source.name).transform;
            var instance = Instantiate(source, root, false).transform;
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(root.gameObject);
                return null;
            }
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                ApplyQuaterniusMaterials(renderer);
            }

            Vector3 scale = new(size.x / Mathf.Max(.001f, bounds.size.x),
                size.y / Mathf.Max(.001f, bounds.size.y), size.z / Mathf.Max(.001f, bounds.size.z));
            var baseCentre = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var fitted = new GameObject("Fitted model").transform;
            fitted.SetParent(root, false);
            instance.SetParent(fitted, true);
            fitted.localScale = scale;
            fitted.localPosition = -Vector3.Scale(baseCentre, scale);
            root.SetParent(parent, false);
            root.SetPositionAndRotation(foot, Quaternion.Euler(0, yaw, 0));
            return root;
        }

        private void BuildStorybookCottage(Transform parent, Vector3 centre, float yaw, Vector3 size,
            int variant)
        {
            string name = variant switch
            {
                0 => "Plaster House",
                1 => "Timber House",
                _ => "Village Row"
            };
            var prefab = StorybookModel("Houses/" + name);
            if (prefab == null)
            {
                Debug.LogError($"Wordbound is missing the Quaternius {name} prefab.");
                return;
            }

            var lot = new GameObject(name).transform;
            var model = Instantiate(prefab, lot, false);
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
            {
                Debug.LogError($"Quaternius {name} imported without renderers.", prefab);
                Destroy(lot.gameObject);
                return;
            }

            if (!sourceHouseBounds.TryGetValue(prefab, out var bounds))
            {
                bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                sourceHouseBounds.Add(prefab, bounds);
            }
            // Keep human-sized headroom and door width while fitting the house depth to the graded plot.
            var scale = new Vector3(Mathf.Max(.66f, size.x / bounds.size.x), 1.06f,
                Mathf.Max(.48f, size.z / bounds.size.z));
            var baseCentre = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.localScale = scale;
            model.transform.localPosition = -Vector3.Scale(baseCentre, scale);

            // The authored fronts face source +Z. Wordbound lots face out along local -Z.
            lot.SetParent(parent, false);
            lot.SetPositionAndRotation(centre, Quaternion.Euler(0, yaw + 180f, 0));

            if (variant == 0)
            {
                // The source stair ramp starts one unit above the cellar base. Seat that ramp at the
                // height of the ground at its low end, where the player actually approaches it.
                var stairFoot = model.transform.TransformPoint(new Vector3(7f, 1f, 5f));
                lot.position += Vector3.up * (GroundHeight(stairFoot) - stairFoot.y - .015f);
            }

            var lod = lot.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.024f, renderers) });
            lod.RecalculateBounds();
        }

        private void BuildStorybookStreet()
        {
            var street = new GameObject("Quaternius village and market").transform;
            street.SetParent(transform, false);
            BuildPlannedRoads(street);
            var random = new System.Random(cityPlan.seed);
            var local = new WoodlandBlock(street, default);
            Vector3 clearing = Landmark("Spellbook clearing");
            Vector3 market = Landmark("Market square");
            Vector3 apiary = Landmark("Beekeeper yard");
            PlaceForestPlant(local, "oak", clearing + new Vector3(-5, 0, -2.7f), 6.9f, 1f, random, true);
            PlaceForestPlant(local, "willow", clearing + new Vector3(.5f, 0, 6.3f), 6.3f, 1f, random, true);
            PlaceForestPlant(local, "oak", apiary + new Vector3(-4, 0, -5.5f), 5.3f, 1f, random, true);
            for (int i = 0; i < 45; i++)
            {
                Vector3 point = clearing + new Vector3(Range(random, -8, 6), 0, Range(random, -8, 8));
                if (cityPlan.NearRoad(StorybookCityPlan.Flat(point), .4f) || (point - clearing).sqrMagnitude < 4)
                    continue;
                PlaceForestPlant(local, i % 3 == 0 ? "moss" : "grass", point, Range(random, .25f, .58f), 1.2f, random);
                if (i % 4 == 0)
                    StorybookPiece(street, "Nature/Flower_3_Group", OnGround(point + Vector3.right * .5f),
                        new Vector3(.64f, .25f, .45f), Range(random, 0, 360));
            }

            Vector3 terrace = Landmark("West upper terrace");
            var stone = QuaterniusMaterial("MI_UnevenBrick");
            var wood = QuaterniusMaterial("MI_Trim_Furniture");
            for (int i = -4; i <= 4; i++)
            {
                if (Mathf.Abs(i) <= 1)
                    continue;
                Vector3 ledge = OnGround(terrace + new Vector3(i * .77f, 0, -3.13f));
                AddBox(street, "Stone terrace retaining wall", cube, stone, ledge - Vector3.up * .32f,
                    new Vector3(.79f, .78f, .44f));
            }
            Vector3 stairBottom = OnGround(terrace + Vector3.back * 6.2f);
            Vector3 stairTop = OnGround(terrace + Vector3.back * 2.85f);
            int steps = Mathf.Max(1, Mathf.CeilToInt((stairTop.y - stairBottom.y) / .135f));
            for (int i = 1; i <= steps; i++)
            {
                Vector3 step = Vector3.Lerp(stairBottom, stairTop, i / (float)steps);
                AddBox(street, "Terrace shortcut step", cube, stone, step - Vector3.up * .095f,
                    new Vector3(1.42f, .25f, (stairTop.z - stairBottom.z) / steps + .08f));
            }

            for (int side = -1; side <= 1; side += 2)
                for (int post = 0; post < 5; post++)
                {
                    Vector3 fence = OnGround(apiary + new Vector3(side * 4.55f, 0, (post - 2) * 1.85f));
                    AddBox(street, "Apiary fence post", cube, wood, fence + Vector3.up * .38f, new Vector3(.12f, .88f, .12f));
                    if (post < 4)
                        AddBox(street, "Apiary fence rail", cube, wood, fence + new Vector3(0, .48f, .925f),
                            new Vector3(.09f, .13f, 1.85f));
                }

            Garden(new Vector3(-41.1f, 0, 44f), 0);
            Garden(new Vector3(36.4f, 0, 51.9f), .2f);
            Garden(new Vector3(14.4f, 0, 21f), -.12f);

            void Garden(Vector3 centre, float turn)
            {
                var right = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
                var forward = new Vector3(-right.z, 0, right.x);
                for (int row = -1; row <= 1; row++)
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector3 plant = centre + forward * (i * .61f) + right * (row * .7f);
                        StorybookPiece(street, "Nature/Bush_Common_Flowers", OnGround(plant),
                            new Vector3(.53f, .28f, .5f), Range(random, 0, 360));
                    }
            }

            MarketProp("Props/Stall_Empty", -7.2f, 3.7f, new Vector3(3.2f, 2.9f, 2f), 112);
            MarketProp("Props/Stall_Empty", 7.4f, 3.5f, new Vector3(3.2f, 2.9f, 2f), -104);
            MarketProp("Props/Barrel_Apples", 5.6f, 2.4f, new Vector3(.72f, .88f, .73f), 15);
            MarketProp("Props/Bench", -6.4f, -3.5f, new Vector3(1.7f, .86f, .67f), 43);
            StorybookPiece(street, "Props/Bench", OnGround(clearing + new Vector3(2.9f, 0, 3.5f)),
                new Vector3(1.7f, .86f, .67f), 150);

            void MarketProp(string asset, float x, float z, Vector3 size, float yaw) =>
                StorybookPiece(street, asset, OnGround(market + new Vector3(x, 0, z)), size, yaw);
        }

        internal bool PlaceStorybookProp(string model, Transform parent, Vector3 position)
        {
            if (model == "TrainingDummy")
                return StorybookPiece(parent, "Props/Dummy", position, new Vector3(.87f, 1.84f, .75f), -9f) != null;
            if (model != "Spellbook")
                return false;

            StorybookPiece(parent, "Nature/Rock_Medium_2", position, new Vector3(1.42f, .66f, 1.24f), -18f);
            StorybookPiece(parent, "Props/BookStand", position + Vector3.up * .64f, new Vector3(.55f, .20f, .48f), -18f);
            var book = StorybookPiece(parent, "Props/Book_7", position + Vector3.up * .83f,
                new Vector3(.45f, .12f, .36f), -18f);
            if (book == null)
                return false;
            var glow = new GameObject("Spellbook glow").AddComponent<Light>();
            glow.transform.SetParent(book, false);
            glow.transform.localPosition = Vector3.up * .23f;
            glow.type = LightType.Point;
            glow.range = 2f;
            glow.intensity = 1.15f;
            glow.color = new Color(.71f, .87f, 1f);
            return true;
        }
    }
}
