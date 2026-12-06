using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    public sealed class MedievalLaneMarket : MonoBehaviour
    {
        private const float HalfSpan = 4.35f;
        private readonly Dictionary<Color, Material> materials = new();
        private static readonly Color Hemp = new(.47f, .36f, .23f);
        private static readonly Color[] ClothColours =
        {
            new(.65f, .24f, .18f),
            new(.77f, .53f, .21f),
            new(.27f, .44f, .56f),
            new(.81f, .75f, .60f),
            new(.39f, .49f, .31f)
        };

        private Mesh clothMesh;

        private void Start()
        {
            clothMesh = CreateClothMesh();
            HangBunting(8.8f, 5.06f, 7f, .33f, 9, 0);
            HangBunting(19.5f, 4.90f, -9f, .43f, 8, 2);
            HangBunting(34f, 5.18f, 5f, .38f, 9, 4);
        }

        private void HangBunting(float z, float height, float yaw, float sag, int flagCount, int colourOffset)
        {
            var line = new GameObject("Street bunting").transform;
            line.SetParent(transform, false);
            line.SetPositionAndRotation(new Vector3(WordboundPrototype.StreetCentre(z), height, z),
                Quaternion.Euler(0f, yaw, 0f));

            const int ropeSegments = 24;
            for (int i = 0; i < ropeSegments; i++)
            {
                Vector3 from = RopePoint((float)i / ropeSegments, sag);
                Vector3 to = RopePoint((float)(i + 1) / ropeSegments, sag);
                Vector3 span = to - from;
                var rope = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rope.name = "Hemp rope";
                Destroy(rope.GetComponent<Collider>());
                rope.transform.SetParent(line, false);
                rope.transform.localPosition = (from + to) * .5f;
                rope.transform.localRotation = Quaternion.FromToRotation(Vector3.up, span);
                rope.transform.localScale = new Vector3(.015f, span.magnitude * .5f + .005f, .015f);
                rope.GetComponent<MeshRenderer>().sharedMaterial = BuntingMaterial(Hemp);
            }

            for (int i = 0; i < flagCount; i++)
            {
                float t = Mathf.Lerp(.13f, .87f, (float)i / (flagCount - 1));
                Vector3 slope = RopePoint(t + .01f, sag) - RopePoint(t - .01f, sag);
                float roll = Mathf.Atan2(slope.y, slope.x) * Mathf.Rad2Deg;
                var flag = new GameObject("Cloth pennant");
                flag.transform.SetParent(line, false);
                flag.transform.localPosition = RopePoint(t, sag);
                flag.transform.localRotation = Quaternion.AngleAxis(roll, Vector3.forward) *
                    Quaternion.Euler(i % 2 == 0 ? 7f : -6f, 0f, 0f);
                flag.transform.localScale = Vector3.one * (.90f + .05f * ((i + colourOffset) % 4));
                flag.AddComponent<MeshFilter>().sharedMesh = clothMesh;
                flag.AddComponent<MeshRenderer>().sharedMaterial =
                    BuntingMaterial(ClothColours[(i + colourOffset) % ClothColours.Length]);
            }
        }

        private static Vector3 RopePoint(float t, float sag)
        {
            return new Vector3(Mathf.Lerp(-HalfSpan, HalfSpan, t), -4f * sag * t * (1f - t), 0f);
        }

        private static Mesh CreateClothMesh()
        {
            // The upper hem follows the rope. The hanging rows add a shallow fold and an uneven lower hem.
            var front = new Vector3[]
            {
                new(-.14f, 0f, 0f), new(0f, 0f, 0f), new(.14f, 0f, 0f),
                new(-.137f, -.18f, .018f), new(.008f, -.18f, -.033f), new(.137f, -.17f, .014f),
                new(-.118f, -.36f, .045f), new(.014f, -.405f, -.012f), new(.119f, -.375f, .055f)
            };
            int[] face = { 0, 1, 3, 1, 4, 3, 1, 2, 4, 2, 5, 4, 3, 4, 6, 4, 7, 6, 4, 5, 7, 5, 8, 7 };
            var vertices = new Vector3[front.Length * 2];
            var triangles = new int[face.Length * 2];
            front.CopyTo(vertices, 0);
            front.CopyTo(vertices, front.Length);
            face.CopyTo(triangles, 0);
            for (int i = 0; i < face.Length; i++)
                triangles[face.Length + i] = front.Length + face[face.Length - 1 - i];

            var mesh = new Mesh { name = "Single folded cloth pennant", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material BuntingMaterial(Color colour)
        {
            if (!materials.TryGetValue(colour, out Material material))
            {
                material = new Material(Shader.Find("Wordbound/Lane Etching"));
                material.SetColor("_BaseColor", colour);
                materials.Add(colour, material);
            }
            return material;
        }

        private void OnDestroy()
        {
            Destroy(clothMesh);
            foreach (var material in materials.Values)
                Destroy(material);
        }
    }
}
