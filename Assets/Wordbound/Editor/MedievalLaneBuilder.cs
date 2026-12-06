using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wordbound
{
    public sealed partial class MedievalLaneBuilder
    {
        private const string Folder = "Assets/Wordbound/MedievalLane";
        private const string ScenePath = Folder + "/MedievalLane.unity";
        private const string MeshPath = Folder + "/StreetGeometry.asset";
        private const string ClothMerchantObjectName = "ReplacementClothMerchant - West 3";
        private const string ClothMerchantFolder = Folder + "/MeshyMarketKit/ReplacementClothMerchant/";
        private const string ClothMerchantMeshPath = ClothMerchantFolder + "ReplacementClothMerchant.asset";
        private const string ClothMerchantMaterialPath = ClothMerchantFolder + "ReplacementClothMerchant.mat";
        private const string MarketMinsterObjectName = "Meshy Market Minster";
        private const string MarketMinsterMeshPath = Folder + "/MeshyMarketKit/MarketMinster/MarketMinster.asset";
        private readonly System.Random random = new(7419);
        private readonly Dictionary<Material, List<CombineInstance>> pieces = new();
        private Mesh cube, cylinder, roof, stone, spire;
        private Material plaster, palePlaster, oak, trim, slate, greySlate, mortar, glass, iron, lantern;
        private Material[] cobbles, masonry;
        private int meshNumber;

        [MenuItem("Wordbound/Open Medieval Lane")]
        public static void Create()
        {
            var current = EditorSceneManager.GetActiveScene();
            if (System.IO.File.Exists(ScenePath) && System.IO.File.Exists(MeshPath))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
                return;
            }

            if (!Application.isBatchMode && current.path != ScenePath &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            new MedievalLaneBuilder().Build();
        }

        [MenuItem("Wordbound/Open Medieval Lane", true)]
        private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [InitializeOnLoadMethod]
        private static void RefreshLoadedLane()
        {
            EditorApplication.delayCall += ReloadStaleLane;
            EditorApplication.playModeStateChanged += RefreshLaneAfterPlay;
        }

        private static void RefreshLaneAfterPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += ReloadStaleLane;
        }

        internal static void QueueLaneRefresh()
        {
            EditorApplication.delayCall -= ReloadStaleLane;
            EditorApplication.delayCall += ReloadStaleLane;
        }

        private static void ReloadStaleLane()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Scene scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.isDirty || scene.path != ScenePath ||
                EditorSceneManager.sceneCount != 1)
                return;

            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                if (root.name != "Minster court")
                    continue;

                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MarketMinsterMeshPath);
                if (mesh != null &&
                    root.transform.Find(MarketMinsterObjectName)?.GetComponent<MeshFilter>()?.sharedMesh != mesh &&
                    System.IO.File.ReadAllText(ScenePath).Contains("m_Name: " + MarketMinsterObjectName))
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    return;
                }
                break;
            }

            foreach (var root in roots)
            {
                if (root.name != "West house 3")
                    continue;

                var clothMerchant = root.transform.Find(ClothMerchantObjectName);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ClothMerchantMeshPath);
                var material = AssetDatabase.LoadAssetAtPath<Material>(ClothMerchantMaterialPath);
                if (mesh == null || material == null)
                    return;

                bool missingReference = clothMerchant == null ||
                    clothMerchant.GetComponent<MeshFilter>()?.sharedMesh != mesh ||
                    clothMerchant.GetComponent<MeshRenderer>()?.sharedMaterial != material;
                if (missingReference &&
                    System.IO.File.ReadAllText(ScenePath).Contains("m_Name: " + ClothMerchantObjectName))
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                return;
            }
        }

        private void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Wordbound", "MedievalLane");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            cube = PrimitiveMesh(PrimitiveType.Cube);
            cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
            roof = ProfileMesh("Gabled roof", new[] { new Vector2(-.5f, 0), new Vector2(.5f, 0), new Vector2(0, 1) });
            stone = ProfileMesh("Bevelled setts", new[] {
                new Vector2(-.5f, -.5f), new Vector2(.5f, -.5f),
                new Vector2(.5f, .18f), new Vector2(.40f, .5f),
                new Vector2(-.40f, .5f), new Vector2(-.5f, .18f) });
            AssetDatabase.CreateAsset(roof, MeshPath);
            AssetDatabase.AddObjectToAsset(stone, roof);
            spire = CreateSpire();
            AssetDatabase.AddObjectToAsset(spire, roof);

            plaster = Tone("Lime plaster", 0.91f, 0.74f, 0.52f);
            palePlaster = Tone("Pale lime plaster", 0.97f, 0.87f, 0.69f);
            oak = Tone("Blackened oak", 0.41f, 0.26f, 0.16f);
            trim = Tone("Weathered oak", 0.56f, 0.38f, 0.24f);
            slate = Tone("Dark roof tiles", 0.57f, 0.29f, 0.20f);
            greySlate = Tone("Grey roof tiles", 0.38f, 0.46f, 0.48f);
            mortar = Tone("Mortar", 0.48f, 0.43f, 0.37f);
            glass = Tone("Window recess", 0.27f, 0.34f, 0.36f);
            iron = Tone("Wrought iron", 0.24f, 0.23f, 0.21f);
            lantern = Tone("Lantern glass", 0.98f, 0.76f, 0.37f);
            cobbles = new[] { Tone("Light sett", 0.72f, 0.68f, 0.60f), Tone("Mid sett", 0.65f, 0.61f, 0.54f), Tone("Dark sett", 0.59f, 0.55f, 0.50f), Tone("Pale sett", 0.79f, 0.74f, 0.65f) };
            masonry = new[] { Tone("Limestone", 0.72f, 0.64f, 0.51f), Tone("Weathered limestone", 0.65f, 0.56f, 0.46f), Tone("Pale limestone", 0.82f, 0.75f, 0.61f) };

            BuildStreet();
            var houses = new List<Transform>();
            for (int side = -1; side <= 1; side += 2)
            {
                float z = -1;
                for (int i = 0; i < 8; i++)
                {
                    float width = Range(4.7f, 6.1f);
                    float middle = z + width * .5f;
                    float slope = StreetX(z + width) - StreetX(z);
                    var house = Group((side < 0 ? "West" : "East") + " house " + (i + 1),
                        new Vector3(StreetX(middle) + side * 4.55f, 0, middle),
                        side * 90 + Mathf.Atan2(slope, width) * Mathf.Rad2Deg);
                    houses.Add(house);
                    BuildHouse(house, width + .27f, Range(4.8f, 6.3f), i % 3 == (side < 0 ? 1 : 0), i + side);
                    z += width;
                }
            }

            AddArchitecture(houses, BuildMinster());
            PlaceMerchantTownhouses(houses);
            StageCamera();
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save the medieval lane scene.");
        }

        private static void PlaceMerchantTownhouses(List<Transform> houses)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/MerchantTownhouse.asset");
            var materials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>(Folder + "/MerchantTownhouse.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(Folder + "/MerchantTownhouseWarmLimestone.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(Folder + "/MerchantTownhouseWeatheredPlaster.mat"),
                AssetDatabase.LoadAssetAtPath<Material>(Folder + "/MerchantTownhouseHoneyPlaster.mat")
            };
            if (mesh == null || materials[0] == null)
                return;

            float[] heights = { 1.10f, 1f, .87f, 1.04f, .94f, 1.13f, .91f, .98f };
            for (int i = 0; i < houses.Count; i++)
            {
                var house = houses[i];
                foreach (Transform child in house)
                    child.gameObject.SetActive(false);

                var name = i == 1 ? "Meshy merchant townhouse" : "Meshy townhouse " + house.name.Replace(" house", "");
                var townhouse = new GameObject(name);
                townhouse.transform.SetParent(house, false);
                if (i != 1)
                {
                    var size = house.GetComponent<BoxCollider>().size;
                    float mirror = i % 3 == 1 ? 1 : -1;
                    townhouse.transform.localScale = new Vector3(mirror * size.x / 5.39f,
                        heights[(i + (i >= 8 ? 2 : 0)) % heights.Length], size.z / 4.48f);
                }
                townhouse.AddComponent<MeshFilter>().sharedMesh = mesh;
                townhouse.AddComponent<MeshRenderer>().sharedMaterial =
                    materials[i == 1 ? 0 : (i * 3 + i / 3) % materials.Length] ?? materials[0];
            }
        }

        private static Mesh PrimitiveMesh(PrimitiveType kind)
        {
            var sample = GameObject.CreatePrimitive(kind);
            var mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(sample);
            return mesh;
        }

        private Material Tone(string name, float red, float green, float blue)
        {
            var material = new Material(Shader.Find("Wordbound/Lane Etching")) { name = name };
            material.SetColor("_BaseColor", new Color(red, green, blue));
            float pattern = name.Contains("oak") ? 1 : name.Contains("plaster") ? 2 :
                (name.Contains("sett") || name.Contains("limestone") || name.Contains("tiles") ? 3 : 0);
            material.SetFloat("_SurfacePattern", pattern);
            material.SetFloat("_Smoothness", .06f);
            AssetDatabase.AddObjectToAsset(material, roof);
            return material;
        }

        private static Transform Group(string name, Vector3 position, float yaw = 0)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            return root;
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        private void Box(Material material, float x, float y, float z, float w, float h, float d, Quaternion rotation = default)
            => Shape(cube, material, new Vector3(x, y, z), new Vector3(w, h, d), rotation);

        private void Shape(Mesh mesh, Material material, Vector3 position, Vector3 scale, Quaternion rotation = default)
        {
            if (!pieces.TryGetValue(material, out var batch))
                pieces.Add(material, batch = new List<CombineInstance>());
            batch.Add(new CombineInstance {
                mesh = mesh,
                transform = Matrix4x4.TRS(position, rotation.Equals(default(Quaternion)) ? Quaternion.identity : rotation, scale)
            });
        }

        private void Beam(Material material, Vector3 from, Vector3 to, float width, float depth)
        {
            Vector3 centre = (from + to) * .5f;
            Vector3 length = to - from;
            Box(material, centre.x, centre.y, centre.z, width, length.magnitude, depth,
                Quaternion.FromToRotation(Vector3.up, length.normalized));
        }

        private void Finish(Transform group)
        {
            foreach (var pair in pieces)
            {
                var mesh = new Mesh { name = $"{++meshNumber:D3} {group.name} - {pair.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray());
                AssetDatabase.AddObjectToAsset(mesh, roof);
                var part = new GameObject(pair.Key.name);
                part.transform.SetParent(group, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = pair.Key;
            }
            pieces.Clear();
        }

        private static void Collider(Transform parent, Vector3 centre, Vector3 size)
        {
            var collider = parent.gameObject.AddComponent<BoxCollider>();
            collider.center = centre;
            collider.size = size;
        }

        private static Mesh ProfileMesh(string name, Vector2[] profile)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Face(params Vector3[] corners)
            {
                int start = vertices.Count;
                vertices.AddRange(corners);
                for (int i = 1; i + 1 < corners.Length; i++)
                    triangles.AddRange(new[] { start, start + i, start + i + 1 });
            }

            Vector3 Point(int i, float z) => new(profile[i].x, profile[i].y, z);
            var front = new Vector3[profile.Length];
            var back = new Vector3[profile.Length];
            for (int i = 0; i < profile.Length; i++)
            {
                front[i] = Point(profile.Length - 1 - i, -.5f);
                back[i] = Point(i, .5f);
                int next = (i + 1) % profile.Length;
                Face(Point(i, -.5f), Point(next, -.5f), Point(next, .5f), Point(i, .5f));
            }
            Face(front);
            Face(back);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static float StreetX(float z) => WordboundPrototype.StreetCentre(z);

        private void BuildStreet()
        {
            var street = Group("Cobblestone lane", Vector3.zero);
            Box(mortar, 2, -.20f, 25, 34, .32f, 66);
            Collider(street, new Vector3(2, -.18f, 25), new Vector3(34, .36f, 66));
            Finish(street);

            for (int section = 0; section < 8; section++)
            {
                float start = -6 + section * 8;
                for (int row = 0; row < 25; row++)
                {
                    float z = start + row * .32f;
                    float x = StreetX(z);
                    int extraColumns = z > 45 ? Mathf.Min(12, Mathf.FloorToInt((z - 45) * 3)) : 0;
                    for (int column = -extraColumns; column < 16 + extraColumns; column++)
                    {
                        float offset = (column + .5f) * .405f - 3.24f + (row % 2 == 0 ? -.09f : .09f);
                        Shape(stone, cobbles[random.Next(cobbles.Length)],
                            new Vector3(x + offset + Range(-.025f, .025f), Range(-.024f, -.012f), z),
                            new Vector3(Range(.373f, .398f), .074f, Range(.282f, .309f)),
                            Quaternion.Euler(0, Range(-3, 3), 0));
                    }

                    if (extraColumns > 0)
                        continue;

                    foreach (int side in new[] { -1, 1 })
                    {
                        Box(masonry[row % 3], x + side * 3.30f, .035f, z, .19f, .16f, .306f);
                        for (int slab = 0; slab < 3; slab++)
                            Box(cobbles[random.Next(4)], x + side * (3.54f + slab * .43f), .057f, z,
                                .416f, .105f, .306f);
                    }
                }
                Finish(Group("Paving section " + (section + 1), Vector3.zero));
            }
        }

        private void StageCamera()
        {
            var walker = Group("Street entrance", new Vector3(-.85f, 0, .8f), 3);
            var camera = new GameObject("Street-level camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            camera.transform.SetParent(walker, false);
            camera.transform.localPosition = new Vector3(0, 1.64f, 0);
            camera.transform.localRotation = Quaternion.Euler(-3, 0, 0);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.67f, .82f, .94f);
            camera.fieldOfView = 56;
            camera.nearClipPlane = .06f;
            var prototype = new SerializedObject(walker.gameObject.AddComponent<WordboundPrototype>());
            prototype.FindProperty("medievalLane").boolValue = true;
            prototype.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("Street market").AddComponent<MedievalLaneMarket>();

            var sun = new GameObject("Afternoon light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(49, -43, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.72f, .75f, .80f);
            RenderSettings.fog = false;
        }
    }
}



