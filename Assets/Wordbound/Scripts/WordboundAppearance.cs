using UnityEngine;

namespace Wordbound
{
    public sealed partial class WordboundPrototype
    {
        private const string AppearancePreference = "Wordbound.Appearance";
        private const string HeadwearPreference = "Wordbound.Appearance.Headwear";
        private const string DefaultAppearance = "Male_Ranger";
        private static readonly (string Asset, string Label)[] Outfits =
        {
            ("Ranger", "Ranger"), ("Wizard", "Wizard"), ("Knight", "Knight"),
            ("Knight_Cloth", "Knight in cloth"), ("Noble", "Noble"), ("Peasant", "Peasant"),
            ("None", "None")
        };

        private static readonly (string Asset, string Label)[] MaleHair =
        {
            ("", "Bald"), ("Hair_SimpleParted", "Side part"), ("Hair_Buzzed", "Buzz cut"),
            ("Hair_SlickBack", "Slicked back"), ("Hair_Balding", "Receding"),
            ("Hair_Dreads", "Dreads"), ("Hair_Mohawk", "Mohawk"), ("Hair_Ponytail", "Ponytail")
        };
        private static readonly (string Asset, string Label)[] FemaleHair =
        {
            ("", "Bald"), ("Hair_Bob", "Bob"), ("Hair_Buns", "Buns"), ("Hair_BuzzedFemale", "Buzz cut"),
            ("Hair_Long", "Long"), ("Hair_LongDreads", "Long dreads"), ("Hair_Ponytail_2", "Ponytail")
        };
        private static readonly string[] HairColours = { "Black", "Brown", "Chestnut", "Ginger", "Blonde", "Silver" };
        private static readonly Color[] HairSwatches =
        {
            new(.14f, .12f, .11f), new(.28f, .17f, .105f), new(.48f, .24f, .14f),
            new(.76f, .34f, .16f), new(.91f, .73f, .42f), new(.82f, .83f, .85f)
        };
        private static readonly string[] Physiques = { "Regular", "Compact", "Broad" };
        private static readonly string[] SkinColours = { "Deep", "Light" };
        private static readonly string[] OutfitColours = { "Original", "Palette II", "Palette III" };
        private static readonly string[] ArmourColours = { "Original", "Steel", "Black iron", "Bronze", "Gold", "Blue steel" };
        private static readonly Color[] ArmourSwatches =
        {
            Color.white, new(.72f, .75f, .79f), new(.24f, .25f, .28f),
            new(.66f, .41f, .26f), new(.92f, .73f, .36f), new(.37f, .58f, .76f)
        };

        private bool faceTab;
        private static string CosmeticKey(string choice) => "Wordbound.Appearance." + choice;

        private static int CosmeticIndex(string choice, int count) =>
            Mathf.Clamp(PlayerPrefs.GetInt(CosmeticKey(choice)), 0, count - 1);

        private void SaveCosmetic(string choice, int index)
        {
            PlayerPrefs.SetInt(CosmeticKey(choice), index);
            PlayerPrefs.Save();
        }

        private bool FemaleAppearance => selectedAppearance?.StartsWith("Female_", System.StringComparison.Ordinal) == true;

        private void UpdatePhysique() =>
            travellerModel?.SetPhysique(CosmeticIndex("Physique", Physiques.Length));

        private void UpdateFaceOptions()
        {
            if (travellerModel == null)
                return;
            var hair = FemaleAppearance ? FemaleHair : MaleHair;
            var style = hair[CosmeticIndex(FemaleAppearance ? "FemaleHair" : "MaleHair", hair.Length)];
            travellerModel.SetHeadwear(ShowHeadwear);
            travellerModel.SetSkinColour(CosmeticIndex("Skin", SkinColours.Length) == 1);
            travellerModel.SetHair(style.Asset, HairSwatches[CosmeticIndex("HairColour", HairColours.Length)]);
        }

        private void UpdateOutfitColours()
        {
            int armour = CosmeticIndex("Armour", ArmourColours.Length);
            travellerModel?.SetOutfitColours(CosmeticIndex("OutfitColour", OutfitColours.Length),
                armour == 0 ? null : ArmourSwatches[armour]);
        }

        private bool appearanceOpen;
        private string selectedAppearance;
        private GUIStyle appearanceHeading, appearanceRow;
        private static bool ShowHeadwear => PlayerPrefs.GetInt(HeadwearPreference, 1) != 0;

        private void LoadAppearance()
        {
            if (!ApplyAppearance(PlayerPrefs.GetString(AppearancePreference, DefaultAppearance)))
                ApplyAppearance(DefaultAppearance);
        }

        private bool ApplyAppearance(string appearance)
        {
            if (selectedAppearance == appearance && travellerModel != null)
                return true;
            if (!System.Array.Exists(Outfits, outfit =>
                    appearance == "Male_" + outfit.Asset || appearance == "Female_" + outfit.Asset))
                return false;
            var replacement = WordboundTravellerModel.Create(player, appearance);
            if (replacement == null)
                return false;
            if (travellerModel != null)
            {
                travellerModel.gameObject.SetActive(false);
                Destroy(travellerModel.gameObject);
            }
            travellerModel = replacement;
            selectedAppearance = appearance;
            if (storybook && city != null)
                travellerModel.SetGroundSurface(city.WalkingSurfaceHeight);
            UpdatePhysique();
            UpdateFaceOptions();
            UpdateOutfitColours();
            PlayerPrefs.SetString(AppearancePreference, appearance);
            PlayerPrefs.Save();
            return true;
        }

        private bool UpdateAppearanceMenu()
        {
            if (appearanceOpen)
            {
                if (Pressed(KeyCode.C) || Pressed(KeyCode.Escape))
                    CloseAppearanceMenu();
                else
                {
                    travellerModel?.Animate(false, false, false);
                    PositionCamera();
                }
                return true;
            }
            if (!Pressed(KeyCode.C) || spellbookOpen || cast != null || CastQueued || jumpVelocity != 0 ||
                (travellerModel != null && travellerModel.IsActing))
                return false;
            appearanceOpen = true;
            cameraOrbiting = false;
            PositionCamera();
            return true;
        }

        private void CloseAppearanceMenu()
        {
            appearanceOpen = false;
            PositionCamera();
        }

        private void PositionAppearanceCamera()
        {
            var pivot = player.position + Vector3.up * .03f;
            Vector3 direction = Quaternion.Euler(0, -20, 0) * player.forward;
            Vector3 offset = direction * 3.2f + Vector3.up * .50f;
            if (Physics.SphereCast(pivot, .15f, offset.normalized, out var wall, offset.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                offset = offset.normalized * Mathf.Max(.75f, wall.distance - .15f);
            view.transform.position = pivot + offset;
            view.transform.LookAt(pivot);
        }

        private void DrawAppearanceMenu()
        {
            if (appearanceHeading == null || appearanceHeading.fontSize != 29)
            {
                appearanceHeading = new GUIStyle(GUIStyle.none) { fontSize = 29, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                appearanceHeading.normal.textColor = new Color(.98f, .91f, .75f);
                appearanceRow = new GUIStyle(GUIStyle.none) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
                appearanceRow.normal.textColor = new Color(.98f, .94f, .82f);
            }

            float panelWidth = Mathf.Min(370, Screen.width * .44f);
            int outfitRows = Outfits.Length + 2;
            float row = Mathf.Clamp((Screen.height - 222f) / outfitRows, 19f, 33f);
            float panelHeight = 170f + row * outfitRows;
            var panel = new Rect(16, Mathf.Max(8, (Screen.height - panelHeight) * .5f), panelWidth, panelHeight);
            var previous = GUI.color;
            GUI.color = new Color(.09f, .12f, .105f, .96f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(.72f, .59f, .36f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 2), Texture2D.whiteTexture);
            GUI.color = previous;

            float left = panel.x + 14;
            float width = panel.width - 28;
            GUI.Label(new Rect(left, panel.y + 11, width, 39), "Appearance", appearanceHeading);
            string body = selectedAppearance?.StartsWith("Female_", System.StringComparison.Ordinal) == true ? "Female" : "Male";
            string style = selectedAppearance?.Substring(body.Length + 1) ?? "Ranger";
            var male = new Rect(left, panel.y + 59, (width - 8) * .5f, 32);
            var female = new Rect(male.xMax + 8, male.y, male.width, male.height);
            if (AppearanceButton(male, "Male", body == "Male"))
                ApplyAppearance("Male_" + style);
            if (AppearanceButton(female, "Female", body == "Female"))
                ApplyAppearance("Female_" + style);

            var outfitTab = new Rect(left, panel.y + 99, male.width, 29);
            var headTab = new Rect(female.x, outfitTab.y, female.width, outfitTab.height);
            if (AppearanceButton(outfitTab, "Outfit", !faceTab))
                faceTab = false;
            if (AppearanceButton(headTab, "Body and face", faceTab))
                faceTab = true;

            float top = panel.y + 136;
            if (faceTab)
            {
                Cycle("Physique", "Physique", Physiques.Length, Physiques[CosmeticIndex("Physique", Physiques.Length)], 0,
                    UpdatePhysique);
                var hair = FemaleAppearance ? FemaleHair : MaleHair;
                string hairKey = FemaleAppearance ? "FemaleHair" : "MaleHair";
                Cycle("Hairstyle", hairKey, hair.Length, hair[CosmeticIndex(hairKey, hair.Length)].Label, 1,
                    () => { SaveCosmetic("Headwear", 0); UpdateFaceOptions(); });
                Cycle("Hair colour", "HairColour", HairColours.Length, HairColours[CosmeticIndex("HairColour", HairColours.Length)], 2,
                    UpdateFaceOptions);
                Cycle("Skin colour", "Skin", SkinColours.Length, SkinColours[CosmeticIndex("Skin", SkinColours.Length)], 3,
                    UpdateFaceOptions);
                if (travellerModel != null && travellerModel.CanHideHeadwear &&
                    AppearanceButton(new Rect(left, top + row * 4, width, row - 3),
                        ShowHeadwear ? "Headwear on" : "Headwear off", ShowHeadwear))
                {
                    SaveCosmetic("Headwear", ShowHeadwear ? 0 : 1);
                    UpdateFaceOptions();
                }
            }
            else
            {
                for (int i = 0; i < Outfits.Length; i++)
                {
                    var outfit = Outfits[i];
                    string key = body + "_" + outfit.Asset;
                    if (AppearanceButton(new Rect(left, top + i * row, width, row - 3), outfit.Label, key == selectedAppearance))
                        ApplyAppearance(key);
                }
                if (travellerModel != null && travellerModel.HasOutfit)
                {
                    Cycle("Outfit colours", "OutfitColour", OutfitColours.Length,
                        OutfitColours[CosmeticIndex("OutfitColour", OutfitColours.Length)], Outfits.Length, UpdateOutfitColours);
                    Cycle("Armour colour", "Armour", ArmourColours.Length,
                        ArmourColours[CosmeticIndex("Armour", ArmourColours.Length)], Outfits.Length + 1, UpdateOutfitColours);
                }
            }

            void Cycle(string label, string key, int count, string value, int index, System.Action apply)
            {
                float y = top + index * row;
                const float arrow = 32;
                int direction = 0;
                if (AppearanceButton(new Rect(left, y, arrow, row - 3), "<", false))
                    direction = -1;
                if (AppearanceButton(new Rect(left + width - arrow, y, arrow, row - 3), ">", false))
                    direction = 1;
                GUI.Label(new Rect(left + arrow + 7, y, width - 2 * arrow - 14, row - 3),
                    label + "  \u00b7  " + value, appearanceRow);
                if (direction != 0)
                {
                    SaveCosmetic(key, (CosmeticIndex(key, count) + direction + count) % count);
                    apply();
                }
            }

            if (GUI.Button(new Rect(left, panel.yMax - 32, width, 24), "Done  [C / Esc]"))
                CloseAppearanceMenu();
        }

        private bool AppearanceButton(Rect rect, string label, bool selected)
        {
            var previous = GUI.color;
            GUI.color = selected ? new Color(.36f, .29f, .16f) :
                rect.Contains(Event.current.mousePosition) ? new Color(.25f, .33f, .27f) : new Color(.15f, .21f, .17f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.Label(new Rect(rect.x + 12, rect.y, rect.width - 12, rect.height),
                selected ? label + "  \u2713" : label, appearanceRow);
            return clicked;
        }
    }
}
