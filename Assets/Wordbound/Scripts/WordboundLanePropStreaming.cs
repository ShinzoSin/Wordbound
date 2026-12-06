using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private const float PropRetentionSeconds = 3f;
        private const float PropCleanupInterval = 10f;
        private readonly List<LaneProp> laneProps = new();
        private readonly Plane[] laneViewPlanes = new Plane[6];
        private AsyncOperation laneAssetCleanup;
        private float nextLaneAssetCleanup;
        private bool laneAssetsReleased;

        private sealed class LaneProp
        {
            public string Label, ModelName, SketchName, ResourcePath;
            public Transform Anchor;
            public float Height, Width, LastWanted;
            public GameObject Visual;
            public ResourceRequest MeshRequest, MaterialRequest;
            public bool UsingFallback;
        }

        private void RegisterLaneProp(string label, string modelName, string sketchName, Transform parent,
            Vector3 position, float height, float width, float yaw)
        {
            var anchor = new GameObject(label + " anchor").transform;
            anchor.SetParent(parent, false);
            anchor.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            laneProps.Add(new LaneProp
            {
                Label = label, ModelName = modelName, SketchName = sketchName,
                ResourcePath = $"MedievalLaneProps/{modelName}/{modelName}",
                Anchor = anchor, Height = height, Width = width
            });
        }

        private void UpdateLanePropStreaming()
        {
            if (laneProps.Count == 0 || view == null || player == null)
                return;

            GeometryUtility.CalculateFrustumPlanes(view, laneViewPlanes);
            float now = Time.unscaledTime;
            bool loading = false;
            bool releasedThisFrame = false;
            foreach (var prop in laneProps)
            {
                if (prop.UsingFallback)
                    continue;

                Vector3 position = prop.Anchor.position;
                // Pad the model's footprint to start loading before it reaches the screen edge.
                var bounds = new Bounds(position + Vector3.up * (prop.Height * .5f),
                    new Vector3(prop.Width + 4f, prop.Height + 4f, prop.Width + 4f));
                bool wanted = bounds.SqrDistance(player.position) <= Reach * Reach ||
                    GeometryUtility.TestPlanesAABB(laneViewPlanes, bounds);
                if (wanted)
                    prop.LastWanted = now;

                if (prop.MeshRequest != null && prop.MeshRequest.isDone && prop.MaterialRequest.isDone)
                {
                    if (wanted || now - prop.LastWanted < PropRetentionSeconds)
                        FinishLanePropLoad(prop);
                    releasedThisFrame |= prop.Visual == null;
                    prop.MeshRequest = null;
                    prop.MaterialRequest = null;
                }

                if (prop.Visual != null && !prop.UsingFallback && now - prop.LastWanted >= PropRetentionSeconds)
                {
                    Destroy(prop.Visual);
                    prop.Visual = null;
                    releasedThisFrame = true;
                }

                if (wanted && prop.Visual == null && !prop.UsingFallback && prop.MeshRequest == null &&
                    (laneAssetCleanup == null || laneAssetCleanup.isDone))
                {
                    prop.MeshRequest = Resources.LoadAsync<Mesh>(prop.ResourcePath);
                    prop.MaterialRequest = Resources.LoadAsync<Material>(prop.ResourcePath + "Material");
                }
                loading |= prop.MeshRequest != null;
            }

            // Destroy is deferred until the end of the frame. Scan only after those references are gone.
            if (laneAssetsReleased && !releasedThisFrame && !loading && now >= nextLaneAssetCleanup &&
                (laneAssetCleanup == null || laneAssetCleanup.isDone))
            {
                laneAssetCleanup = Resources.UnloadUnusedAssets();
                nextLaneAssetCleanup = now + PropCleanupInterval;
                laneAssetsReleased = false;
            }
            laneAssetsReleased |= releasedThisFrame;
        }

        private void FinishLanePropLoad(LaneProp prop)
        {
            var mesh = prop.MeshRequest.asset as Mesh;
            var material = prop.MaterialRequest.asset as Material;
            if (mesh == null || material == null)
            {
                prop.UsingFallback = true;
                DrawPropSketch(prop.Label, prop.SketchName, prop.Anchor.position, prop.Height, prop.Width)
                    ?.SetParent(prop.Anchor, true);
                return;
            }

            prop.Visual = new GameObject(prop.ModelName + " model");
            prop.Visual.transform.SetParent(prop.Anchor, false);
            Vector3 size = mesh.bounds.size;
            prop.Visual.transform.localScale = Vector3.one * Mathf.Min(prop.Height / size.y, prop.Width / size.x);
            prop.Visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            prop.Visual.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
