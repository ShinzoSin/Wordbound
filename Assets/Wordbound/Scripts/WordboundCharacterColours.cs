using UnityEngine;

namespace Wordbound
{
    internal sealed partial class WordboundTravellerModel
    {
        private string outfitFamily;
        private string currentHairStyle;
        private GameObject currentHair;
        private Material hairAtlasOne, hairAtlasTwo, dyeMaterial;
        private RenderTexture dyedOutfit;

        public void SetSkinColour(bool light)
        {
            Texture2D tone = OutfitTexture($"T_Regular_{body}_{(light ? "Light" : "Dark")}_BaseColor");
            skinMaterial.mainTexture = tone;
        }

        public void SetPhysique(int physique)
        {
            // Width/depth use measured chest proportions and height uses the source head joint.
            // Scaling the shared visual rig keeps the outfit, head, and accessories aligned.
            transform.localScale = (body, physique) switch
            {
                ("Male", 1) => new Vector3(.77f, .85f, .86f),
                ("Female", 1) => new Vector3(.81f, .86f, .84f),
                ("Male", 2) => new Vector3(1.24f, 1f, 1.28f),
                ("Female", 2) => new Vector3(1.07f, 1f, 1.07f),
                _ => Vector3.one
            };
        }

        public void SetHair(string style, Color colour)
        {
            var hairParent = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            if (hairParent == null)
                return;
            if (currentHairStyle != style)
            {
                if (currentHair != null)
                {
                    currentHair.SetActive(false);
                    Destroy(currentHair);
                }
                currentHairStyle = style;
                if (!string.IsNullOrEmpty(style))
                {
                    var prefab = Resources.Load<GameObject>(OutfitPath + "Hair/" + style);
                    if (prefab != null)
                    {
                        currentHair = Instantiate(prefab, hairParent, false);
                        currentHair.SetActive(!wearingHeadwear);
                        hairAtlasOne ??= MakeOutfitMaterial("Heads/Hair_Colourable_1", .24f);
                        hairAtlasTwo ??= MakeOutfitMaterial("Heads/Hair_Colourable_2", .24f);
                        foreach (var part in currentHair.GetComponentsInChildren<MeshRenderer>())
                            part.sharedMaterial = part.name.EndsWith("2", System.StringComparison.Ordinal)
                                ? hairAtlasTwo : hairAtlasOne;
                    }
                }
            }
            if (hairAtlasOne != null)
            {
                hairAtlasOne.color = colour;
                hairAtlasTwo.color = colour;
            }
            if (browMaterial != null)
            {
                browMaterial.mainTexture = OutfitTexture(body == "Male" ? "Heads/Hair_Colourable_1" : "Heads/Hair_Colourable_2");
                browMaterial.color = colour;
            }
        }

        public void SetOutfitColours(int palette, Color? armour)
        {
            if (!HasOutfit)
                return;

            string variant = palette == 0 ? "" : "_" + (palette + 1);
            var source = OutfitTexture($"T_{outfitFamily}{variant}_BaseColor");
            if (armour == null)
            {
                outfitMaterial.mainTexture = source;
                return;
            }

            var shader = Shader.Find("Hidden/Wordbound/ArmourDye");
            var mask = OutfitTexture($"T_{outfitFamily}_ORM");
            if (shader == null || source == null || mask == null)
            {
                outfitMaterial.mainTexture = source;
                return;
            }
            dyeMaterial ??= new Material(shader);
            if (dyedOutfit == null)
            {
                int resolution = Mathf.Min(2048, Mathf.Max(source.width, source.height));
                dyedOutfit = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Character armour colour",
                    useMipMap = true,
                    autoGenerateMips = true,
                    filterMode = FilterMode.Trilinear
                };
            }

            dyeMaterial.SetTexture("_MetalMask", mask);
            dyeMaterial.SetColor("_ArmourColour", armour.Value);
            var previous = RenderTexture.active;
            Graphics.Blit(source, dyedOutfit, dyeMaterial);
            RenderTexture.active = previous;
            outfitMaterial.mainTexture = dyedOutfit;
        }

        internal void SetOutfitTint(Color tint) => outfitMaterial.color = tint;

        private static Texture2D OutfitTexture(string name) => Resources.Load<Texture2D>(OutfitPath + name);

        private void ReleaseCosmeticMaterials()
        {
            Destroy(hairAtlasOne);
            Destroy(hairAtlasTwo);
            Destroy(dyeMaterial);
            if (dyedOutfit != null)
            {
                dyedOutfit.Release();
                Destroy(dyedOutfit);
            }
        }
    }
}
