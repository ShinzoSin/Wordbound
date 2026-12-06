using System.Collections.Generic;
using UnityEngine;
using Interaction = Wordbound.WordBank.Interaction;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private sealed class TeleportArrival
        {
            public bool resolved;
        }

        private sealed class SummonedCreature
        {
            public Transform body;
            public Transform appearance;
            public float sole;
            public Interaction element;
            public Interaction[] impacts;
            public double expiresAt;
            public double nextAttackAt;
            public Transform lockedTarget;
        }

        private readonly List<SummonedCreature> summons = new List<SummonedCreature>();

        private bool TeleportPlayer(Vector3 point)
        {
            var departure = player.position;
            point.y = storybook ? GroundedAt(point, 1).y : SpawnPosition.y;
            if (city != null)
            {
                city.EnsureNearby(point);
                Physics.SyncTransforms();
                float radius = laneController.radius * player.lossyScale.x;
                float halfHeight = laneController.height * player.lossyScale.y * .5f;
                float segment = halfHeight - radius;
                foreach (var collider in Physics.OverlapCapsule(point - Vector3.up * segment,
                             point + Vector3.up * segment, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (collider.transform != player && !collider.transform.IsChildOf(player))
                        return false;
                }
            }
            player.position = Bound(point);
            jumpVelocity = 0;
            var flash = CartoonEffects?.TeleportFlash;
            PlayCartoonEffect(flash, world, departure + Vector3.up * .45f, .45f, flashIntensity: 3f);
            PlayCartoonEffect(flash, world, player.position + Vector3.up * .45f, .65f, flashIntensity: 6f);
            return true;
        }

        private void SwapWithSummon(SummonedCreature ally)
        {
            var departure = player.position;
            if (!TeleportPlayer(ally.body.position))
                return;
            departure = GroundedAt(departure);
            ally.body.position = Bound(departure);
        }

        private void StrikeLightning(Vector3 origin, Vector3 destination, Vector3 direction, Interaction[] impacts, Transform lockedTarget)
        {
            Transform victim = lockedTarget;
            if (!IsSpellTargetActive(victim))
                victim = FindSpellTargetNear(destination, .9f);
            bool hit = IsSpellTargetActive(victim) && FlatDistance(destination, victim.position) <= .9f;
            if (hit)
                destination = SpellTargetPoint(victim);
            else
                destination = GroundedAt(destination, .05f);
            EmitLightning(origin, destination);
            if (hit)
                HitSpellTarget(victim, new Projectile { direction = direction, damage = 20, impacts = impacts }, destination);
        }

        private Material lightningParticleMaterial;

        private void EmitLightning(Vector3 origin, Vector3 destination)
        {
            PlayCartoonEffect(CartoonEffects?.ElectricHit, world, destination, .65f);
            var material = LightningParticleMaterial();
            if (material == null)
                return;

            var effect = new GameObject("Lightning particles");
            effect.transform.SetParent(world, false);
            effect.transform.position = origin;
            var particles = effect.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = .5f;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4096;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .25f), new GradientAlphaKey(0, 1) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.maxParticleSize = .15f;
            renderer.sharedMaterial = material;
            particles.Play();

            Vector3 delta = destination - origin;
            Vector3 axis = delta.normalized;
            Vector3 sideways = Vector3.Cross(axis, Vector3.up);
            if (sideways.sqrMagnitude < .05f)
                sideways = Vector3.right;
            sideways.Normalize();
            Vector3 normal = Vector3.Cross(axis, sideways);
            float phase = UnityEngine.Random.Range(0f, 6.28f);
            int knots = Mathf.Clamp(Mathf.CeilToInt(delta.magnitude * 1.7f), 4, 38);
            var core = new Color(.82f, .95f, 1);
            var blue = new Color(.26f, .58f, 1, .68f);
            Vector3 previous = origin;
            for (int i = 1; i <= knots; i++)
            {
                float t = i / (float)knots;
                float spread = Mathf.Sin(t * Mathf.PI) * Mathf.Min(.43f, delta.magnitude * .12f);
                Vector3 jitter = (sideways * Mathf.Sin(i * 4.7f + phase) + normal * Mathf.Cos(i * 2.3f)) * spread;
                Vector3 next = i == knots ? destination : origin + delta * t + jitter;
                EmitParticlePath(particles, previous, next, .12f, .058f, .15f, core);
                EmitParticlePath(particles, previous, next, .32f, .15f, .21f, blue);
                if (i % 4 == 0 && i < knots)
                {
                    Vector3 fork = next + axis * .46f + sideways * (Mathf.Sin(i + phase) * .75f);
                    EmitParticlePath(particles, next, fork, .1f, .05f, .14f, blue);
                }
                previous = next;
            }

            EmitParticle(particles, destination, Vector3.zero, .62f, .12f, core);
            for (int i = 0; i < 28; i++)
            {
                Vector3 velocity = UnityEngine.Random.insideUnitSphere * 4 + Vector3.up * 1.2f;
                EmitParticle(particles, destination, velocity, UnityEngine.Random.Range(.035f, .10f),
                    UnityEngine.Random.Range(.19f, .44f), i % 3 == 0 ? core : blue);
            }
        }

        private static void EmitParticlePath(ParticleSystem particles, Vector3 start, Vector3 end, float size,
            float spacing, float life, Color colour)
        {
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / spacing));
            for (int i = 0; i <= count; i++)
                EmitParticle(particles, Vector3.Lerp(start, end, i / (float)count), Vector3.zero, size, life, colour);
        }

        private static void EmitParticle(ParticleSystem particles, Vector3 point, Vector3 velocity,
            float size, float life, Color colour)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = point,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = colour
            }, 1);
        }

        private SummonedCreature SummonCreature(Interaction element, Vector3 position,
            Vector3 direction, Interaction[] impacts)
        {
            const string species = "familiar";
            string name = (element == null ? "" : WordBank.Display(element.Word) + " ") + WordBank.Display(species);
            var root = new GameObject(name).transform;
            root.SetParent(world, false);
            position = GroundedAt(position);
            root.position = position;
            root.rotation = Quaternion.LookRotation(direction);

            var appearance = new GameObject("Creature").transform;
            appearance.SetParent(root, false);
            BuildPrimitiveCreature(appearance, species, element);
            float sole = MeasureAnimalSole(appearance);
            SeatSummonedAnimal(appearance, sole);

            var ally = new SummonedCreature
            {
                body = root, appearance = appearance, sole = sole, element = element, impacts = impacts,
                expiresAt = Now + 9, nextAttackAt = Now + .35
            };
            summons.Add(ally);
            return ally;
        }

        private Transform CreateAnimalProjectile(Interaction animal, Interaction element, Vector3 origin,
            Vector3 direction, float size, out WordboundAnimalSketch animalSketch, out Transform appearance)
        {
            string name = (element == null ? "" : WordBank.Display(element.Word) + " ") + WordBank.Display(animal.Word);
            var body = new GameObject(name).transform;
            body.SetParent(world, false);
            body.position = origin;
            body.rotation = Quaternion.LookRotation(direction);
            appearance = new GameObject("Animal shape").transform;
            appearance.SetParent(body, false);
            float visualSize = size * AnimalVisualScale(animal.Word);
            appearance.localScale = Vector3.one * visualSize;
            appearance.localPosition = Vector3.down * (.56f * visualSize);
            // The imported bear asset has a boar silhouette. Use the 3D bear fallback.
            if (animal.Word == "bear")
            {
                animalSketch = null;
                BuildPrimitiveCreature(appearance, animal.Word, element);
                return body;
            }

            animalSketch = appearance.gameObject.AddComponent<WordboundAnimalSketch>();
            if (animalSketch.Initialise(animal.Word, element == null ? Color.white : ThemeColour(element)))
                return body;

            Destroy(animalSketch);
            animalSketch = null;
            BuildPrimitiveCreature(appearance, animal.Word, element);
            return body;
        }

        private static float MeasureAnimalSole(Transform visual)
        {
            float sole = float.PositiveInfinity;
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (renderer.TryGetComponent<MeshFilter>(out var filter) &&
                    filter.sharedMesh != null && filter.sharedMesh.isReadable)
                {
                    var toVisual = visual.worldToLocalMatrix * renderer.localToWorldMatrix;
                    foreach (var vertex in filter.sharedMesh.vertices)
                        sole = Mathf.Min(sole, toVisual.MultiplyPoint3x4(vertex).y);
                }
                else
                {
                    var bottom = renderer.bounds.center;
                    bottom.y = renderer.bounds.min.y;
                    sole = Mathf.Min(sole, visual.InverseTransformPoint(bottom).y);
                }
            }
            return float.IsPositiveInfinity(sole) ? 0f : sole;
        }

        private void SeatSummonedAnimal(Transform visual, float sole)
        {
            Vector3 position = visual.position;
            float surface = storybook && city != null ? city.WalkingSurfaceHeight(position) : GroundedAt(position).y;
            position.y = surface + .008f - visual.TransformVector(Vector3.up * sole).y;
            visual.position = position;
        }

        private static float AnimalVisualScale(string animal)
        {
            switch (animal)
            {
                case "ant": case "bee": return .23f;
                case "moth": case "spider": case "scorpion": return .32f;
                case "frog": case "crab": return .40f;
                case "bat": case "rabbit": return .53f;
                case "owl": case "raven": case "turtle": return .64f;
                case "fox": case "hawk": case "snake": case "octopus": return .78f;
                default: return 1;
            }
        }

        private void BuildPrimitiveCreature(Transform appearance, string species, Interaction element)
        {
            bool bear = species == "bear";
            Color naturalColour = bear ? new Color(.38f, .24f, .15f) : new Color(.69f, .63f, .83f);
            Color colour = element == null ? naturalColour : ThemeColour(element);
            Color accent = element?.Word == "fire" ? new Color(1, .77f, .23f) :
                element?.Word == "water" ? new Color(.62f, .93f, 1) : colour * .67f;

            bool wings = species == "bat" || species == "bee" || species == "eagle" || species == "hawk" ||
                species == "moth" || species == "owl" || species == "raven";
            bool longBody = species == "snake" || species == "shark" || species == "scorpion";
            bool manyLegs = species == "ant" || species == "crab" || species == "octopus" ||
                species == "scorpion" || species == "spider";
            float height = wings ? .98f : .63f;
            float length = longBody ? 1.4f : .86f;
            float width = species == "bear" || species == "boar" || species == "turtle" ? .73f : .52f;
            Vector3 torso = Vector3.up * height;
            CreaturePart(appearance, PrimitiveType.Sphere, torso, new Vector3(width, bear ? .64f : .49f, length), colour);
            Vector3 head = torso + new Vector3(0, .11f, length * .48f);
            CreaturePart(appearance, PrimitiveType.Sphere, head, new Vector3(width * .68f, .34f, .38f),
                bear ? colour : accent);
            if (bear)
            {
                Color muzzle = element == null ? new Color(.54f, .36f, .23f) : colour;
                CreaturePart(appearance, PrimitiveType.Sphere, head + new Vector3(0, -.055f, .17f),
                    new Vector3(.26f, .19f, .24f), muzzle);
                CreaturePart(appearance, PrimitiveType.Sphere, head + new Vector3(0, -.028f, .275f),
                    new Vector3(.11f, .07f, .055f), accent * .4f);
                for (int side = -1; side <= 1; side += 2)
                {
                    CreaturePart(appearance, PrimitiveType.Sphere, head + new Vector3(side * .17f, .15f, .015f),
                        new Vector3(.16f, .16f, .10f), colour);
                    CreaturePart(appearance, PrimitiveType.Sphere, head + new Vector3(side * .12f, .025f, .16f),
                        Vector3.one * .042f, accent * .35f);
                }
            }

            if (wings)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var wing = CreaturePart(appearance, PrimitiveType.Sphere,
                        torso + new Vector3(side * .45f, .04f, -.07f), new Vector3(.85f, .10f, .43f), accent);
                    wing.localRotation = Quaternion.Euler(0, side * 20, side * 15);
                    AddLimbTip(wing, Vector3.right * (side * .5f));
                }
            }
            else if (species != "snake" && species != "shark")
            {
                int pairs = manyLegs ? 4 : 2;
                for (int pair = 0; pair < pairs; pair++)
                {
                    float z = Mathf.Lerp(-.33f, .32f, pair / (float)(pairs - 1));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var leg = CreaturePart(appearance, PrimitiveType.Capsule,
                            new Vector3(side * (manyLegs ? .34f : .2f), .31f, z),
                            bear ? new Vector3(.21f, .25f, .23f) : new Vector3(.15f, .27f, .15f),
                            bear ? colour : accent);
                        leg.localRotation = Quaternion.Euler(0, 0, side * (manyLegs ? 42 : 10));
                        AddLimbTip(leg, Vector3.down);
                    }
                }
            }

            if (species == "rabbit" || species == "fox" || species == "wolf" ||
                species == "horse" || species == "lion" || species == "tiger")
            {
                for (int side = -1; side <= 1; side += 2)
                    CreaturePart(appearance, PrimitiveType.Capsule,
                        torso + new Vector3(side * .12f, .32f, length * .48f),
                        new Vector3(.11f, species == "rabbit" ? .26f : .15f, .10f), accent);
            }
            if (species == "shark" || species == "turtle" || species == "scorpion")
                CreaturePart(appearance, PrimitiveType.Sphere, torso + new Vector3(0, .23f, -.16f),
                    new Vector3(width * .75f, .38f, .48f), accent);
            if (species == "fox" || species == "wolf" || species == "tiger" || species == "lion" ||
                species == "horse" || species == "scorpion")
            {
                var tail = CreaturePart(appearance, PrimitiveType.Capsule,
                    torso + new Vector3(0, .12f, -length * .68f),
                    new Vector3(species == "fox" ? .21f : .10f, .33f, .13f), accent);
                tail.localRotation = Quaternion.Euler(species == "scorpion" ? -33 : -65, 0, 0);
            }
            if (species == "lion")
                CreaturePart(appearance, PrimitiveType.Sphere, torso + Vector3.forward * .33f,
                    new Vector3(.74f, .66f, .42f), accent);
            if (species == "shark")
            {
                CreaturePart(appearance, PrimitiveType.Cube, torso + new Vector3(0, .32f, -.06f),
                    new Vector3(.09f, .46f, .24f), accent).localRotation = Quaternion.Euler(-27, 0, 0);
                CreaturePart(appearance, PrimitiveType.Sphere, torso + new Vector3(0, .07f, -.70f),
                    new Vector3(.09f, .57f, .34f), accent);
            }
            if (species == "boar" || species == "crab" || species == "owl")
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float spread = species == "crab" ? .35f : .12f;
                    float lift = species == "owl" ? .19f : .07f;
                    float widthScale = species == "crab" ? .35f : .13f;
                    CreaturePart(appearance, PrimitiveType.Sphere,
                        torso + new Vector3(side * spread, lift, length * .69f),
                        new Vector3(widthScale, .17f, .22f), accent);
                }
            }
            if (element != null)
            {
                bool fire = element.Word == "fire";
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * 2 / 5;
                    CreaturePart(appearance, fire ? PrimitiveType.Capsule : PrimitiveType.Sphere,
                        torso + new Vector3(Mathf.Cos(angle) * .33f, fire ? .30f : .16f, Mathf.Sin(angle) * .43f),
                        new Vector3(.11f, fire ? .20f : .14f, .11f), accent);
                }
            }
        }

        private static void AddLimbTip(Transform limb, Vector3 local)
        {
            var tip = new GameObject("Limb tip").transform;
            tip.SetParent(limb, false);
            tip.localPosition = local;
        }

        private Transform CreaturePart(Transform parent, PrimitiveType shape, Vector3 local, Vector3 scale, Color colour)
        {
            var part = Block("Summon part", shape, parent.position, scale, colour);
            part.SetParent(parent, false);
            part.localPosition = local;
            return part;
        }

        private void TickSummons()
        {
            for (int i = summons.Count - 1; i >= 0; i--)
            {
                var ally = summons[i];
                if (ally.expiresAt <= Now)
                {
                    Destroy(ally.body.gameObject);
                    summons.RemoveAt(i);
                    continue;
                }

                Transform prey = ally.lockedTarget != null ? ally.lockedTarget : target;
                Vector3 delta = prey.position - ally.body.position;
                delta.y = 0;
                bool active = IsSpellTargetActive(prey);
                bool running = active && delta.sqrMagnitude > 1.44f;
                if (active && delta.sqrMagnitude > .01f)
                    ally.body.rotation = Quaternion.LookRotation(delta);
                if (!active)
                    continue;

                if (running)
                    ally.body.position = GroundedAt(ally.body.position + delta.normalized * Mathf.Min(2.6f * Time.deltaTime, delta.magnitude));
                else if (Now >= ally.nextAttackAt)
                {
                    ally.nextAttackAt = Now + 1.2;
                    var bite = new Projectile { direction = ally.body.forward, damage = 8, impacts = ally.impacts, element = ally.element, animal = true };
                    HitSpellTarget(prey, bite, prey.position);
                }
                SeatSummonedAnimal(ally.appearance, ally.sole);
            }
        }
    }
}
