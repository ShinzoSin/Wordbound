using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private static readonly Vector2[] TrailBends =
        {
            new Vector2(-1.4f, -13), new Vector2(-.8f, -8), new Vector2(-.4f, -4),
            Vector2.zero, new Vector2(.55f, 3), new Vector2(2.2f, 5.45f),
            new Vector2(4.85f, 7.1f), new Vector2(6.1f, 9.5f)
        };

        private readonly List<Mesh> woodlandMeshes = new List<Mesh>();

        private void BuildWoodland()
        {
            Block("Woodland ground", PrimitiveType.Cube, Vector3.down * .3f,
                new Vector3(54, .6f, 60), new Color(.34f, .41f, .30f));
            var random = new System.Random(1682);
            string[] trees = { "pine", "birch", "oak", "willow" };
            for (int i = 0; i < 15; i++)
            {
                float z = -16 + i * 2.65f;
                Tree(new Vector3(-12.4f + Sample(random, -1.7f, .6f), 0, z), trees[i % 4], Sample(random, 4, 6), 3.9f);
                Tree(new Vector3(12.5f + Sample(random, -.5f, 1.5f), 0, z + .7f), trees[(i + 2) % 4], Sample(random, 4.2f, 6.2f), 4);
                Tree(new Vector3(-19 + Sample(random, -2, 2), 0, z + .9f), trees[(i + 1) % 4], 6.5f, 5);
                Tree(new Vector3(19 + Sample(random, -2, 2), 0, z), trees[i % 4], 6.7f, 5);
            }

            for (int i = 0; i < 16; i++)
            {
                float x = -18 + i * 2.4f;
                Tree(new Vector3(x, 0, 15 + Sample(random, 0, 3.2f)), trees[i % 4], Sample(random, 4.8f, 7.2f), 4.8f);
            }
            Tree(new Vector3(-4.1f, 0, 3.9f), "birch", 5.8f, 3);
            Tree(new Vector3(-5.3f, 0, 10.2f), "pine", 6.1f, 3.65f);
            Tree(new Vector3(8.7f, 0, 10.8f), "willow", 5.5f, 4.3f);
            Tree(new Vector3(6.1f, 0, 13.0f), "pine", 7, 4);
            Tree(new Vector3(3.3f, 0, 11.9f), "birch", 6, 3.15f);

            DrawWoodlandRibbon("Winding trail", TrailBends, 1.18f, .012f, new Color(.86f, .79f, .65f));
            var creek = new Vector2[17];
            for (int i = 0; i < creek.Length; i++)
            {
                float z = -11 + i * 1.8f;
                creek[i] = new Vector2(CreekX(z), z);
            }
            DrawWoodlandRibbon("Creek banks", creek, 1.55f, .021f, new Color(.67f, .60f, .48f));
            DrawWoodlandRibbon("Creek", creek, 1.20f, .030f, new Color(.65f, .70f, .67f));
            DrawCreekRipples(random);

            WoodlandArt("cabin", new Vector3(6.25f, 0, 10.5f), 4.3f, 5.2f);
            WoodlandArt("bridge", new Vector3(4.0f, .03f, 6.25f), 1.85f, 3.65f);
            WoodlandArt("log", new Vector3(-2.65f, 0, 2.4f), .62f, 2.45f);
            WoodlandArt("boulder", new Vector3(2.1f, 0, 7.75f), 1.05f, 2);
            WoodlandArt("boulder", new Vector3(5.9f, 0, 4.05f), .83f, 1.45f);
            WoodlandArt("boulder", new Vector3(-1.8f, 0, -5.1f), .62f, 1.35f);

            for (int segment = 0; segment < TrailBends.Length - 1; segment++)
            {
                Vector2 from = TrailBends[segment];
                Vector2 to = TrailBends[segment + 1];
                Vector2 tangent = (to - from).normalized;
                Vector2 edge = new Vector2(tangent.y, -tangent.x);
                int count = Mathf.CeilToInt(Vector2.Distance(from, to) * 1.65f);
                for (int i = 0; i < count; i++)
                {
                    Vector2 position = Vector2.Lerp(from, to, (i + .35f) / count);
                    if (Mathf.Abs(position.x - CreekX(position.y)) < 1.45f)
                        continue;
                    if (i % 3 != 2)
                    {
                        var step = position + edge * Sample(random, -.65f, .65f);
                        float size = Sample(random, .49f, .93f);
                        DrawWoodlandSketch("Stepping stone", "Woodland/stepping-stone",
                            Ground(step, .048f), size, size * 1.1f, false,
                            Quaternion.Euler(90, Sample(random, -30, 30), 0));
                    }
                    foreach (int side in new[] { -1, 1 })
                    {
                        var verge = position + edge * (side * Sample(random, 1.27f, 2.0f));
                        if (Mathf.Abs(verge.x - CreekX(verge.y)) < 1.42f)
                            continue;
                        string resource = i % 4 == 0 ? "Plants/fern" : "Woodland/grass";
                        DrawWoodlandSketch("Trail undergrowth", resource, Ground(verge), Sample(random, .33f, .7f), .85f);
                    }
                }
            }

            for (int i = 0; i < 52; i++)
            {
                float x = (i % 2 == 0 ? 1 : -1) * Sample(random, 6.8f, 15.3f);
                float z = Sample(random, -12, 15);
                if (x > 0 && z > 5 && z < 11)
                    continue;
                string plant = i % 6 == 0 ? "Plants/bramble" : i % 3 == 0 ? "Plants/fern" : "Woodland/grass";
                DrawWoodlandSketch("Forest floor planting", plant, new Vector3(x, 0, z),
                    Sample(random, .30f, .81f), 1.15f);
            }

            for (int i = 0; i < 45; i++)
            {
                float z = Sample(random, -10, 12.5f);
                bool rightBank = i % 2 == 0;
                float x = CreekX(z) + (rightBank ? 1 : -1) * Sample(random, 1.38f, 1.97f);
                if (z > 5.65f && z < 8.15f)
                    continue;
                string plant = i % 4 == 0 ? "Plants/reed" : "Woodland/grass";
                DrawWoodlandSketch("Creek bank planting", plant, new Vector3(x, 0, z),
                    Sample(random, .34f, .66f), .9f);
            }
        }

        private static float Sample(System.Random random, float low, float high)
        {
            return Mathf.Lerp(low, high, (float)random.NextDouble());
        }

        private static float CreekX(float z) => 4.1f + Mathf.Sin(z * .30f + .25f) * .44f;
        private static Vector3 Ground(Vector2 point, float y = 0) => new Vector3(point.x, y, point.y);

        private void WoodlandArt(string word, Vector3 origin, float height, float maxWidth)
        {
            DrawWoodlandSketch(WordBank.Display(word), "Woodland/" + word, origin, height, maxWidth);
        }

        private void DrawWoodlandRibbon(string name, Vector2[] bends, float halfWidth, float y, Color tint)
        {
            var vertices = new Vector3[bends.Length * 2];
            var indices = new int[(bends.Length - 1) * 6];
            for (int i = 0; i < bends.Length; i++)
            {
                Vector2 forward = (bends[Mathf.Min(i + 1, bends.Length - 1)] - bends[Mathf.Max(0, i - 1)]).normalized;
                Vector2 across = new Vector2(forward.y, -forward.x) * halfWidth * (1 + Mathf.Sin(i * 3.9f) * .11f);
                vertices[i * 2] = Ground(bends[i] - across, y);
                vertices[i * 2 + 1] = Ground(bends[i] + across, y);
                if (i < bends.Length - 1)
                    AddWoodlandQuad(indices, i * 6, i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3);
            }
            DrawWoodlandGround(name, vertices, indices, tint);
        }

        private void DrawCreekRipples(System.Random random)
        {
            const int count = 114;
            var vertices = new Vector3[count * 4];
            var indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                float z = Sample(random, -10.5f, 17);
                float x = CreekX(z) + Sample(random, -.83f, .83f);
                float width = Sample(random, .09f, .46f);
                float length = Sample(random, .018f, .061f);
                int start = i * 4;
                vertices[start] = new Vector3(x - width, .041f, z);
                vertices[start + 1] = new Vector3(x + width, .041f, z + .009f);
                vertices[start + 2] = new Vector3(x - width * .75f, .041f, z + length);
                vertices[start + 3] = new Vector3(x + width * .85f, .041f, z + length - .008f);
                AddWoodlandQuad(indices, i * 6, start, start + 1, start + 2, start + 3);
            }
            DrawWoodlandGround("Creek ripples", vertices, indices, new Color(.48f, .54f, .50f));
        }

        private static void AddWoodlandQuad(int[] indices, int offset, int a, int b, int c, int d)
        {
            indices[offset] = a;
            indices[offset + 1] = c;
            indices[offset + 2] = b;
            indices[offset + 3] = b;
            indices[offset + 4] = c;
            indices[offset + 5] = d;
        }

        private void DrawWoodlandGround(string name, Vector3[] vertices, int[] indices, Color tint)
        {
            var mesh = new Mesh { name = name, vertices = vertices, uv = new Vector2[vertices.Length], triangles = indices };
            mesh.RecalculateBounds();
            woodlandMeshes.Add(mesh);
            var art = new GameObject(name);
            art.transform.SetParent(world, false);
            art.AddComponent<MeshFilter>().sharedMesh = mesh;
            SetWoodlandMaterial(art, Texture2D.whiteTexture, tint, .22f);
        }

        private static void SetWoodlandMaterial(GameObject art, Texture texture, Color tint, float paperGrain = 0)
        {
            var renderer = art.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>("WordboundWolf");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap", texture);
            properties.SetColor("_BaseColor", tint);
            properties.SetFloat("_WoodlandGrain", paperGrain);
            renderer.SetPropertyBlock(properties);
        }
    }
}
