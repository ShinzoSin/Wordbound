using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    [Serializable]
    public sealed class StorybookCityPlan
    {
        [Serializable]
        public sealed class Road
        {
            public string name;
            public float width;
            public float spacing;
            public Vector3[] points;
        }

        [Serializable]
        public class Pad
        {
            public string name;
            public Vector3 position;
            public Vector2 halfSize;
            public float blend;

            internal float Outside(Vector2 point) => Mathf.Max(
                Mathf.Abs(point.x - position.x) - halfSize.x,
                Mathf.Abs(point.y - position.z) - halfSize.y);
        }

        [Serializable]
        public sealed class Plot : Pad
        {
            public float yaw, width;
            public int variant;
        }

        public int seed;
        public Road[] roads;
        public Pad[] landmarks;
        public Plot[] plots;
        private readonly List<Lot> lots = new();
        public IReadOnlyList<Lot> Lots => lots;
        internal readonly List<Segment> Segments = new();

        public struct Lot
        {
            public Pad Pad;
            public float Yaw, Width;
            public Vector2? StreetAccess;
            public int Variant;
        }

        internal struct Segment
        {
            public Road Road;
            public Vector3 Start, End;
            public Vector2 Delta;
            public float LengthSquared;

            public float DistanceSquared(Vector2 p, out float fraction)
            {
                Vector2 fromStart = p - Flat(Start);
                fraction = Mathf.Clamp01(Vector2.Dot(fromStart, Delta) / LengthSquared);
                return (fromStart - Delta * fraction).sqrMagnitude;
            }
        }

        internal static Vector2 Flat(Vector3 p) => new(p.x, p.z);

        public static StorybookCityPlan Load()
        {
            var asset = Resources.Load<TextAsset>("Storybook/CityPlan");
            return asset == null ? null : JsonUtility.FromJson<StorybookCityPlan>(asset.text);
        }

        public void Prepare()
        {
            lots.Clear();
            Segments.Clear();
            foreach (var road in roads)
                for (int i = 1; i < road.points.Length; i++)
                {
                    Vector2 delta = Flat(road.points[i] - road.points[i - 1]);
                    if (delta.sqrMagnitude > .001f)
                        Segments.Add(new Segment { Road = road, Start = road.points[i - 1], End = road.points[i],
                            Delta = delta, LengthSquared = delta.sqrMagnitude });
                }

            if (plots != null)
                foreach (var plot in plots)
                    lots.Add(new Lot { Pad = plot, Width = plot.width, Yaw = plot.yaw, Variant = plot.variant });
            var random = new System.Random(seed);
            PlaceFrontages(random, false);
            PlaceFrontages(random, true);
        }

        private void PlaceFrontages(System.Random random, bool infill)
        {
            foreach (var road in roads)
            {
                if (road.spacing <= 0)
                    continue;
                float spacing = infill ? road.spacing * .47f : road.spacing;
                float next = spacing * .7f;
                foreach (var segment in Segments)
                {
                    if (segment.Road != road)
                        continue;
                    float length = Mathf.Sqrt(segment.LengthSquared);
                    Vector2 tangent = segment.Delta / length;
                    for (; next < length; next += spacing)
                    {
                        Vector3 front = Vector3.Lerp(segment.Start, segment.End, next / length);
                        if (front.z < 10 || front.z > 79)
                            continue;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float width = Mathf.Lerp(infill ? 4.7f : 5.05f, infill ? 5.2f : 6.3f, (float)random.NextDouble());
                            Vector2 inward = new Vector2(tangent.y, -tangent.x) * side;
                            Vector2 centre = Flat(front) + inward * (road.width * .5f + width * .71f + (infill ? 1.62f : .98f));
                            float padRadius = width * .71f + .10f;
                            if (NearRoad(centre, padRadius + .32f) ||
                                Array.Exists(landmarks, pad => pad.Outside(centre) < padRadius + .5f) ||
                                lots.Exists(lot => (Flat(lot.Pad.position) - centre).sqrMagnitude <
                                    Mathf.Pow(lot.Width * .69f + padRadius + .4f, 2)))
                                continue;

                            float height = front.y + (centre.x < -12f ? .38f : .08f);
                            lots.Add(new Lot
                            {
                                Pad = new Pad { name = road.name, position = new Vector3(centre.x, height, centre.y),
                                    halfSize = Vector2.one * padRadius, blend = 3f },
                                StreetAccess = Flat(front) + inward * (road.width * .5f - .15f),
                                Width = width, Yaw = Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg,
                                Variant = random.Next(2)
                            });
                        }
                    }
                    next -= length;
                }
            }
        }

        internal bool NearRoad(Vector2 point, float margin)
        {
            foreach (var segment in Segments)
            {
                float radius = segment.Road.width * .5f + margin;
                if (segment.DistanceSquared(point, out _) < radius * radius)
                    return true;
            }
            return false;
        }

        internal bool CanLandscape(Vector2 point, float clearance)
        {
            if (NearRoad(point, clearance) || Array.Exists(landmarks, pad => pad.Outside(point) < clearance))
                return false;
            foreach (var lot in lots)
            {
                if (lot.Pad.Outside(point) < clearance * .65f)
                    return false;
                if (lot.StreetAccess is not Vector2 entrance)
                    continue;
                Vector2 entry = Flat(lot.Pad.position) - entrance;
                float t = Mathf.Clamp01(Vector2.Dot(point - entrance, entry) / Mathf.Max(.001f, entry.sqrMagnitude));
                if ((point - entrance - entry * t).sqrMagnitude < (clearance + .8f) * (clearance + .8f))
                    return false;
            }
            return true;
        }

        internal float Height(float x, float z)
        {
            var point = new Vector2(x, z);
            float elevation = Mathf.SmoothStep(0f, 9.2f, Mathf.InverseLerp(2f, 143f, z));
            elevation += 3.6f * Mathf.Exp(-((x + 31f) * (x + 31f) / 455f + (z - 54f) * (z - 54f) / 800f));
            elevation += 1.65f * Mathf.Exp(-((x - 37f) * (x - 37f) / 620f + (z - 53f) * (z - 53f) / 850f));
            float wilderness = Mathf.Clamp01(Mathf.Max(Mathf.Abs(x) - 42f, z - 72f) / 28f);
            elevation += (Mathf.PerlinNoise(x * .026f + 17f, z * .024f + 72f) - .5f) * Mathf.Lerp(1.6f, 5.5f, wilderness);

            float nearestEdge = float.PositiveInfinity;
            float roadHeight = elevation;
            foreach (var segment in Segments)
            {
                float distance = Mathf.Sqrt(segment.DistanceSquared(point, out float t)) - segment.Road.width * .5f;
                if (distance >= nearestEdge)
                    continue;
                nearestEdge = distance;
                roadHeight = Mathf.Lerp(segment.Start.y, segment.End.y, t);
            }
            elevation = Mathf.Lerp(roadHeight, elevation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, 6.5f, nearestEdge)));
            foreach (var lot in lots)
                elevation = Flatten(lot.Pad, point, elevation);
            if (nearestEdge < 1.5f)
                elevation = Mathf.Lerp(roadHeight, elevation, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 1.5f, nearestEdge)));
            foreach (var pad in landmarks)
                elevation = Flatten(pad, point, elevation);
            return elevation;
        }

        private static float Flatten(Pad pad, Vector2 point, float elevation) =>
            Mathf.Lerp(pad.position.y, elevation, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0, pad.blend, pad.Outside(point))));
    }
}
