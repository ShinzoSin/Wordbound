using UnityEngine;

namespace Wordbound
{
    public sealed partial class MedievalLaneBuilder
    {
        private Transform BuildMinster()
        {
            var court = Group("Minster court", new Vector3(StreetX(49), 0, 53));
            Box(masonry[1], 0, 2.56f, 1.5f, 16, 5.12f, 3);
            Box(masonry[2], 0, 5.14f, -.11f, 16.2f, .18f, .35f);
            Box(plaster, 0, 6.72f, 2.7f, 8.1f, 3.25f, 4.6f);
            Shape(roof, slate, new Vector3(0, 8.35f, 2.6f), new Vector3(8.45f, 3.7f, 5.45f));
            Lancet(0, 6.05f, .365f, 1.24f, 1.9f);
            Lancet(0, .12f, -.07f, 2.52f, 3.93f);
            Lancet(-4.35f, .94f, -.07f, 1.34f, 2.62f);
            Lancet(4.35f, .94f, -.07f, 1.34f, 2.62f);
            for (int row = 0; row < 14; row++)
            {
                float y = .18f + row * .346f;
                for (int col = -12; col <= 12; col++)
                {
                    float x = col * .63f + (row % 2) * .28f;
                    if ((Mathf.Abs(x) < 1.53f && y < 4.35f) ||
                        (Mathf.Abs(Mathf.Abs(x) - 4.35f) < .87f && y > .75f && y < 3.74f))
                        continue;
                    Box(masonry[random.Next(3)], x, y, -.052f, .60f, .324f, .12f);
                }
            }

            Tower(-4.2f, 13.8f, 6.45f);
            Tower(4.4f, 12.2f, 2.9f);
            Collider(court, new Vector3(0, 2.56f, 1.5f), new Vector3(16, 5.12f, 3));
            Finish(court);
            return court;
        }

        private void Tower(float x, float height, float spire)
        {
            const float z = 4.1f;
            Box(masonry[2], x, height * .5f, z, 2.75f, height, 2.65f);
            for (int i = 0; i < 4; i++)
            {
                float y = height - i * 2.15f;
                Box(masonry[1], x, y, z, 3, .18f, 2.96f);
            }

            Lancet(x - .55f, height - 4.0f, z - 1.34f, .69f, 1.7f);
            Lancet(x + .55f, height - 4.0f, z - 1.34f, .69f, 1.7f);
            Lancet(x, height - 1.87f, z - 1.34f, .77f, 1.52f);
            Shape(this.spire, slate, new Vector3(x, height, z), new Vector3(3.04f, spire, 3.04f));
            Box(iron, x, height + spire + .14f, z, .06f, .72f, .06f);
            Box(iron, x, height + spire + .30f, z, .40f, .06f, .06f);
        }

        private static Mesh CreateSpire()
        {
            var vertices = new Vector3[24];
            var indices = new int[24];
            for (int side = 0; side < 8; side++)
            {
                float a = (side + .5f) * Mathf.PI / 4;
                float b = a + Mathf.PI / 4;
                int i = side * 3;
                vertices[i] = .5f * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                vertices[i + 1] = Vector3.up;
                vertices[i + 2] = .5f * new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b));
                indices[i] = i;
                indices[i + 1] = i + 1;
                indices[i + 2] = i + 2;
            }

            var mesh = new Mesh { name = "Octagonal minster spire", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void Lancet(float x, float y, float z, float w, float h)
        {
            float spring = h * .68f;
            var archBase = new Vector3(x, y + spring, z);
            Box(glass, x, y + spring * .5f, z, w, spring, .13f);
            Shape(roof, glass, archBase, new Vector3(w, h - spring, .13f));
            foreach (int side in new[] { -1, 1 })
            {
                float edge = x + side * w * .5f;
                for (int i = 0; i < 7; i++)
                    Box(masonry[i % 3], edge, y + (i + .5f) * spring / 7, z - .10f, .15f, spring / 7 - .014f, .18f);
                Beam(masonry[2], new Vector3(edge, y + spring, z - .11f),
                    new Vector3(x, y + h, z - .11f), .15f, .19f);
            }
            Box(trim, x, y + spring * .49f, z - .085f, .056f, spring, .05f);
        }
    }
}

