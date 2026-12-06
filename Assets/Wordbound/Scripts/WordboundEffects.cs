using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Action = Wordbound.WordBank.ActionKind;
using Interaction = Wordbound.WordBank.Interaction;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private Vector3 TargetHome => storybook ? city.Landmark("Training yard") + Vector3.up : medievalLane ? new Vector3(-1.75f, 1, 10.5f) : new Vector3(0, 1, 9);
        private const int MaxVitality = 500;
        private int vitality = MaxVitality;
        private float ward;
        private double dummyAttackAt;
        private double protectedUntil;
        private double markedUntil;
        private double restrainedUntil;
        private double nextBurnTick;
        private double burnUntil;
        private float burnDamage;
        private readonly List<SpellField> fields = new List<SpellField>();

        private sealed class SpellField
        {
            public Interaction entry;
            public Vector3 position;
            public double expiresAt;
            public bool triggered;
            public Transform lockedTarget;
        }

        private static string Describe(Interaction entry)
        {
            if (entry.Action == Action.Duplicate)
                return "Casts the entire spell twice.";
            if (entry.Action == Action.Form)
                return $"Gives the spell a {entry.Word} shape.";
            return $"Effect: {WordBank.Display(entry.Action.ToString().ToLowerInvariant())} ({entry.Strength:0}).";
        }

        private static Color ThemeColour(Interaction entry)
        {
            switch (entry.Word)
            {
                case "fire": case "ember": case "lava": return new Color(1, .31f, .08f);
                case "frost": case "ice": case "water": return new Color(.35f, .78f, 1);
                case "gold": case "honey": return new Color(1, .72f, .19f);
                case "iron": case "silver": case "metal": return new Color(.66f, .73f, .82f);
                case "copper": return new Color(.85f, .49f, .25f);
                case "obsidian": case "ash": case "smoke": return new Color(.43f, .40f, .55f);
            }

            switch (entry.Theme)
            {
                case "nature": return new Color(.52f, .82f, .34f);
                case "weather": return new Color(.62f, .76f, .94f);
                case "element": return new Color(.91f, .45f, .24f);
                case "object": return new Color(.83f, .66f, .45f);
                case "creation": return new Color(.78f, .59f, .92f);
                case "support": return new Color(.45f, .91f, .76f);
                case "impact": return new Color(.98f, .56f, .53f);
                default: return new Color(.48f, .80f, 1);
            }
        }

        private Transform WordVisual(Interaction entry, Vector3 position, float size, Color? tint = null)
        {
            Color colour = tint ?? ThemeColour(entry);
            if (bank.IsNoun(entry.Word))
            {
                string group = bank.Group(entry.Word);
                if (group == "Plants and fungi")
                {
                    if (city != null && MedievalCity.IsWoodlandTree(entry.Word))
                    {
                        var tree = city.CreateSummonedTree(world, entry.Word, position, size);
                        if (tree != null)
                            return tree;
                    }
                    var model = Resources.Load<GameObject>("Plants3D/" + entry.Word);
                    var material = Resources.Load<Material>("Plants3D/Materials/" + entry.Word);
                    if (model != null && material != null)
                    {
                        var instance = Instantiate(model, world);
                        instance.name = WordBank.Display(entry.Word);
                        instance.transform.position = position;
                        instance.transform.localScale *= size * 1.55f;
                        foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                            renderer.sharedMaterial = material;
                        return instance.transform;
                    }
                }
                if (group == "Shapes")
                {
                    var model = Resources.Load<GameObject>("Shapes3D/" + entry.Word);
                    if (model != null)
                    {
                        var instance = Instantiate(model, world);
                        instance.name = WordBank.Display(entry.Word);
                        instance.transform.position = position;
                        instance.transform.localScale *= size;
                        foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
                            renderer.sharedMaterial = VisualMaterial(colour, renderer.sharedMaterial);
                        return instance.transform;
                    }
                }
                var sketch = NounSketch(entry.Word);
                if (sketch != null)
                    return CreateNounSketch(entry.Word, sketch, position, size * 1.55f,
                        tint.HasValue ? Color.Lerp(Color.white, tint.Value, .68f) : Color.white);
            }
            var shape = PrimitiveType.Sphere;
            Vector3 scale = Vector3.one;
            switch (entry.Word)
            {
                case "cube": case "square": case "rectangle": shape = PrimitiveType.Cube; break;
                case "capsule": shape = PrimitiveType.Capsule; scale.y = .64f; break;
                case "cylinder": case "disk": shape = PrimitiveType.Cylinder; break;
                case "oval": scale = new Vector3(1.25f, .65f, .8f); break;
            }
            if (entry.Word == "square") scale.y = .2f;
            if (entry.Word == "rectangle") scale = new Vector3(1.35f, .2f, .7f);
            if (entry.Word == "disk") scale.y = .12f;
            if (entry.Word == "cylinder") scale.y = .6f;

            string word = entry.Word;
            switch (word)
            {
                case "arc": case "helix": case "ring": case "spiral": case "torus":
                case "hexagon": case "triangle": case "star": case "cross":
                case "cone": case "diamond": case "prism": case "pyramid": case "wedge":
                    return SketchForm(word, position, size, colour);
            }
            if (entry.Theme == "weather") scale = new Vector3(1.3f, .55f, .9f);
            if (entry.Theme == "object" || entry.Theme == "creation")
                shape = PrimitiveType.Cube;
            if (entry.Theme == "nature")
                shape = PrimitiveType.Capsule;
            return Block(WordBank.Display(word), shape, position, scale * size, colour);
        }

        private Transform SketchForm(string word, Vector3 position, float size, Color colour)
        {
            var root = new GameObject(WordBank.Display(word)).transform;
            root.SetParent(world, false);
            root.position = position;
            var outline = new List<Vector3>();
            int count = word == "triangle" || word == "prism" || word == "wedge" ? 3 :
                word == "pyramid" || word == "diamond" ? 4 :
                word == "hexagon" ? 6 : word == "star" ? 10 : 20;

            if (word == "cross")
            {
                AddStroke(root, Vector3.left * size / 2, Vector3.right * size / 2, size * .22f, colour);
                AddStroke(root, Vector3.back * size / 2, Vector3.forward * size / 2, size * .22f, colour);
                return root;
            }

            bool open = word == "arc" || word == "helix" || word == "spiral";
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(open ? count - 1 : count);
                float angle = t * Mathf.PI * (word == "arc" ? 1 : word == "helix" || word == "spiral" ? 4 : 2);
                float radius = .5f;
                if (word == "star" && i % 2 == 1) radius = .22f;
                if (word == "spiral") radius *= Mathf.Lerp(.15f, 1, t);
                float y = word == "helix" ? t - .5f : 0;
                outline.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius) * size);
            }

            float width = size * (word == "torus" ? .24f : .09f);
            bool prism = word == "prism" || word == "wedge";
            bool peaked = word == "cone" || word == "pyramid" || word == "diamond";
            for (int i = 0; i < outline.Count; i++)
            {
                Vector3 start = outline[i];
                Vector3 end = outline[(i + 1) % outline.Count];
                if (!open || i < outline.Count - 1)
                    AddStroke(root, start, end, width, colour);

                if (peaked && (word != "cone" || i % 2 == 0))
                    AddStroke(root, start, Vector3.up * size * .65f, width, colour);
                if (word == "diamond")
                    AddStroke(root, start, Vector3.down * size * .65f, width, colour);
                if (prism)
                {
                    Vector3 top = Vector3.up * size * .45f;
                    Vector3 from = word == "wedge" && i == 0 ? start : start + top;
                    Vector3 to = word == "wedge" && (i + 1) % count == 0 ? end : end + top;
                    AddStroke(root, from, to, width, colour);
                    if (from != start) AddStroke(root, start, from, width, colour);
                }
            }
            return root;
        }

        private void AddStroke(Transform root, Vector3 from, Vector3 to, float width, Color colour)
        {
            Vector3 delta = to - from;
            var part = Block("Edge", PrimitiveType.Cube, root.position + (from + to) / 2,
                new Vector3(width, width, delta.magnitude + width / 2), colour);
            part.SetParent(root, true);
            part.rotation = Quaternion.FromToRotation(Vector3.forward, delta);
        }

        private void TickTraining()
        {
            if (targetHealth <= 0)
                return;
            bool airborne = plantLaunches.ContainsKey(target);
            if (!airborne)
            {
                var position = target.position;
                float restHeight = GroundedAt(position, 1f).y;
                position.y = Mathf.MoveTowards(Mathf.Max(position.y, restHeight), restHeight, Time.deltaTime * 2);
                target.position = position;
            }
            if (Now < burnUntil && Now >= nextBurnTick)
            {
                nextBurnTick = Now + .55;
                DamageDummy(Mathf.RoundToInt(burnDamage));
            }
            if (targetHealth <= 0 || airborne || Now < restrainedUntil || Now < protectedUntil || Now < dummyAttackAt ||
                FlatDistance(target.position, player.position) > 3)
                return;

            dummyAttackAt = Now + 1.6;
            TakeWorldDamage(12, medievalLane
                ? "The dummy knocked you back to the lane entrance." : "The dummy knocked you back to the trail.");
        }

        private void TakeWorldDamage(int damage, string defeatMessage)
        {
            if (Now < protectedUntil)
                return;

            float absorbed = Mathf.Min(ward, damage);
            ward -= absorbed;
            vitality = Mathf.Max(0, vitality - Mathf.RoundToInt(damage - absorbed));
            if (vitality == 0)
            {
                vitality = MaxVitality;
                player.position = SpawnPosition;
                jumpVelocity = 0;
                cast = null;
                Say(defeatMessage);
            }
        }

        private void DamageDummy(int damage)
        {
            if (targetHealth == 0 || damage <= 0)
                return;
            targetHealth = Mathf.Max(0, targetHealth - damage);
            if (targetHealth == 0)
            {
                target.gameObject.SetActive(false);
                targetResetAt = Now + 3;
            }
        }

        private bool DamageSpellTarget(Transform victim, int damage)
        {
            if (victim == target)
            {
                DamageDummy(damage);
                return targetHealth == 0;
            }
            var wild = city?.FindWildAnimal(victim);
            if (wild == null || wild.Health <= 0 || damage <= 0)
                return false;
            wild.Health = Mathf.Max(0, wild.Health - damage);
            return wild.Health == 0;
        }

        private Vector3 Bound(Vector3 position, float limit = 11)
        {
            if (city != null)
                return position;

            if (medievalLane)
            {
                position.z = Mathf.Clamp(position.z, -5.15f, 52.55f);
                float centre = StreetCentre(position.z);
                position.x = Mathf.Clamp(position.x, centre - 4.05f, centre + 4.05f);
                return position;
            }

            position.x = Mathf.Clamp(position.x, -limit, limit);
            position.z = Mathf.Clamp(position.z, -limit, limit);
            return position;
        }

        public static float StreetCentre(float z) =>
            5.8f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9, 37, z));

        private void MoveDummy(Vector3 delta)
        {
            var position = Bound(target.position + delta);
            float floor = GroundedAt(position).y;
            position.y = Mathf.Clamp(position.y, floor + 1, floor + 3);
            target.position = position;
        }

        private void TickFields()
        {
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                var field = fields[i];
                if (field.expiresAt <= Now || field.triggered)
                {
                    fields.RemoveAt(i);
                    continue;
                }

                float power = field.entry.Strength;
                switch (field.entry.Action)
                {
                    case Action.Plant: case Action.Sprout: case Action.Bloom:
                    case Action.Stitch: case Action.Craft:
                        if (FlatDistance(field.position, player.position) <= 1.2f && vitality < MaxVitality)
                        {
                            vitality = Mathf.Min(MaxVitality, vitality + Mathf.CeilToInt(power * 2));
                            field.triggered = true;
                        }
                        break;
                    case Action.Build: case Action.Stack: case Action.Forge:
                        if (FlatDistance(field.position, player.position) <= 1.4f)
                        {
                            ward = Mathf.Min(100, ward + power * 3);
                            field.triggered = true;
                        }
                        break;
                    default:
                        Transform victim = IsSpellTargetActive(field.lockedTarget)
                            ? field.lockedTarget : FindSpellTargetNear(field.position, 1.5f);
                        if (IsSpellTargetActive(victim) && FlatDistance(field.position, victim.position) <= 1.5f)
                        {
                            if (victim == beekeeper)
                                beekeeperReactionUntil = Now + 2.5;
                            else
                            {
                                var wild = city?.FindWildAnimal(victim);
                                ref double restraint = ref (wild == null ? ref restrainedUntil : ref wild.RestrainedUntil);
                                restraint = Math.Max(restraint, Now + power * .55);
                                DamageSpellTarget(victim, Mathf.CeilToInt(power * 2));
                            }
                            field.triggered = true;
                        }
                        break;
                }
            }
        }

        private void CreateConstruct(Interaction entry, Vector3 position, int count, Vector3 scale,
            bool interactive = false, Transform lockedTarget = null, Interaction element = null,
            bool flames = false, bool sparks = false)
        {
            if (interactive)
                fields.Add(new SpellField { entry = entry, position = position, expiresAt = Now + 2 + entry.Strength * .5f,
                    lockedTarget = lockedTarget });
            var direction = Vector3.Cross(Vector3.up, facing);
            for (int i = 0; i < count; i++)
            {
                var offset = direction * ((i - (count - 1) / 2f) * .42f);
                if (entry.Action == Action.Stack) offset = Vector3.up * i * .35f;
                var body = WordVisual(entry, Bound(position + offset), .6f);
                body.localScale = Vector3.Scale(body.localScale, scale);
                ApplyElementalVisual(body, element, flames, sparks);
                pieces.Add(new LoosePiece { body = body, life = 2 + entry.Strength * .5f });
            }
        }
    }
}
