using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Interaction = Wordbound.WordBank.Interaction;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private enum ElementSurface { Liquid = 1, Fire, Electric, Cloud, Crystal, Metal, Mineral }

        private readonly Dictionary<string, Material> elementalMaterials = new Dictionary<string, Material>();
        private Material flameParticleMaterial;

        private static ElementSurface SurfaceFor(string word)
        {
            switch (word)
            {
                case "water": case "mud": return ElementSurface.Liquid;
                case "fire": case "ember": case "lava": return ElementSurface.Fire;
                case "lightning": case "plasma": return ElementSurface.Electric;
                case "air": case "steam": case "smoke": case "dust": case "ash": return ElementSurface.Cloud;
                case "crystal": case "frost": case "glass": case "ice": case "quartz": return ElementSurface.Crystal;
                case "copper": case "gold": case "iron": case "metal": case "silver": return ElementSurface.Metal;
                default: return ElementSurface.Mineral;
            }
        }

        private Material ElementalMaterial(Interaction element)
        {
            if (elementalMaterials.TryGetValue(element.Word, out var material))
                return material;
            var shader = Resources.Load<Shader>("WordboundElementalSurface");
            if (shader == null)
                return null;

            ElementSurface surface = SurfaceFor(element.Word);
            Color colour = ThemeColour(element);
            switch (element.Word)
            {
                case "water": colour = new Color(.06f, .66f, .83f); break;
                case "mud": colour = new Color(.38f, .24f, .13f); break;
                case "lightning": colour = new Color(.31f, .61f, 1); break;
                case "plasma": colour = new Color(.78f, .21f, 1); break;
                case "air": case "steam": colour = new Color(.68f, .81f, .88f); break;
                case "glass": case "crystal": case "quartz": colour = new Color(.65f, .86f, .93f); break;
                case "earth": case "clay": colour = new Color(.53f, .3f, .18f); break;
                case "stone": colour = new Color(.49f, .47f, .43f); break;
                case "sand": colour = new Color(.79f, .61f, .35f); break;
                case "salt": colour = new Color(.83f, .84f, .78f); break;
                case "sulphur": colour = new Color(.87f, .73f, .15f); break;
            }

            material = new Material(shader) { name = "Elemental " + element.Word };
            material.SetFloat("_Mode", (float)surface);
            material.SetColor("_ElementColour", colour);
            if (surface == ElementSurface.Liquid || surface == ElementSurface.Cloud || surface == ElementSurface.Crystal)
            {
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }
            elementalMaterials.Add(element.Word, material);
            return material;
        }

        private void ApplyElementalVisual(Transform root, Interaction element, bool flames, bool sparks)
        {
            if (element == null)
                return;
            var elementalMaterial = ElementalMaterial(element);
            if (elementalMaterial == null)
                return;

            var renderers = root.GetComponentsInChildren<Renderer>();
            var settings = new MaterialPropertyBlock();
            Renderer emitter = null;
            float largest = 0;
            foreach (var renderer in renderers)
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
                    continue;
                var slots = renderer.sharedMaterials;
                if (slots.Length == 0)
                    continue;
                renderer.GetPropertyBlock(settings);
                var original = slots[0];
                if (original != null && original.shader.name == "Wordbound/Animal Sketch")
                {
                    var texture = settings.GetTexture("_BaseMap") ?? original.GetTexture("_BaseMap");
                    if (texture != null)
                    {
                        settings.SetTexture("_Mask", texture);
                        settings.SetFloat("_Masked", 1);
                    }
                }
                float extent = renderer.bounds.size.magnitude;
                settings.SetFloat("_PatternScale", 1 / Mathf.Max(.17f, extent));
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (source != null && source.IsKeywordEnabled("_ALPHATEST_ON") && source.mainTexture != null)
                    {
                        // Keep the foliage cutout when elemental magic replaces the material.
                        settings.SetTexture("_Mask", source.mainTexture);
                        settings.SetFloat("_Masked", 1);
                        renderer.SetPropertyBlock(settings, i);
                        settings.SetFloat("_Masked", 0);
                    }
                    slots[i] = elementalMaterial;
                }
                renderer.sharedMaterials = slots;
                renderer.SetPropertyBlock(settings);
                if (extent > largest)
                {
                    largest = extent;
                    emitter = renderer;
                }
            }

            if (emitter == null)
                return;
            var effects = CartoonEffects;
            bool usesSwordEdges = (flames || sparks) &&
                AddSwordEdgeEffects(root, flames ? effects?.Fire : null, sparks ? effects?.Electricity : null);
            var anchor = emitter.transform;
            while (anchor != root && anchor.parent != root)
                anchor = anchor.parent;
            float scale = Mathf.Clamp(largest * .42f, .14f, 1.25f);
            if (flames && !usesSwordEdges && !ApplyAnimalLimbBursts(root, effects?.FireHit, largest, "Limb ember burst") &&
                PlayCartoonEffect(effects?.Fire, anchor, emitter.bounds.center, scale, attached: true) == null)
                AddElementParticles(root, emitter, largest, true);
            if (sparks && !usesSwordEdges && !ApplyAnimalLimbBursts(root, effects?.ElectricHit, largest, "Limb lightning burst") &&
                PlayCartoonEffect(effects?.Electricity, anchor, emitter.bounds.center, scale, attached: true) == null)
                AddElementParticles(root, emitter, largest, false);
            if (element.Word == "water")
                ApplyAnimalLimbBursts(root, effects?.WaterSplash, largest, "Limb water splash");
            else if (IsGroundElement(element.Word))
                ApplyAnimalLimbBursts(root, effects?.GroundDust ?? effects?.GroundHit, largest, "Limb dust puff");
        }

        private Material LightningParticleMaterial()
        {
            if (lightningParticleMaterial != null)
                return lightningParticleMaterial;
            var shader = Resources.Load<Shader>("WordboundLightningParticle");
            if (shader != null)
                lightningParticleMaterial = new Material(shader);
            return lightningParticleMaterial;
        }

        private void AddElementParticles(Transform root, Renderer source, float extent, bool flames)
        {
            if (flames && flameParticleMaterial == null)
            {
                var shader = Resources.Load<Shader>("WordboundFlameParticle");
                if (shader != null)
                    flameParticleMaterial = new Material(shader);
            }
            var material = flames ? flameParticleMaterial : LightningParticleMaterial();
            if (material == null)
                return;

            var effect = new GameObject(flames ? "Surface flames" : "Surface sparks");
            effect.transform.SetParent(root, false);
            effect.transform.position = source.bounds.center;
            var particles = effect.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = flames ? 60 : 28;
            main.startLifetime = flames ? new ParticleSystem.MinMaxCurve(.19f, .39f)
                : new ParticleSystem.MinMaxCurve(.08f, .21f);
            main.startSpeed = flames ? new ParticleSystem.MinMaxCurve(.07f, .24f)
                : new ParticleSystem.MinMaxCurve(.9f, 2.4f);
            float size = Mathf.Clamp(extent, .14f, 2.4f);
            main.startSize = flames ? new ParticleSystem.MinMaxCurve(size*.12f, size*.27f)
                : new ParticleSystem.MinMaxCurve(size*.022f, size*.05f);
            main.startColor = flames
                ? new ParticleSystem.MinMaxGradient(new Color(1,.24f,.03f), new Color(1,.64f,.11f))
                : new ParticleSystem.MinMaxGradient(new Color(.36f,.66f,1), new Color(.87f,.96f,1));
            main.gravityModifier = flames ? -.65f : .18f;

            var shape = particles.shape;
            shape.useMeshColors = false;
            if (source is SkinnedMeshRenderer skin && skin.sharedMesh != null && skin.sharedMesh.isReadable)
            {
                shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
                shape.skinnedMeshRenderer = skin;
            }
            else if (source is MeshRenderer meshRenderer && meshRenderer.TryGetComponent<MeshFilter>(out var filter)
                && filter.sharedMesh != null && filter.sharedMesh.isReadable
                && !(meshRenderer.TryGetComponent<WordboundNounSketch>(out _)))
            {
                shape.shapeType = ParticleSystemShapeType.MeshRenderer;
                shape.meshRenderer = meshRenderer;
            }
            else
            {
                shape.shapeType = ParticleSystemShapeType.BoxShell;
                Vector3 bounds = source.bounds.size;
                Vector3 scale = effect.transform.lossyScale;
                shape.scale = new Vector3(bounds.x / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                    bounds.y / Mathf.Max(.001f, Mathf.Abs(scale.y)),
                    bounds.z / Mathf.Max(.001f, Mathf.Abs(scale.z)));
            }

            var emission = particles.emission;
            emission.rateOverTime = flames ? Mathf.Lerp(22, 100, size / 2.4f) : 35;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)(flames ? 9 : 7)) });
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.86f, 0), new GradientAlphaKey(.72f, .4f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = flames ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2.4f;
            renderer.velocityScale = .1f;
            renderer.maxParticleSize = .21f;
            particles.Play();
        }
    }
}
