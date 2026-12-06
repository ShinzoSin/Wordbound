using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Wordbound
{
    public sealed partial class MedievalLaneBuilder
    {
        private const string DetailRoot = "Architectural details";

        [MenuItem("Wordbound/Finish Medieval Lane Buildings")]
        private static void FinishExistingBuildings()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                Debug.LogWarning("Open Medieval Lane before adding its architectural details.");
                return;
            }

            var roots = scene.GetRootGameObjects();
            var houses = roots.Where(root => root.name.StartsWith("West house ") || root.name.StartsWith("East house ")).ToArray();
            if (houses.Length == 0 || houses.Any(house => house.transform.Find(DetailRoot) != null))
                return;

            var builder = new MedievalLaneBuilder();
            var assets = AssetDatabase.LoadAllAssetsAtPath(MeshPath);
            builder.roof = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            builder.cube = PrimitiveMesh(PrimitiveType.Cube);
            builder.cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
            builder.meshNumber = assets.Length;
            Material Get(string name) => assets.OfType<Material>().Single(material => material.name == name);
            builder.oak = Get("Blackened oak");
            builder.trim = Get("Weathered oak");
            builder.iron = Get("Wrought iron");
            builder.slate = Get("Dark roof tiles");
            builder.glass = Get("Window recess");
            builder.masonry = new[] { Get("Limestone"), Get("Weathered limestone"), Get("Pale limestone") };
            builder.AddArchitecture(houses.Select(house => house.transform),
                roots.Single(root => root.name == "Minster court").transform);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private void AddArchitecture(System.Collections.Generic.IEnumerable<Transform> houses, Transform minster)
        {
            int index = 0;
            foreach (var house in houses)
            {
                float width = house.GetComponent<BoxCollider>().size.x;
                var windowMesh = house.Find(glass.name).GetComponent<MeshFilter>().sharedMesh;
                float windowX = width * .24f;
                var upper = windowMesh.vertices.Where(v => v.y > 3 && Mathf.Abs(v.x - windowX) < width * .15f
                    && Mathf.Abs(v.z + .6365f) < .0005f);
                float bottom = upper.Min(v => v.y);
                float top = upper.Max(v => v.y);
                float eave = 2.58f + (top - 2.58f) / .906f;
                DetailHouse(house, width, (top + bottom) * .5f, top - bottom, eave, index++);
            }
            DetailMinster(minster);
        }

        private static Transform DetailsUnder(Transform parent)
        {
            var child = new GameObject(DetailRoot).transform;
            child.SetParent(parent, false);
            return child;
        }

        private void DetailHouse(Transform house, float width, float windowY, float windowHeight, float eave, int index)
        {
            float windowWidth = width * .23f;
            Shutters(width * .24f, windowY, -.67f, windowWidth, windowHeight, index);
            if (index % 4 == 1)
                Oriel(-width * .25f, windowY, windowWidth, windowHeight);
            else
                Shutters(-width * .25f, windowY, -.67f, windowWidth, windowHeight, index + 1);

            if (index % 3 == 0)
                ShopHood(width * .22f, width * .36f);
            else
                Shutters(width * .24f, 1.44f, -.167f, width * .27f, 1.14f, index);

            float door = -width * .13f;
            foreach (int side in new[] { -1, 1 })
            {
                float jamb = door + side * .67f;
                Box(trim, jamb, 1.13f, -.15f, .14f, 2.06f, .19f);
                Box(masonry[2], jamb, .18f, -.17f, .20f, .24f, .25f);
            }

            foreach (float y in new[] { .57f, 1.61f })
            {
                Box(iron, door - .29f, y, -.198f, .41f, .05f, .023f);
                for (int peg = 0; peg < 3; peg++)
                    Box(trim, door - .45f + peg * .14f, y, -.215f, .029f, .029f, .017f);
            }

            int courses = index % 3 == 0 ? 6 : 3;
            for (int row = 0; row < courses; row++)
            {
                float x = -width * .5f + (row % 2 == 0 ? .05f : -.13f);
                while (x < width * .5f - .26f)
                {
                    float length = Range(.22f, .49f);
                    float middle = x + length * .5f;
                    if (Mathf.Abs(middle - door) > .85f + length * .5f)
                    {
                        Box(masonry[random.Next(3)], middle, .115f + row * .137f + Range(-.013f, .013f),
                            -.072f, length - .015f, Range(.107f, .130f), Range(.085f, .145f),
                            Quaternion.Euler(0, 0, Range(-3, 3)));
                    }
                    x += length;
                }
            }

            for (int bay = 0; bay <= 5; bay++)
            {
                float x = (bay / 5f - .5f) * (width - .18f);
                Box(trim, x, 2.54f, -.581f, .16f, .16f, .09f);
                Box(oak, x, eave - .23f, -.57f, .115f, .15f, .26f);
                Box(iron, x, 2.54f, -.633f, .036f, .036f, .022f);
            }
            Finish(DetailsUnder(house));
        }

        private void Shutters(float x, float y, float z, float width, float height, int variant)
        {
            float panel = width * .31f;
            foreach (int side in new[] { -1, 1 })
            {
                float hinge = x + side * (width * .5f + .07f);
                var rotation = Quaternion.Euler(0, side * (variant % 3 == 0 ? 43 : 15), 0);
                Vector3 centre = new Vector3(hinge, y, z) + rotation * new Vector3(side * panel * .5f, 0, 0);
                for (int plank = 0; plank < 3; plank++)
                {
                    Vector3 p = centre + rotation * new Vector3((plank - 1) * panel / 3, 0, 0);
                    Shape(cube, plank == 1 ? oak : trim, p, new Vector3(panel / 3 - .008f, height, .062f), rotation);
                }
                for (int strap = -1; strap <= 1; strap += 2)
                {
                    Vector3 p = centre + rotation * new Vector3(0, strap * height * .31f, -.048f);
                    Shape(cube, iron, p, new Vector3(panel * .94f, .043f, .029f), rotation);
                }
            }
            Box(oak, x, y - height * .5f - .09f, z - .07f, width + .33f, .085f, .32f);
        }

        private void Oriel(float x, float y, float width, float height)
        {
            float baseY = y - height * .56f;
            Box(oak, x, y, -.76f, width + .37f, height + .24f, .38f);
            Window(x, y, -.98f, width, height * .88f);
            float lintel = y + height * .57f;
            Box(trim, x, lintel, -.86f, width + .53f, .13f, .58f);
            Box(oak, x, baseY, -.85f, width + .45f, .12f, .55f);
            foreach (int side in new[] { -1, 1 })
            {
                float brace = x + side * width * .38f;
                Beam(trim, new Vector3(brace, baseY - .40f, -.49f),
                    new Vector3(brace, baseY, -1.01f), .13f, .15f);
            }
        }

        private void ShopHood(float x, float width)
        {
            for (int i = 0; i < 8; i++)
            {
                float xTile = x + (i - 3.5f) * width / 8f;
                Box(slate, xTile, 2.27f + Range(-.014f, .014f), -.45f,
                    width / 8f - .008f, .065f, .94f, Quaternion.Euler(-19, 0, 0));
            }
            Box(trim, x, 2.10f, -.89f, width + .06f, .13f, .09f);
            foreach (int side in new[] { -1, 1 })
            {
                float post = x + side * width * .44f;
                Beam(oak, new Vector3(post, 1.80f, -.10f), new Vector3(post, 2.10f, -.87f), .105f, .10f);
            }
        }

        private void DetailMinster(Transform minster)
        {
            foreach (float x in new[] { -6.6f, -2.75f, 2.75f, 6.6f })
            {
                Box(masonry[1], x, 1.28f, -.35f, .72f, 2.56f, .79f);
                Box(masonry[0], x, 3.63f, -.26f, .56f, 2.25f, .56f);
                Box(masonry[2], x, 2.57f, -.39f, .84f, .16f, .84f);
                Box(masonry[2], x, 4.76f, -.28f, .67f, .16f, .64f);
            }
            for (int block = -14; block <= 14; block++)
                Box(masonry[(block + 15) % 3], block * .54f, 4.87f, -.19f, .27f, .28f, .29f);

            for (int tier = 0; tier < 4; tier++)
            {
                Box(masonry[2], 0, .055f + tier * .075f, -.71f + tier * .115f,
                    3.1f - tier * .12f, .11f, .40f);
            }
            Finish(DetailsUnder(minster));
        }
    }
}
