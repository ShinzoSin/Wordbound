using UnityEngine;

namespace Wordbound
{
    public sealed partial class MedievalLaneBuilder
    {
        private void BuildHouse(Transform group, float w, float eave, bool gable, int variant)
        {
            const float floor = 2.58f;
            const float depth = 4.45f;
            float top = eave - floor;
            float rise = gable ? w * .48f : 2.35f;
            Material wall = variant % 2 == 0 ? palePlaster : plaster;
            Material tiles = variant % 3 == 0 ? greySlate : slate;

            Box(plaster, 0, floor * .5f, depth * .5f, w, floor, depth);
            Box(wall, 0, floor + top * .5f, depth * .5f - .23f, w + .04f, top, depth + .46f);
            Box(oak, 0, floor - .04f, -.27f, w + .14f, .24f, .56f);
            Box(trim, 0, floor + .105f, -.46f, w + .07f, .085f, .13f);
            Box(oak, 0, eave - .075f, -.49f, w + .12f, .2f, .14f);

            for (int i = 0; i <= 5; i++)
            {
                float x = (i / 5f - .5f) * (w - .18f);
                Box(oak, x, floor + top * .5f, -.49f, i % 5 == 0 ? .17f : .11f, top, .11f);
                Beam(oak, new Vector3(x, 2.12f, -.035f), new Vector3(x, 2.51f, -.57f), .16f, .18f);
            }

            float sill = floor + top * .43f;
            Box(oak, 0, sill, -.5f, w, .14f, .12f);
            for (int i = 0; i < 5; i++)
            {
                float x = (i / 5f - .5f) * (w - .18f);
                float next = x + (w - .18f) / 5;
                Beam(trim, new Vector3(i % 2 == 0 ? x : next, floor + .16f, -.51f),
                    new Vector3(i % 2 == 0 ? next : x, sill, -.51f), .11f, .10f);
            }

            Window(-w * .25f, sill + (eave - sill) * .49f, -.56f, w * .23f, (eave - sill) * .69f);
            Window(w * .24f, sill + (eave - sill) * .49f, -.56f, w * .23f, (eave - sill) * .69f);
            Door(w * -.13f, -.055f);
            Window(w * .24f, 1.44f, -.055f, w * .27f, 1.14f);

            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 12; col++)
                {
                    float x = (col - 5.5f + (row % 2) * .12f) * w / 12;
                    if (row > 0 && Mathf.Abs(x + w * .13f) < .64f)
                        continue;
                    Box(masonry[random.Next(3)], x, .09f + row * .145f, -.047f, w / 12 - .022f, .132f, .105f);
                }

            foreach (float x in new[] { -w * .46f, w * .46f })
                for (int i = 0; i < 11; i++)
                    Box(masonry[i % 3], x, .17f + i * .212f, -.053f, i % 2 == 0 ? .28f : .39f, .195f, .116f);

            if (gable)
            {
                Shape(roof, wall, new Vector3(0, eave - .06f, 1.93f), new Vector3(w, rise, 4.9f));
                Beam(oak, new Vector3(-w * .5f, eave, -.54f), new Vector3(0, eave + rise, -.54f), .16f, .15f);
                Beam(oak, new Vector3(w * .5f, eave, -.54f), new Vector3(0, eave + rise, -.54f), .16f, .15f);
                Box(oak, 0, eave + rise * .47f, -.536f, .15f, rise * .94f, .12f);
                Window(.02f, eave + rise * .43f, -.62f, .57f, .91f);
                TileRoof(w + .63f, rise, 5.45f, eave, 1.95f, false, tiles);
            }
            else
            {
                TileRoof(5.4f, rise, w + .55f, eave, 1.97f, true, tiles);
                float x = w * (variant % 2 == 0 ? -.19f : .18f);
                Box(wall, x, eave + .59f, -.10f, 1.04f, 1.18f, .95f);
                Window(x, eave + .63f, -.60f, .62f, .78f);
                Shape(roof, tiles, new Vector3(x, eave + 1.16f, -.06f), new Vector3(1.31f, .49f, 1.32f));
            }

            float chimneyX = w * .31f;
            float chimneyY = eave + rise * .78f;
            for (int i = 0; i < 9; i++)
                Box(masonry[i % 3], chimneyX, chimneyY - .8f + i * .163f, 2.18f, .47f, .156f, .55f);
            Box(oak, chimneyX, chimneyY + .64f, 2.18f, .57f, .135f, .63f);

            if (variant % 2 == 0)
                WallLantern(w * .35f, 2.37f);
            if (variant % 3 == 1)
            {
                Barrel(-w * .37f, -.60f);
                Barrel(-w * .24f, -.72f);
            }
            if (variant == 2)
            {
                Beam(iron, new Vector3(-w * .35f, 2.45f, 0), new Vector3(-w * .35f, 2.45f, -1.0f), .06f, .06f);
                Box(oak, -w * .35f, 2.19f, -.78f, .13f, .36f, .66f);
                Box(trim, -w * .35f, 2.34f, -.78f, .15f, .065f, .70f);
                Box(trim, -w * .35f, 2.03f, -.78f, .15f, .065f, .70f);
            }

            Collider(group, new Vector3(0, floor * .5f, depth * .5f), new Vector3(w, floor, depth));
            Finish(group);
        }

        private void TileRoof(float width, float rise, float length, float y, float z, bool turned, Material tiles)
        {
            Quaternion yaw = Quaternion.Euler(0, turned ? 90 : 0, 0);
            var basePoint = new Vector3(0, y, z);
            Shape(roof, tiles, basePoint, new Vector3(width, rise, length), yaw);
            float angle = Mathf.Atan2(rise, width * .5f) * Mathf.Rad2Deg;
            float run = new Vector2(width * .5f, rise).magnitude;
            for (int side = -1; side <= 1; side += 2)
            {
                Quaternion slope = yaw * Quaternion.Euler(0, 0, -side * angle);
                for (int row = 0; row < 12; row++)
                {
                    float t = (row + .5f) / 12;
                    var rowCentre = new Vector3(side * width * .5f * (1 - t), rise * t + .022f, 0);
                    int count = Mathf.CeilToInt(length / .38f);
                    float step = length / count;
                    for (int i = 0; i < count; i++)
                    {
                        float along = (i + .5f - count * .5f) * step + (row % 2 == 1 ? step * .18f : 0);
                        Vector3 point = basePoint + yaw * (rowCentre + new Vector3(0, Range(0, .018f), along));
                        Shape(cube, random.Next(8) == 0 ? (tiles == slate ? greySlate : slate) : tiles,
                            point, new Vector3(run / 12 + .016f, .055f, step * .93f), slope);
                    }
                }
            }
            Shape(cube, oak, basePoint + Vector3.up * (rise + .025f), new Vector3(.14f, .115f, length + .10f), yaw);
        }

        private void Window(float x, float y, float z, float w, float h)
        {
            Box(oak, x, y, z, w + .15f, h + .17f, .17f);
            Box(glass, x, y, z - .096f, w, h, .039f);
            for (int i = 1; i < 4; i++)
                Box(trim, x + (i / 4f - .5f) * w, y, z - .126f, .028f, h, .029f);
            for (int i = 1; i < 4; i++)
                Box(trim, x, y + (i / 4f - .5f) * h, z - .127f, w, .028f, .029f);
            Box(trim, x, y - h * .5f - .047f, z - .075f, w + .28f, .095f, .31f);
        }

        private void Door(float x, float z)
        {
            Box(oak, x, 1.09f, z, 1.27f, 2.12f, .17f);
            for (int plank = 0; plank < 7; plank++)
                Box(plank % 3 == 0 ? trim : oak, x + (plank - 3) * .15f, 1.05f, z - .105f, .141f, 1.92f, .05f);
            Box(iron, x + .30f, 1.04f, z - .15f, .077f, .077f, .052f);
            Box(masonry[0], x, .072f, z - .13f, 1.33f, .145f, .47f);
            Box(trim, x, 2.09f, z - .09f, 1.39f, .15f, .25f);
        }

        private void WallLantern(float x, float y)
        {
            Box(iron, x, y + .16f, -.32f, .055f, .06f, .65f);
            Box(iron, x, y + .075f, -.63f, .045f, .24f, .045f);
            Box(lantern, x, y - .13f, -.63f, .235f, .30f, .22f);
            Box(iron, x, y + .04f, -.63f, .31f, .067f, .3f);
            Box(iron, x, y - .29f, -.63f, .28f, .054f, .27f);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Box(iron, x + .114f * i, y - .13f, -.63f + .107f * j, .035f, .32f, .035f);
        }

        private void Barrel(float x, float z)
        {
            Shape(cylinder, trim, new Vector3(x, .34f, z), new Vector3(.54f, .34f, .54f));
            Shape(cylinder, trim, new Vector3(x, .33f, z), new Vector3(.59f, .19f, .59f));
            foreach (float y in new[] { .15f, .52f })
                Shape(cylinder, iron, new Vector3(x, y, z), new Vector3(.61f, .027f, .61f));
        }
    }
}
