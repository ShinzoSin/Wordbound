using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Action = Wordbound.WordBank.ActionKind;
using Interaction = Wordbound.WordBank.Interaction;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private void Fire(IEnumerable<string> words, Vector3 direction, Vector3 aim, Transform lockedTarget)
        {
            var entries = words.Select(word => bank.Interactions[word]).ToArray();
            if (entries.Any(entry => entry.Action == Action.Duplicate))
            {
                var baseSpell = entries.Where(entry => entry.Action != Action.Duplicate).ToArray();
                if (baseSpell.Length > 0)
                    entries = baseSpell;
                StartCoroutine(RepeatSpell(entries, direction, aim, lockedTarget));
            }
            FireOnce(entries, direction, aim, lockedTarget);
        }

        private IEnumerator RepeatSpell(Interaction[] entries, Vector3 direction, Vector3 aim, Transform lockedTarget)
        {
            yield return new WaitForSecondsRealtime(.18f);
            FireOnce(entries, direction, aim, lockedTarget);
        }

        private void FireOnce(Interaction[] entries, Vector3 direction, Vector3 aim, Transform lockedTarget)
        {
            if (IsSpellTargetActive(lockedTarget))
            {
                aim = SpellTargetPoint(lockedTarget);
                Vector3 towards = Vector3.ProjectOnPlane(aim - player.position, Vector3.up);
                if (towards.sqrMagnitude > .001f)
                    direction = towards.normalized;
            }
            var animal = entries.LastOrDefault(entry => bank.Group(entry.Word) == "Animals");
            bool animalSpell = animal != null;
            var plant = entries.LastOrDefault(entry => bank.Group(entry.Word) == "Plants and fungi");
            bool plantSpell = plant != null && !animalSpell;
            bool animalRain = animalSpell && entries.Any(entry => entry.Word == "rain");
            var emission = new Projectile { direction = direction, speed = 14, damage = 20 };
            Vector3 origin = player.position + direction * .65f;
            Vector3 destination = Bound(player.position + direction * 4);
            bool teleport = entries.Any(entry => entry.Action == Action.Teleport);
            bool lightning = entries.Any(entry => entry.Word == "lightning");
            bool flames = entries.Any(entry => SurfaceFor(entry.Word) == ElementSurface.Fire);
            var element = entries.LastOrDefault(entry => entry.Theme == "element");
            bool lightningArc = entries.Any(entry => entry.Word == "arc");
            bool hasForm = entries.Any(entry => entry.Theme != "element" && bank.IsNoun(entry.Word));
            var summon = entries.FirstOrDefault(entry => entry.Action == Action.Summon);
            if (lockedTarget != null || teleport || lightning || summon != null || animalRain)
            {
                destination = Bound(aim);
                destination = GroundedAt(destination, 1);
            }

            float size = 1;
            int copies = 1;
            int animalSwarmCount = 1;
            var moving = new List<Interaction>();
            var impacts = new List<Interaction>();
            foreach (var entry in entries)
            {
                float power = entry.Strength;
                switch (entry.Action)
                {
                    case Action.Form: case Action.Duplicate: break;
                    case Action.Bounce: emission.ricochets += (int)power; break;
                    case Action.Dash: case Action.Shoot: case Action.Launch: case Action.Throw:
                        emission.speed += power;
                        if (entry.Action == Action.Launch || entry.Action == Action.Throw) moving.Add(entry);
                        break;
                    case Action.Teleport: case Action.Summon: break;
                    case Action.Chase: case Action.Follow: case Action.Return: case Action.Orbit:
                    case Action.Hover: case Action.Glide: case Action.Drift: case Action.Dive:
                    case Action.Fall: case Action.Drop: case Action.Fly: case Action.Leap:
                    case Action.Rise: case Action.Roll: case Action.Slide: case Action.Spin: case Action.Swing:
                        moving.Add(entry);
                        if (entry.Action == Action.Hover || entry.Action == Action.Orbit)
                            emission.life += power * .25f;
                        break;
                    case Action.Guard: case Action.Block: case Action.Harden:
                        ward = Mathf.Min(100, ward + power);
                        break;
                    case Action.Deflect: case Action.Reflect:
                        protectedUntil = System.Math.Max(protectedUntil, Now + power);
                        emission.ricochets++;
                        if (entry.Action == Action.Reflect) moving.Add(entry);
                        break;
                    case Action.Heal: case Action.Mend: case Action.Feed:
                        vitality = Mathf.Min(MaxVitality, vitality + (int)power);
                        if (entry.Action == Action.Mend) ward = Mathf.Min(100, ward + power / 2);
                        if (entry.Action == Action.Feed) emission.life += power * .12f;
                        break;
                    case Action.Cleanse: case Action.Quench:
                        burnUntil = 0;
                        ward = Mathf.Min(100, ward + power);
                        if (entry.Action == Action.Cleanse) protectedUntil = System.Math.Max(protectedUntil, Now + power / 2);
                        break;
                    case Action.Darken: case Action.Hide: case Action.Silence:
                        protectedUntil = System.Math.Max(protectedUntil, Now + power);
                        if (entry.Action == Action.Darken) emission.speed -= 2;
                        if (entry.Action == Action.Silence) emission.speed += 2;
                        break;
                    case Action.Illuminate: case Action.Reveal: case Action.Sense: case Action.Signal:
                    case Action.Mark: case Action.Track: case Action.Warn:
                        var wild = city?.FindWildAnimal(lockedTarget);
                        if (wild != null)
                            wild.MarkedUntil = System.Math.Max(wild.MarkedUntil, Now + power);
                        else if (lockedTarget != beekeeper)
                            markedUntil = System.Math.Max(markedUntil, Now + power);
                        if (entry.Action == Action.Track || entry.Action == Action.Sense) moving.Add(entry);
                        if (entry.Action == Action.Warn && wild != null)
                            wild.NextAttack = Mathf.Max(wild.NextAttack, Time.time + power);
                        else if (entry.Action == Action.Warn && lockedTarget != beekeeper)
                            dummyAttackAt = System.Math.Max(dummyAttackAt, Now + power);
                        if (entry.Action == Action.Illuminate || entry.Action == Action.Reveal || entry.Action == Action.Signal)
                            CreateConstruct(entry, destination, entry.Action == Action.Signal ? 3 : 1,
                                Vector3.up + Vector3.one, element: element, flames: flames, sparks: lightning);
                        break;
                    case Action.Expand: case Action.Grow:
                        size += power * .16f;
                        if (entry.Action == Action.Grow) emission.life += 1;
                        break;
                    case Action.Fold: case Action.Shrink:
                        size /= 1 + power * .16f;
                        if (entry.Action == Action.Fold) emission.speed += 3;
                        break;
                    case Action.Echo: case Action.Swarm: case Action.Split:
                        copies += (int)power;
                        if (entry.Action == Action.Echo) emission.ricochets++;
                        if (entry.Action == Action.Swarm)
                        {
                            moving.Add(entry);
                            if (entry.Word == "swarm")
                                animalSwarmCount += (int)power;
                        }
                        break;
                    case Action.Bend: case Action.Unfold:
                        moving.Add(entry);
                        size += power * .08f;
                        break;
                    case Action.Build: case Action.Craft: case Action.Carve: case Action.Forge:
                    case Action.Bloom: case Action.Plant: case Action.Sprout: case Action.Stack:
                    case Action.Stitch: case Action.Weave: case Action.Join: case Action.Merge:
                    case Action.Mould: case Action.Polish: case Action.Shape:
                        if (!plantSpell || entry != plant)
                            ConstructSpell(entry, destination, element, flames, lightning);
                        break;
                    case Action.Trap:
                        if (!animalSpell && (!plantSpell || entry != plant)) CreateConstruct(entry, destination, 3, Vector3.one, interactive: true, lockedTarget: lockedTarget,
                            element: element, flames: flames, sparks: lightning);
                        impacts.Add(entry);
                        break;
                    default:
                        impacts.Add(entry);
                        break;
                }
            }

            if (plantSpell)
            {
                StartCoroutine(GrowPlantPath(plant, element, Bound(aim), direction, lockedTarget,
                    Mathf.Clamp(size, .35f, 2.5f), impacts.ToArray(), flames, lightning, teleport));
                return;
            }

            if (summon != null && !animalSpell)
            {
                var ally = SummonCreature(element, destination, direction, impacts.Where(entry => entry.Word != "lightning").ToArray());
                ApplyElementalVisual(ally.body, element, flames, lightning);
                ally.lockedTarget = lockedTarget;
                if (teleport)
                    SwapWithSummon(ally);
            }

            if (lightning && !animalSpell && (lightningArc || !hasForm || summon != null))
            {
                StrikeLightning(lightningArc ? player.position + direction * .35f : destination + Vector3.up * 8,
                    destination, direction, impacts.ToArray(), lockedTarget);
                if (teleport && summon == null)
                    TeleportPlayer(destination);
                return;
            }
            if (summon != null && !animalSpell)
                return;
            if (teleport && entries.Length == 1)
            {
                var ally = summons.FirstOrDefault(candidate => FlatDistance(candidate.body.position, destination) <= 1.25f);
                if (ally != null)
                    SwapWithSummon(ally);
                else
                    TeleportPlayer(destination);
                return;
            }

            var arrival = teleport ? new TeleportArrival() : null;
            var forms = entries.Where(entry => entry.Action == Action.Form).ToArray();
            var primary = forms.FirstOrDefault()
                ?? entries.LastOrDefault(entry => bank.IsNoun(entry.Word) && entry.Theme != "element")
                ?? entries.LastOrDefault(entry => bank.IsNoun(entry.Word))
                ?? entries[0];
            copies = Mathf.Min(13, animalSpell ? animalSwarmCount : copies);
            var impactEffects = impacts.ToArray();
            var movementEffects = moving.ToArray();
            bool groundAnimal = animalSpell && WordboundAnimalSketch.WalksOnGround(animal.Word) &&
                !movementEffects.Any(entry => entry.Action is Action.Hover or Action.Glide or Action.Dive
                    or Action.Fall or Action.Drop or Action.Fly or Action.Leap or Action.Rise or Action.Launch or Action.Throw);
            size = Mathf.Clamp(size, .35f, 2.5f);
            if (animalRain)
            {
                LaunchAnimalRain(animal, element, destination, direction, size, impactEffects, arrival, flames, lightning, lockedTarget);
                return;
            }

            for (int i = 0; i < copies; i++)
            {
                float spread = i - (copies - 1) / 2f;
                Vector3 heading = Quaternion.Euler(0, spread * 9, 0) * direction;
                bool animalSwarm = animalSpell && copies > 1;
                Vector3 launchPoint = animalSwarm ? Bound(origin + Vector3.Cross(Vector3.up, direction) * (spread * .22f)) : origin;
                float projectileSize = animalSwarm ? size * .72f : size;
                Transform body;
                Transform animalVisual = null;
                WordboundAnimalSketch animalSketch = null;
                if (animalSpell)
                    body = CreateAnimalProjectile(animal, element, launchPoint, heading, projectileSize,
                        out animalSketch, out animalVisual);
                else
                    body = WordVisual(primary, origin, .48f * size);

                for (int j = 1; !animalSpell && j < forms.Length; j++)
                {
                    var layer = WordVisual(forms[j], origin, (.52f + .16f * j) * size, ThemeColour(forms[j]));
                    layer.SetParent(body, true);
                }
                float sole = groundAnimal ? MeasureAnimalSole(animalVisual) : 0f;
                if (groundAnimal)
                    SeatSummonedAnimal(animalVisual, sole);
                Vector3 swordTip = animalSpell ? Vector3.zero : SwordTipAxis(body);
                if (swordTip.sqrMagnitude > .001f)
                {
                    Vector3 swordDirection = IsSpellTargetActive(lockedTarget)
                        ? SpellTargetPoint(lockedTarget) - body.position : heading;
                    AimSword(body, swordTip, swordDirection);
                }
                ApplyElementalVisual(body, element, flames, lightning);
                projectiles.Add(new Projectile
                {
                    body = body, direction = heading, origin = launchPoint,
                    speed = animal?.Word == "horse" ? Mathf.Clamp(emission.speed * .13f, 1.8f, 4.2f) : emission.speed,
                    ricochets = emission.ricochets, damage = copies == 1 ? 20 : Mathf.Max(4, 20 / copies),
                    life = emission.life, radius = projectileSize, movement = movementEffects, arrival = arrival,
                    element = element,
                    swordTipAxis = swordTip,
                    impacts = impactEffects, animal = animalSpell, animalSketch = animalSketch, lightning = lightning,
                    groundedAnimalVisual = groundAnimal ? animalVisual : null, animalSole = sole,
                    lockedTarget = lockedTarget
                });
            }
        }

        private void LaunchAnimalRain(Interaction animal, Interaction element, Vector3 destination,
            Vector3 heading, float size, Interaction[] impacts, TeleportArrival arrival, bool flames, bool lightning, Transform lockedTarget)
        {
            const int count = 23;
            const float showerRadius = 5.25f;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.399963f;
                float radius = i == 0 ? 0 : Mathf.Sqrt(i / (float)(count - 1)) * showerRadius;
                var position = destination + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                // Fold drops back inside the arena instead of stacking them on its edges.
                if (!medievalLane)
                {
                    position.x = Mathf.PingPong(position.x + 11, 22) - 11;
                    position.z = Mathf.PingPong(position.z + 11, 22) - 11;
                }
                position = GroundedAt(position, 5.7f + (i % 7) * .65f);
                float dropSize = size * .57f;
                var body = CreateAnimalProjectile(animal, element, position, heading, dropSize, out var sketch, out _);
                ApplyElementalVisual(body, element, flames, lightning);
                projectiles.Add(new Projectile
                {
                    body = body, direction = heading, origin = position, speed = 3.4f,
                    damage = i == 0 ? 16 : 5, life = 2f, radius = dropSize,
                    impacts = impacts, animal = true, fallingAnimal = true, animalSketch = sketch,
                    element = element,
                    arrival = i == 0 ? arrival : null, lightning = lightning, lockedTarget = lockedTarget
                });
            }
        }

        private void ConstructSpell(Interaction entry, Vector3 destination, Interaction element, bool flames, bool sparks)
        {
            float power = entry.Strength;
            int count = 1;
            Vector3 scale = Vector3.one;
            switch (entry.Action)
            {
                case Action.Build: count = 3; scale = new Vector3(1, 2, 1); break;
                case Action.Craft: scale = new Vector3(1.4f, .75f, 1); break;
                case Action.Carve: scale = new Vector3(.45f, 1, 1.6f); break;
                case Action.Forge: scale = new Vector3(1.5f, .45f, 1.5f); ward = Mathf.Min(100, ward + power * 3); break;
                case Action.Bloom: count = 5; break;
                case Action.Plant: scale = new Vector3(.5f, 1.4f, .5f); break;
                case Action.Sprout: count = 2; scale = new Vector3(.5f, 1.8f, .5f); break;
                case Action.Stack: count = (int)power; break;
                case Action.Stitch: count = 5; scale = Vector3.one * .3f; break;
                case Action.Weave: count = 4; scale = new Vector3(.65f, .3f, 2); break;
                case Action.Join: count = 2; scale = new Vector3(1, .65f, 2); break;
                case Action.Merge: scale = Vector3.one * 1.7f; break;
                case Action.Mould: scale = new Vector3(1.6f, .65f, 1.3f); break;
                case Action.Polish: scale = Vector3.one * .8f; markedUntil = System.Math.Max(markedUntil, Now + power); break;
                case Action.Shape: scale = new Vector3(.65f, 1.6f, .65f); break;
            }
            CreateConstruct(entry, destination, count, scale, interactive: true, element: element, flames: flames, sparks: sparks);
        }

        private Vector3 Steer(Projectile shot, Vector3 position, float dt)
        {
            Transform prey = shot.lockedTarget != null ? shot.lockedTarget : target;
            Vector3 heading = shot.direction;
            float lift = 0;
            float speedScale = 1;
            Vector3 side = Vector3.Cross(Vector3.up, heading).normalized;
            foreach (var entry in shot.movement)
            {
                float power = entry.Strength;
                switch (entry.Action)
                {
                    case Action.Chase: case Action.Follow: case Action.Track: case Action.Sense: case Action.Swarm:
                        if (IsSpellTargetActive(prey))
                        {
                            Vector3 towards = prey.position - position;
                            towards.y = 0;
                            heading += towards.normalized * (power * dt);
                            if (entry.Action == Action.Follow) speedScale *= .7f;
                        }
                        break;
                    case Action.Return: case Action.Reflect:
                        if (shot.age > (entry.Action == Action.Return ? .55f : .35f))
                        {
                            Vector3 back = (entry.Action == Action.Return ? player.position : shot.origin) - position;
                            back.y = 0;
                            if (back.sqrMagnitude > .01f) heading = Vector3.Lerp(heading, back.normalized, dt * power);
                        }
                        break;
                    case Action.Orbit: heading = Quaternion.Euler(0, power * 55 * dt, 0) * heading; speedScale *= .6f; break;
                    case Action.Hover: lift += Mathf.Cos(shot.age * power); speedScale *= .28f; break;
                    case Action.Glide: lift -= power * .23f; speedScale *= .83f; break;
                    case Action.Drift: heading += side * (power * .5f * dt); break;
                    case Action.Dive: lift += shot.age < .2f ? power : -power * 2; break;
                    case Action.Fall: lift -= shot.age * power * 4; break;
                    case Action.Drop: lift -= power * 2; speedScale *= .48f; break;
                    case Action.Fly: lift += power * .55f; break;
                    case Action.Leap: lift += Mathf.Cos(shot.age * 8) * power; break;
                    case Action.Rise: lift += power * 1.25f; break;
                    case Action.Launch: lift += (1.5f - shot.age * 4) * 2; break;
                    case Action.Throw: lift += (1 - shot.age * 3) * 1.6f; break;
                    case Action.Roll: RotateSpellVisual(shot.body, 90 * power * dt, Vector3.right); break;
                    case Action.Slide: lift -= power; speedScale *= .82f; break;
                    case Action.Spin: RotateSpellVisual(shot.body, 110 * power * dt, Vector3.up); break;
                    case Action.Swing: heading += side * (Mathf.Sin(shot.age * 12) * power * dt); break;
                    case Action.Bend: heading += side * (power * dt); break;
                    case Action.Unfold: shot.body.localScale *= 1 + power * .3f * dt; break;
                }
            }

            if (heading.sqrMagnitude > .001f) shot.direction = heading.normalized;
            if (IsSpellTargetActive(shot.lockedTarget))
            {
                Vector3 aim = SpellTargetPoint(prey);
                Vector3 next = Vector3.MoveTowards(position, aim, Mathf.Max(1f, shot.speed * speedScale) * dt);
                shot.direction = (aim - position).normalized;
                return next;
            }
            var end = position + (shot.direction * (shot.speed * speedScale) + Vector3.up * lift) * dt;
            float floor = GroundedAt(end).y;
            end.y = Mathf.Clamp(end.y, floor + .28f, floor + 4.2f);
            if (shot.animal && IsSpellTargetActive(prey) && FlatDistance(end, prey.position) < 3f)
                end.y = Mathf.MoveTowards(end.y, prey.position.y, 9 * dt);
            return end;
        }

        private static void RotateSpellVisual(Transform body, float degrees, Vector3 axis)
        {
            var sketch = body.GetComponentInChildren<WordboundNounSketch>();
            if (sketch == null)
                body.Rotate(axis, degrees, Space.Self);
            else
                sketch.roll += degrees;
        }

        private void MoveSpellVictim(Transform victim, Vector3 delta)
        {
            if (victim == target)
            {
                MoveDummy(delta);
                return;
            }

            Vector3 from = victim.position;
            Vector3 destination = from + delta;
            float floor = GroundedAt(destination).y;
            destination.y = Mathf.Clamp(destination.y, floor, floor + 3f);
            var height = Vector3.up * (.45f * victim.lossyScale.y);
            if (!Physics.Linecast(from + height, destination + height, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                victim.position = destination;
        }

        private int ApplyImpact(Transform victim, Projectile shot, Vector3 point)
        {
            var wild = city?.FindWildAnimal(victim);
            ref double restraint = ref (wild == null ? ref restrainedUntil : ref wild.RestrainedUntil);
            ref double mark = ref (wild == null ? ref markedUntil : ref wild.MarkedUntil);
            ref double burnEnd = ref (wild == null ? ref burnUntil : ref wild.BurnUntil);
            ref double burnTick = ref (wild == null ? ref nextBurnTick : ref wild.NextBurnTick);
            ref float ongoingDamage = ref (wild == null ? ref burnDamage : ref wild.BurnDamage);
            float damage = shot.damage + (Now < mark ? 5 : 0);
            foreach (var entry in shot.impacts)
            {
                float power = entry.Strength;
                var towards = shot.direction;
                switch (entry.Action)
                {
                    case Action.Push: case Action.Repel: case Action.Flood:
                        MoveSpellVictim(victim, towards * power * .42f); break;
                    case Action.Pull: case Action.Drag: case Action.Grab: case Action.Lure:
                        MoveSpellVictim(victim, -towards * power * .36f);
                        if (entry.Action == Action.Grab) restraint = System.Math.Max(restraint, Now + power / 2);
                        break;
                    case Action.Lift:
                        MoveSpellVictim(victim, Vector3.up * power * .25f);
                        restraint = System.Math.Max(restraint, Now + power);
                        break;
                    case Action.Bind: case Action.Trap: case Action.Stun: case Action.Slow:
                    case Action.Chill: case Action.Freeze: case Action.Soak: case Action.Condense:
                    case Action.Distract: case Action.Smother: case Action.Soften: case Action.Squeeze:
                        restraint = System.Math.Max(restraint, Now + power * (entry.Action == Action.Freeze ? 1.5 : .7));
                        if (entry.Action == Action.Trap || entry.Action == Action.Condense)
                            CreateConstruct(entry, point, 3, Vector3.one);
                        if (entry.Action == Action.Soften || entry.Action == Action.Squeeze) damage += power;
                        break;
                    case Action.Ignite: case Action.Boil: case Action.Burn: case Action.Corrode:
                    case Action.Sting: case Action.Scald:
                        if (burnEnd <= Now)
                        {
                            ongoingDamage = 0;
                            burnTick = Now + .35;
                        }
                        burnEnd = System.Math.Max(burnEnd, Now + power * .7);
                        ongoingDamage = Mathf.Max(ongoingDamage, power + (entry.Action == Action.Burn ? 3 : 1));
                        break;
                    case Action.Shock: case Action.Spark:
                        restraint = System.Math.Max(restraint, Now + power * .16);
                        damage += power;
                        break;
                    case Action.Shatter: case Action.Crack: case Action.Snap:
                        CreateConstruct(entry, point, entry.Action == Action.Shatter ? 5 : 2, Vector3.one * .45f);
                        damage += power;
                        break;
                    case Action.Dry: case Action.Char: case Action.Erode: case Action.Rust:
                        mark = System.Math.Max(mark, Now + power * .4);
                        damage += power;
                        break;
                    case Action.Crush: case Action.Pierce: case Action.Slash: case Action.Strike:
                    case Action.Dissolve: case Action.Melt: case Action.Scorch: case Action.Vaporise:
                        damage += power;
                        if (entry.Action == Action.Crush || entry.Action == Action.Strike)
                            MoveSpellVictim(victim, towards * .65f);
                        break;
                }
            }
            return Mathf.RoundToInt(damage);
        }
    }
}
