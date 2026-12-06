using CartoonFX;
using UnityEngine;
using Interaction = Wordbound.WordBank.Interaction;

namespace Wordbound
{
    internal sealed class WordboundCartoonEffects : ScriptableObject
    {
        public GameObject Fire;
        public GameObject Electricity;
        public GameObject FireHit;
        public GameObject FireExplosion;
        public GameObject ElectricHit;
        public GameObject IceHit;
        public GameObject WaterSplash;
        public GameObject GroundDust;
        public GameObject GroundHit;
        public GameObject LeavesHit;
        public GameObject TeleportFlash;
    }

    public sealed partial class WordboundPrototype
    {
        private WordboundCartoonEffects cartoonEffects;

        private WordboundCartoonEffects CartoonEffects =>
            cartoonEffects ??= Resources.Load<WordboundCartoonEffects>("WordboundCartoonEffects");

        private bool ApplyAnimalLimbBursts(Transform root, GameObject prefab, float extent, string effectName)
        {
            var visual = root.Find("Animal shape") ?? root.Find("Creature");
            if (visual == null || prefab == null)
                return false;

            var tips = new System.Collections.Generic.List<Transform>();
            if (visual.TryGetComponent<WordboundAnimalSketch>(out var animal))
                animal.FindLimbTips(tips);
            foreach (var part in visual.GetComponentsInChildren<Transform>())
                if (part.name == "Limb tip")
                    tips.Add(part);

            // Limbless animals rely on the elemental surface instead of a central flame emitter.
            float scale = Mathf.Clamp(extent * .085f / Mathf.Sqrt(Mathf.Max(1f, tips.Count * .25f)), .035f, .18f);
            for (int i = 0; i < tips.Count; i++)
            {
                var tip = tips[i];
                var effect = PlayCartoonEffect(prefab, tip, tip.position, scale, attached: true, autoPlay: false);
                effect.name = effectName;
                effect.AddComponent<WordboundPawFlame>().Initialise(
                    effect.GetComponentInChildren<ParticleSystem>(), SpellSurfaceHeight, i * .11f / tips.Count);
            }
            return true;
        }

        private GameObject PlayCartoonEffect(GameObject prefab, Transform parent, Vector3 point,
            float scale, bool attached = false, bool autoPlay = true, bool edgeParticles = false,
            float flashIntensity = 0f)
        {
            if (prefab == null)
                return null;

            var anchor = new GameObject(prefab.name + " (spell)");
            anchor.SetActive(false);
            anchor.transform.SetParent(parent, false);
            anchor.transform.SetPositionAndRotation(point, Quaternion.identity);
            var parentScale = parent.lossyScale;
            anchor.transform.localScale = new Vector3(
                scale / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(.001f, Mathf.Abs(parentScale.y)),
                scale / Mathf.Max(.001f, Mathf.Abs(parentScale.z)));
            var effect = Instantiate(prefab, anchor.transform, false);
            if (edgeParticles && effect.TryGetComponent<ParticleSystem>(out var primary))
            {
                foreach (Transform child in effect.transform)
                    child.gameObject.SetActive(false);
                var main = primary.main;
                main.maxParticles = 5;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var emission = primary.emission;
                emission.rateOverTime = 10f;
            }
            if (!autoPlay)
                foreach (var system in effect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = system.main;
                    main.playOnAwake = false;
                    main.simulationSpace = ParticleSystemSimulationSpace.World;
                }
            foreach (var controller in effect.GetComponentsInChildren<CFXR_Effect>(true))
            {
                controller.clearBehavior = CFXR_Effect.ClearBehavior.None;
                if (controller.cameraShake != null)
                    controller.cameraShake.enabled = false;
                if (flashIntensity <= 0f)
                    controller.animatedLights = System.Array.Empty<CFXR_Effect.AnimatedLight>();
                else
                    foreach (var light in controller.animatedLights)
                    {
                        light.intensityStart = flashIntensity;
                        light.intensityDuration = .28f;
                        if (light.light != null)
                            light.light.range = 4f;
                    }
            }
            if (flashIntensity <= 0f)
                foreach (var light in effect.GetComponentsInChildren<Light>(true))
                    light.enabled = false;
            anchor.SetActive(true);
            if (!attached)
                Destroy(anchor, 3f);
            return anchor;
        }

        private float SpellSurfaceHeight(Vector3 point) =>
            storybook && city != null ? city.WalkingSurfaceHeight(point) : GroundedAt(point).y;

        private static bool IsGroundElement(string word) =>
            word is "earth" or "stone" or "clay" or "sand" or "mud";

        private void PlayCartoonImpact(Interaction element, Interaction plant, Vector3 point, float size,
            bool animal)
        {
            var effects = CartoonEffects;
            if (effects == null)
                return;

            var prefab = element?.Word switch
            {
                "fire" or "lava" or "ember" => animal ? effects.FireExplosion ?? effects.FireHit : effects.FireHit,
                "water" => effects.WaterSplash,
                "ice" or "frost" => effects.IceHit,
                string word when IsGroundElement(word) => effects.GroundHit,
                null when plant != null => effects.LeavesHit,
                _ => null
            };
            if (prefab == null)
                return;
            if (prefab == effects.WaterSplash || prefab == effects.GroundHit)
                point.y = SpellSurfaceHeight(point);
            float scale = prefab == effects.FireExplosion
                ? Mathf.Clamp(size * .32f, .16f, .6f) : Mathf.Clamp(size * .65f, .28f, 1.3f);
            PlayCartoonEffect(prefab, world, point, scale);
        }
    }
}
