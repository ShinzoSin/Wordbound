using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    internal sealed partial class WordboundTravellerModel
    {
        private SkinnedMeshRenderer outfitBody, outfitEyes, outfitBrows;
        private Mesh uncoveredBody, helmetBody;

        private void AttachBaseBody()
        {
            const string baseBodyPath = OutfitPath + "BaseBodies/";
            var prefab = Resources.Load<GameObject>(baseBodyPath + body + "_None");
            if (prefab == null)
                return;

            uncoveredBody = Resources.Load<Mesh>(baseBodyPath + body + "_FittedBody");
            helmetBody = Resources.Load<Mesh>(baseBodyPath + body + "_FittedBodyHelmet");
            var outfitBones = new Dictionary<string, Transform>();
            var root = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips)?.parent;
            if (root == null)
                return;
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                outfitBones.TryAdd(bone.name, bone);

            eyeMaterial = MakeOutfitMaterial("Heads/T_Eye_Brown", .47f);
            browMaterial = MakeOutfitMaterial(body == "Male" ? "Heads/T_Hair_1_BaseColor" :
                "Heads/T_Hair_2_BaseColor", .15f);
            foreach (var source in prefab.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var layer = BindBodyLayer(source, outfitBones);
                if (layer == null)
                    continue;
                switch (source.name)
                {
                    case "Eyes":
                        outfitEyes = layer;
                        layer.sharedMaterial = eyeMaterial;
                        break;
                    case "Eyebrows":
                        outfitBrows = layer;
                        layer.sharedMaterial = browMaterial;
                        break;
                    default:
                        outfitBody = layer;
                        layer.name = "Fitted base body";
                        if (uncoveredBody == null)
                            uncoveredBody = source.sharedMesh;
                        layer.sharedMesh = uncoveredBody;
                        layer.sharedMaterial = skinMaterial;
                        break;
                }
                layer.gameObject.SetActive(true);
            }
        }

        private SkinnedMeshRenderer BindBodyLayer(SkinnedMeshRenderer source, Dictionary<string, Transform> outfitBones)
        {
            if (source.rootBone == null || !outfitBones.TryGetValue(source.rootBone.name, out var root))
                return null;

            var sourceBones = source.bones;
            var bones = new Transform[sourceBones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!outfitBones.TryGetValue(sourceBones[i].name, out bones[i]))
                    return null;

            // The two packs use the same bone names and bind pose.
            var bodyPart = new GameObject(source.name);
            bodyPart.SetActive(false);
            bodyPart.transform.SetParent(transform, false);
            bodyPart.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
            bodyPart.transform.localScale = source.transform.localScale;
            var layer = bodyPart.AddComponent<SkinnedMeshRenderer>();
            layer.sharedMesh = source.sharedMesh;
            layer.rootBone = root;
            layer.bones = bones;
            layer.localBounds = source.localBounds;
            layer.quality = source.quality;
            return layer;
        }

        public void SetHeadwear(bool show)
        {
            if (!HasOutfit)
                return;

            wearingHeadwear = show && headwear != null;
            bool hideFace = wearingHeadwear && outfitFamily != "Ranger";
            if (headwear != null)
                headwear.enabled = wearingHeadwear;
            if (outfitBody != null && uncoveredBody != null)
                outfitBody.sharedMesh = hideFace && helmetBody != null ? helmetBody : uncoveredBody;
            if (outfitEyes != null)
                outfitEyes.enabled = !hideFace;
            if (outfitBrows != null)
                outfitBrows.enabled = !hideFace;
            if (currentHair != null)
                currentHair.SetActive(!wearingHeadwear);
        }
    }
}
