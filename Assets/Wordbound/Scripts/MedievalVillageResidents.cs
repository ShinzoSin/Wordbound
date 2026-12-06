using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    internal sealed partial class MedievalCity
    {
        private readonly List<VillageResident> residents = new();

        private sealed class VillageResident
        {
            public WordboundTravellerModel Model;
            public Vector3 Start, End;
            public float WalkTime, Phase, Rest, GroundOffset;
        }

        private void PopulateStorybookVillage()
        {
            var crowd = new GameObject("Village residents").transform;
            crowd.SetParent(transform, false);
            var random = new System.Random(cityPlan.seed + 27);
            Color berry = new(1f, .68f, .76f);
            Color teal = new(.69f, .94f, 1f);
            Color honey = new(1f, .89f, .62f);
            Color lilac = new(.85f, .75f, 1f);
            Color sage = new(.76f, 1f, .70f);
            Color chestnut = new(.48f, .24f, .14f);
            Color black = new(.14f, .12f, .11f);
            Color silver = new(.82f, .83f, .85f);
            Color ginger = new(.76f, .34f, .16f);
            Color blonde = new(.91f, .73f, .42f);

            var market = Landmark("Market square");
            var grocer = market + new Vector3(5.8f, 0, .9f);
            var weaver = market + new Vector3(-5.5f, 0, 2.6f);
            Spawn("Mara the grocer", "Female_Peasant", 2, 2, honey, "Hair_Buns", black, false, grocer, market, .085f);
            Spawn("Rowan the weaver", "Male_Noble", 0, 1, berry, "Hair_Dreads", black, false, weaver, market, .085f);
            Spawn("Tess the florist", "Female_Noble", 1, 2, lilac, "Hair_Bob", ginger, true,
                market + new Vector3(-2.1f, 0, -1.1f), market + new Vector3(-1, 0, -1.4f), .085f);
            Spawn("Bram the cooper", "Male_Peasant", 2, 0, teal, "Hair_Balding", silver, true,
                market + new Vector3(-.8f, 0, -1.5f), market + new Vector3(-2.1f, 0, -1.1f), .085f);
            Spawn("Iona the bookbinder", "Female_Wizard", 0, 1, teal, "Hair_Ponytail_2", chestnut, false,
                market + new Vector3(3.4f, 0, -4.8f), market + new Vector3(3.4f, 0, 3.4f), .085f, stroll: true);
            Spawn("Perrin the baker", "Male_Peasant", 1, 2, honey, "Hair_SimpleParted", blonde, true,
                market + new Vector3(-3.5f, 0, 5.5f), market + new Vector3(-3.5f, 0, -3.6f), .085f, stroll: true);

            Walk("Sana the herbalist", "Female_Ranger", 1, 1, sage, "Hair_LongDreads", black, false, "Main street", 2, -.9f);
            Walk("Edric the gardener", "Male_Peasant", 2, 2, sage, "Hair_Buzzed", chestnut, false, "Main street", 4, 1.35f);
            Walk("Astrid the scribe", "Female_Wizard", 0, 2, berry, "Hair_Long", silver, true, "Main street", 5, -1.35f);
            Walk("Jory the messenger", "Male_Ranger", 1, 2, berry, "Hair_Ponytail", ginger, true, "Main street", 8, 1.1f);
            Walk("Nell the potter", "Female_Peasant", 0, 1, teal, "Hair_BuzzedFemale", black, false, "Main street", 9, -1.25f);
            Walk("Warden Huw", "Male_Knight", 2, 1, teal, "", black, false, "Main street", 11, 1.25f, helmet: true);

            Walk("Orla the woodcarver", "Female_Peasant", 2, 0, berry, "Hair_Buns", blonde, true, "West loop", 2, -.72f);
            Walk("Tarin the tailor", "Male_Noble", 1, 2, lilac, "Hair_SlickBack", black, false, "West loop", 4, .72f);
            Walk("Mina the shepherd", "Female_Ranger", 0, 1, honey, "Hair_Ponytail_2", chestnut, false, "West loop", 5, -.72f);
            Walk("Elian the apothecary", "Male_Wizard", 2, 2, sage, "Hair_Dreads", silver, false, "West loop", 7, .72f);
            Walk("Warden Ada", "Female_Knight_Cloth", 2, 2, lilac, "", black, true, "East loop", 1, .72f, helmet: true);
            Walk("Silas the miller", "Male_Peasant", 0, 1, honey, "Hair_Mohawk", ginger, true, "East loop", 3, -.72f);
            Walk("Lark the forester", "Female_Ranger", 1, 0, sage, "Hair_LongDreads", chestnut, true, "East loop", 5, .72f);
            Walk("Niko the tinkerer", "Male_Noble", 1, 1, berry, "Hair_Buzzed", black, false, "East loop", 7, -.72f);

            void Walk(string name, string outfit, int physique, int palette, Color dye, string hair,
                Color hairColour, bool lightSkin, string roadName, int edge, float lane, bool helmet = false)
            {
                var road = Array.Find(cityPlan.roads, candidate => candidate.name == roadName);
                if (road == null || edge >= road.points.Length)
                    return;

                Vector3 from = road.points[edge - 1];
                Vector3 to = road.points[edge];
                var forward = to - from;
                forward.y = 0;
                Vector3 offset = Vector3.Cross(Vector3.up, forward.normalized) * lane;
                Spawn(name, outfit, physique, palette, dye, hair, hairColour, lightSkin,
                    Vector3.Lerp(from, to, .2f) + offset, Vector3.Lerp(from, to, .8f) + offset,
                    .065f, stroll: true, helmet: helmet);
            }

            void Spawn(string name, string outfit, int physique, int palette, Color dye, string hair,
                Color hairColour, bool lightSkin, Vector3 from, Vector3 to, float groundOffset,
                bool stroll = false, bool helmet = false)
            {
                var model = WordboundTravellerModel.CreateVisual(crowd, outfit);
                if (model == null)
                    return;

                model.name = name;
                model.SetPhysique(physique);
                model.SetHeadwear(helmet);
                model.SetSkinColour(lightSkin);
                model.SetHair(hair, hairColour);
                model.SetOutfitColours(palette, null);
                model.SetOutfitTint(dye);

                // The outfit prefabs include alternate accessories in the same slot.
                foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (part.name.EndsWith("_Noble_Acc_Pauldron", StringComparison.Ordinal) ||
                        part.name == "Male_Ranger_Body_Belt_2")
                        part.enabled = false;
                }

                model.GetComponent<Animator>().cullingMode = AnimatorCullingMode.CullCompletely;
                var anchor = new GameObject(name + " route").transform;
                anchor.SetParent(crowd, false);
                model.transform.SetParent(anchor, false);
                anchor.position = OnGround(from, groundOffset);
                model.SetGroundSurface(WalkingSurfaceHeight);
                var facing = to - from;
                facing.y = 0;
                if (facing.sqrMagnitude > .001f)
                    anchor.rotation = Quaternion.LookRotation(facing);

                float rest = Range(random, 1.8f, 4.3f);
                float walkTime = stroll ? facing.magnitude / Range(random, .9f, 1.25f) : 0;
                residents.Add(new VillageResident
                {
                    Model = model, Start = from, End = to, WalkTime = walkTime, Rest = rest,
                    GroundOffset = groundOffset, Phase = Range(random, 0, 2 * (walkTime + rest))
                });
            }
        }

        private void UpdateVillageResidents(Vector3 player, float delta)
        {
            foreach (var resident in residents)
            {
                var model = resident.Model;
                var body = model.transform.parent;
                bool nearby = (player - body.position).sqrMagnitude < 65f * 65f;
                if (model.gameObject.activeSelf != nearby)
                    model.gameObject.SetActive(nearby);
                if (!nearby)
                    continue;

                bool walking = false;
                if (resident.WalkTime > 0)
                {
                    float leg = resident.WalkTime + resident.Rest;
                    float phase = Mathf.Repeat(resident.Phase + delta, 2 * leg);
                    bool returning = phase >= leg;
                    float along = returning ? phase - leg : phase;
                    float fraction = Mathf.Clamp01(along / resident.WalkTime);
                    var next = OnGround(Vector3.Lerp(resident.Start, resident.End,
                        returning ? 1 - fraction : fraction), resident.GroundOffset);
                    if ((next - player).sqrMagnitude > 1.35f * 1.35f)
                    {
                        resident.Phase = phase;
                        body.position = next;
                        walking = along < resident.WalkTime;
                        if (walking)
                        {
                            var facing = returning ? resident.Start - resident.End : resident.End - resident.Start;
                            facing.y = 0;
                            body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(facing), 300 * delta);
                        }
                    }
                }
                model.Animate(walking, false, false);
            }
        }
    }
}
