using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Interaction = Wordbound.WordBank.Interaction;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private readonly Dictionary<Transform, Coroutine> plantLaunches = new Dictionary<Transform, Coroutine>();

        private IEnumerator GrowPlantPath(Interaction plant, Interaction element, Vector3 destination,
            Vector3 direction, Transform lockedTarget, float size, Interaction[] impacts,
            bool flames, bool lightning, bool teleport)
        {
            bool tree = MedievalCity.IsWoodlandTree(plant.Word);
            Vector3 start = player.position;
            float distance = FlatDistance(start, destination);
            float spacing = tree ? 4f : 1.15f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(distance / spacing), 1, 14);
            float interval = Mathf.Clamp(distance / steps / 15f, .06f, .22f);
            for (int step = 1; step < steps; step++)
            {
                yield return new WaitForSeconds(interval);
                Vector3 ground = Bound(Vector3.Lerp(start, destination, step / (float)steps));
                StartCoroutine(SproutPlant(plant, ground, tree, size, element, flames, lightning));
            }

            yield return new WaitForSeconds(interval);
            Transform victim = lockedTarget;
            if (!IsSpellTargetActive(victim))
                victim = FindSpellTargetNear(destination, .85f);
            if (victim != null)
                destination = victim.position;
            StartCoroutine(SproutPlant(plant, destination, tree, size, element, flames, lightning));

            yield return new WaitForSeconds(.18f);
            if (IsSpellTargetActive(victim) && FlatDistance(victim.position, destination) <= 1f)
            {
                if (tree)
                {
                    if (plantLaunches.TryGetValue(victim, out var previous))
                        StopCoroutine(previous);
                    plantLaunches[victim] = StartCoroutine(LaunchFromTree(victim, direction));
                }
                if (lightning)
                    EmitLightning(destination + Vector3.up * 5f, victim.position);
                HitSpellTarget(victim, new Projectile { damage = 20, direction = direction, impacts = impacts, element = element, radius = size },
                    destination, plant);
            }
            if (teleport)
            {
                TeleportPlayer(destination);
            }
        }

        private IEnumerator SproutPlant(Interaction plant, Vector3 ground, bool tree, float size,
            Interaction element, bool flames, bool lightning)
        {
            ground = GroundedAt(ground);
            var body = WordVisual(plant, ground, size);
            body.Rotate(Vector3.up, Random.Range(0f, 360f), Space.World);
            var renderers = body.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);

            float multiplier = 1f;
            if (tree)
                multiplier = 7f * Mathf.Clamp(size, .65f, 1.6f) / Mathf.Max(.01f, bounds.size.y);
            else if (plant.Word == "mushroom")
                multiplier = .18f * size / Mathf.Max(.01f, bounds.size.y);
            Vector3 fullScale = body.localScale * multiplier;
            float groundOffset = (body.position.y - bounds.min.y) * multiplier;
            body.localScale = fullScale;
            ApplyElementalVisual(body, element, flames, lightning);
            float duration = tree ? .65f : .28f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float growth = Mathf.Lerp(.02f, 1f, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                body.localScale = fullScale * growth;
                body.position = ground + Vector3.up * (groundOffset * growth);
                yield return null;
            }
            body.localScale = fullScale;
            body.position = ground + Vector3.up * groundOffset;
            pieces.Add(new LoosePiece { body = body, life = tree ? 4f : 2.5f });
        }

        private void ShowVineEntanglement(Transform victim, Interaction vine)
        {
            var previous = victim.Find("Entangling vines");
            if (previous != null)
                Destroy(previous.gameObject);

            var wrap = new GameObject("Entangling vines").transform;
            wrap.SetParent(victim, false);
            const int segments = 10;
            for (int i = 0; i < segments; i++)
            {
                float angle = 4f * Mathf.PI * i / segments;
                var offset = new Vector3(Mathf.Cos(angle) * .43f,
                    Mathf.Lerp(-.8f, .44f, i / (float)(segments - 1)), Mathf.Sin(angle) * .43f);
                var strand = WordVisual(vine, victim.position, .36f);
                strand.SetParent(wrap, false);
                strand.localPosition = offset;
                strand.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 74f);
            }
            Destroy(wrap.gameObject, vine.Strength);
        }

        private IEnumerator LaunchFromTree(Transform victim, Vector3 direction)
        {
            const float duration = .85f;
            float initialHeight = victim.position.y;
            float landingOffset = city?.FindWildAnimal(victim) != null ? 0f : 1f;
            for (float elapsed = 0; elapsed < duration && IsSpellTargetActive(victim); elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                var position = Bound(victim.position + direction * (2.6f * Time.deltaTime));
                position.y = Mathf.Lerp(initialHeight, GroundedAt(position, landingOffset).y, t) + 10f * t * (1f - t);
                victim.position = position;
                yield return null;
            }
            plantLaunches.Remove(victim);
            if (IsSpellTargetActive(victim))
            {
                var position = victim.position;
                position = GroundedAt(position, landingOffset);
                victim.position = position;
            }
        }
    }
}
