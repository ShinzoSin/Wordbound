using System.IO;
using UnityEditor;
using UnityEngine;

namespace Wordbound
{
    internal sealed class StorybookCityPlanWindow : EditorWindow
    {
        private const string PlanPath = "Assets/Wordbound/Resources/Storybook/CityPlan.json";
        private StorybookCityPlan plan;
        private int roadIndex = -1, pointIndex;
        private bool dirty, dragging;
        private Vector2 mapOffset;

        [MenuItem("Wordbound/City Plan")]
        private static void Open() => GetWindow<StorybookCityPlanWindow>("Wordbound City Plan");

        private void OnEnable()
        {
            minSize = new Vector2(570, 430);
            plan = StorybookCityPlan.Load();
            plan?.Prepare();
        }

        private void OnGUI()
        {
            if (plan == null)
            {
                EditorGUILayout.HelpBox("The Storybook city plan could not be read.", MessageType.Error);
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                plan.seed = EditorGUILayout.IntField("Placement seed", plan.seed, GUILayout.Width(220));
                if (EditorGUI.EndChangeCheck())
                {
                    dirty = true;
                    plan.Prepare();
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!dirty || EditorApplication.isPlaying))
                    if (GUILayout.Button("Save plan", EditorStyles.toolbarButton))
                    {
                        File.WriteAllText(PlanPath, JsonUtility.ToJson(plan, true));
                        AssetDatabase.ImportAsset(PlanPath);
                        dirty = false;
                    }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (roadIndex >= 0)
                {
                    EditorGUI.BeginChangeCheck();
                    var road = plan.roads[roadIndex];
                    var landed = road.points[pointIndex];
                    landed.y = EditorGUILayout.FloatField(road.name + " point elevation (m)", landed.y);
                    road.points[pointIndex] = landed;
                    if (EditorGUI.EndChangeCheck())
                {
                    dirty = true;
                    plan.Prepare();
                }
                }
                else
                    EditorGUILayout.LabelField("Drag a street point to edit the plan. Right-drag to pan.");
            }

            Rect panel = GUILayoutUtility.GetRect(50, 10000, 50, 10000, GUILayout.ExpandHeight(true));
            float scale = Mathf.Min(panel.width / 118f, panel.height / 126f);
            Vector2 origin = panel.center + new Vector2(0, 39f * scale) + mapOffset;
            Vector2 ToScreen(Vector3 p) => origin + new Vector2(p.x, -p.z) * scale;
            EditorGUI.DrawRect(panel, new Color(.165f, .20f, .18f));

            Handles.BeginGUI();
            foreach (var lot in plan.Lots)
            {
                Vector2 centre = ToScreen(lot.Pad.position);
                Vector2 size = Vector2.one * (lot.Width * scale);
                EditorGUI.DrawRect(new Rect(centre - size * .5f, size), new Color(.49f, .30f, .22f));
            }
            foreach (var pad in plan.landmarks)
            {
                Vector2 centre = ToScreen(pad.position);
                Vector2 size = pad.halfSize * (scale * 2);
                EditorGUI.DrawRect(new Rect(centre - size * .5f, size), new Color(.29f, .38f, .27f));
                var text = new GUIContent($"{pad.name}  {pad.position.y:+0.#;-0.#;0} m");
                Vector2 textSize = EditorStyles.whiteMiniLabel.CalcSize(text);
                GUI.Label(new Rect(centre - new Vector2(textSize.x * .5f, -size.y * .5f), textSize), text, EditorStyles.whiteMiniLabel);
            }

            var e = Event.current;
            if (e.type == EventType.MouseDrag && e.button == 1 && panel.Contains(e.mousePosition))
            {
                mapOffset += e.delta;
                e.Use();
                Repaint();
            }
            for (int road = 0; road < plan.roads.Length; road++)
            {
                var definition = plan.roads[road];
                Handles.color = definition.spacing > 0 ? new Color(.81f, .69f, .48f) : new Color(.55f, .68f, .47f);
                for (int i = 1; i < definition.points.Length; i++)
                    Handles.DrawAAPolyLine(Mathf.Max(2, definition.width * scale), ToScreen(definition.points[i - 1]), ToScreen(definition.points[i]));
                for (int i = 0; i < definition.points.Length; i++)
                {
                    Vector2 point = ToScreen(definition.points[i]);
                    bool selected = road == roadIndex && i == pointIndex;
                    EditorGUI.DrawRect(new Rect(point.x - 3, point.y - 3, 6, 6), selected ? Color.white : new Color(.38f, .29f, .18f));
                    if (e.type == EventType.MouseDown && e.button == 0 && panel.Contains(e.mousePosition) &&
                        (e.mousePosition - point).sqrMagnitude <= 49)
                    {
                        roadIndex = road;
                        pointIndex = i;
                        dragging = true;
                        e.Use();
                        Repaint();
                    }
                }
            }
            if (dragging && e.type == EventType.MouseDrag && e.button == 0)
            {
                var points = plan.roads[roadIndex].points;
                Vector2 place = (e.mousePosition - origin) / scale;
                var before = points[pointIndex];
                var after = new Vector3(Mathf.Round(place.x * 2) / 2, before.y, Mathf.Round(-place.y * 2) / 2);
                // Keep coincident junctions connected when a shared vertex moves.
                foreach (var road in plan.roads)
                    for (int i = 0; i < road.points.Length; i++)
                        if ((road.points[i] - before).sqrMagnitude < .0001f)
                            road.points[i] = after;
                dirty = true;
                plan.Prepare();
                e.Use();
                Repaint();
            }
            if (e.type == EventType.MouseUp)
                dragging = false;
            Handles.EndGUI();
        }
    }
}
