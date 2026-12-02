using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wordbound
{
    public sealed class WordboundPrototype : MonoBehaviour
    {
        private const string SaveKey = "Wordbound.Prototype.v1";
        private const float Reach = 2.5f;
        private static readonly string[] Starters = { "cube", "bounce", "throw" };

        private enum Feature { Oak, Ore, Bench, Beekeeper, Fire, Throw, Cube, Chair }
        private sealed class Station
        {
            public Feature feature;
            public string label;
            public Vector3 position;
        }

        private readonly List<Station> stations = new List<Station>();
        private readonly List<Projectile> projectiles = new List<Projectile>();
        private readonly List<LoosePiece> pieces = new List<LoosePiece>();
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private Progress progress;
        private WordBank bank;
        private Camera view;
        private Transform world;
        private Transform player;
        private Transform target;
        private Vector3 facing = Vector3.forward;
        private Cast cast;
        private Vector3 castDirection;
        private int page;
        private int targetHealth = 100;
        private double targetResetAt;
        private double attackReadyAt;
        private string feedback = "";
        private double feedbackUntil;
        private readonly Vector3 chairPosition = new Vector3(-5, 0, 2);
        private bool seated;
        private Coroutine seatMotion;
        private GUIStyle hud;
        private GUIStyle title;
        private static double Now => Time.unscaledTimeAsDouble;

        private sealed class Projectile
        {
            public Transform body;
            public Vector3 direction;
            public float life = 3;
            public int ricochets;
            public int damage;
            public float speed;
        }

        private sealed class LoosePiece
        {
            public Transform body;
            public Vector3 velocity;
            public float life = 2;
            public int bounces;
        }

        private void Start()
        {
            var text = Resources.Load<TextAsset>("Wordbound_Word_List");
            if (text == null)
            {
                Debug.LogError("Wordbound needs Resources/Wordbound_Word_List.txt.");
                enabled = false;
                return;
            }
            bank = new WordBank(text.text);
            Load();
            BuildWorld();
        }

        private void Load()
        {
            try
            {
                string data = PlayerPrefs.GetString(SaveKey);
                if (data.Length > 0)
                    progress = JsonUtility.FromJson<Progress>(data);
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("Wordbound could not read its prototype save.");
            }

            if (progress == null || !Starters.Contains(progress.starter))
            {
                progress = new Progress { starter = Starters[UnityEngine.Random.Range(0, Starters.Length)] };
                Save();
            }
            if (progress.learned == null)
                progress.learned = new List<string>();
            progress.learned = progress.learned.Where(word => !string.IsNullOrEmpty(word)
                && bank.Contains(word) && word != progress.starter).Distinct().ToList();
        }

        private void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
        }

        private Transform Block(string label, PrimitiveType shape, Vector3 position, Vector3 scale, Color colour)
        {
            var body = GameObject.CreatePrimitive(shape);
            body.name = label;
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(world, false);
            body.transform.position = position;
            body.transform.localScale = scale;
            if (!materials.TryGetValue(colour, out Material material))
            {
                var renderer = body.GetComponent<Renderer>();
                material = new Material(renderer.sharedMaterial) { color = colour };
                materials.Add(colour, material);
            }
            body.GetComponent<Renderer>().sharedMaterial = material;
            return body.transform;
        }

        private void StationAt(Feature feature, string label, Vector3 position)
        {
            stations.Add(new Station { feature = feature, label = label, position = position });
        }

        private void BuildWorld()
        {
            world = new GameObject("Wordbound clearing").transform;
            world.SetParent(transform);
            player = Block("Player", PrimitiveType.Capsule, Vector3.up, new Vector3(.7f, .78f, .7f),
                new Color(.2f, .68f, .85f));
            view = Camera.main;
            if (view == null)
            {
                view = new GameObject("Wordbound camera").AddComponent<Camera>();
                view.transform.SetParent(world);
                view.tag = "MainCamera";
            }
            view.fieldOfView = 54;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.16f, .23f, .25f);
            if (FindObjectOfType<Light>() == null)
            {
                var lamp = new GameObject("Sun").AddComponent<Light>();
                lamp.type = LightType.Directional;
                lamp.intensity = 1.1f;
                lamp.transform.SetParent(world);
                lamp.transform.rotation = Quaternion.Euler(42, -32, 0);
            }

            Block("Clearing", PrimitiveType.Cube, Vector3.down * .3f, new Vector3(26, .6f, 26),
                new Color(.28f, .40f, .26f));
            Block("Trail", PrimitiveType.Cube, new Vector3(0, .01f, 1), new Vector3(3, .02f, 23),
                new Color(.48f, .41f, .30f));
            for (int i = -12; i <= 12; i += 3)
            {
                Tree(new Vector3(-12, 0, i));
                Tree(new Vector3(12, 0, i));
            }

            var oak = new Vector3(-7, 0, -3);
            Tree(oak);
            StationAt(Feature.Oak, "Oak", oak);
            Prop(Feature.Ore, "Iron outcrop", new Vector3(7, 0, -3), PrimitiveType.Sphere,
                new Vector3(2, 1.3f, 1.6f), new Color(.36f, .44f, .54f));
            Prop(Feature.Bench, "Workbench", new Vector3(-7, 0, 2), PrimitiveType.Cube,
                new Vector3(2, .85f, .9f), new Color(.55f, .33f, .19f));
            Prop(Feature.Beekeeper, "Beekeeper", new Vector3(5, 0, 4), PrimitiveType.Capsule,
                new Vector3(.85f, 1, .85f), new Color(.91f, .66f, .22f));
            Prop(Feature.Fire, "Campfire", new Vector3(-4, 0, 8), PrimitiveType.Cube,
                new Vector3(.7f, .65f, .7f), new Color(1, .34f, .08f));
            Prop(Feature.Throw, "Throwing range marker", new Vector3(4, 0, 8), PrimitiveType.Cylinder,
                new Vector3(.65f, .7f, .65f), new Color(.85f, .72f, .45f));
            Prop(Feature.Cube, "Square-carved stone", new Vector3(7, 0, 8), PrimitiveType.Cube,
                new Vector3(.8f, .8f, .8f), new Color(.55f, .8f, .8f));

            target = Block("Training dummy", PrimitiveType.Capsule, new Vector3(0, 1, 9),
                new Vector3(1, 1, 1), new Color(.75f, .28f, .23f));
            if (progress.chair)
                BuildChair();
            Follow();
        }

        private void Tree(Vector3 origin)
        {
            Block("Trunk", PrimitiveType.Cylinder, origin + Vector3.up, new Vector3(.55f, 1, .55f),
                new Color(.37f, .25f, .16f));
            Block("Canopy", PrimitiveType.Sphere, origin + Vector3.up * 2.7f, new Vector3(2.2f, 2, 2.2f),
                new Color(.2f, .35f, .19f));
        }

        private void Prop(Feature feature, string label, Vector3 position, PrimitiveType shape, Vector3 scale, Color colour)
        {
            float height = shape == PrimitiveType.Cylinder || shape == PrimitiveType.Capsule ? scale.y : scale.y / 2;
            Block(label, shape, position + Vector3.up * height, scale, colour);
            StationAt(feature, label, position);
        }

        private void BuildChair(bool deploy = false)
        {
            bool cube = progress.starter == "cube";
            var wood = new Color(.66f, .43f, .25f);
            var seat = cube ? Vector3.one * .9f : new Vector3(.9f, .18f, .85f);
            var seatPart = Block("Chair seat", PrimitiveType.Cube, chairPosition + Vector3.up * (cube ? .45f : .64f), seat, wood);
            var backPart = Block("Chair back", PrimitiveType.Cube, chairPosition + new Vector3(0, 1.03f, -.37f),
                new Vector3(.9f, .55f, .14f), wood);
            Transform supportPart = null;
            if (!cube)
            {
                var support = progress.starter == "bounce" ? PrimitiveType.Cylinder : PrimitiveType.Cube;
                supportPart = Block("Chair support", support, chairPosition + Vector3.up * .28f,
                    new Vector3(.55f, support == PrimitiveType.Cylinder ? .28f : .56f, .55f), wood);
            }
            if (deploy && progress.starter == "throw")
            {
                var assembly = new GameObject("Thrown chair").transform;
                assembly.SetParent(world);
                assembly.position = chairPosition;
                seatPart.SetParent(assembly, true);
                backPart.SetParent(assembly, true);
                supportPart.SetParent(assembly, true);
                StartCoroutine(DeployChair(assembly));
            }
            else
                StationAt(Feature.Chair, "Chair", chairPosition);
        }

        private System.Collections.IEnumerator DeployChair(Transform chair)
        {
            Vector3 origin = chairPosition + Vector3.left * 2;
            float elapsed = 0;
            while (elapsed < .55f)
            {
                float t = elapsed / .55f;
                chair.position = Vector3.Lerp(origin, chairPosition, t) + Vector3.up * Mathf.Sin(t * Mathf.PI);
                elapsed += Time.deltaTime;
                yield return null;
            }
            chair.position = chairPosition;
            StationAt(Feature.Chair, "Chair", chairPosition);
        }

        private void Update()
        {
            TickProjectiles();
            TickPieces();
            if (targetHealth == 0 && Now >= targetResetAt)
            {
                targetHealth = 100;
                target.gameObject.SetActive(true);
            }

            if (cast != null)
            {
                if (cast.Remaining(Now) == 0)
                {
                    cast = null;
                    Say("The spell expired.");
                }
                else
                {
                    if (Pressed(KeyCode.Escape) || Pressed(KeyCode.Q))
                        cast = null;
                    else if (Pressed(KeyCode.Return))
                        ConfirmCast();
                    else if (Pressed(KeyCode.Tab))
                        NextPage();
                    else
                    {
                        for (int slot = 0; slot < 5; slot++)
                            if (Pressed((KeyCode)((int)KeyCode.Alpha1 + slot)))
                                AddSlot(slot);
                    }
                }
                return;
            }

            Move();
            Aim();
            if (Pressed(KeyCode.E))
                Interact();
            if (Pressed(KeyCode.Q) && !seated)
            {
                castDirection = facing;
                cast = new Cast(progress.starter, Now);
                page = 0;
            }
            else if (AttackPressed() && !seated && Now >= attackReadyAt)
            {
                attackReadyAt = Now + .35;
                Fire(new Cast(progress.starter, Now), facing);
            }
        }

        private void Move()
        {
            var movement = new Vector3(
                (Held(KeyCode.D) ? 1 : 0) - (Held(KeyCode.A) ? 1 : 0), 0,
                (Held(KeyCode.W) ? 1 : 0) - (Held(KeyCode.S) ? 1 : 0));
            if (movement.sqrMagnitude == 0)
                return;

            seated = false;
            var position = player.position + movement.normalized * (5.5f * Time.deltaTime);
            player.position = new Vector3(Mathf.Clamp(position.x, -11, 11), 1, Mathf.Clamp(position.z, -11, 11));
        }

        private void Aim()
        {
            var ray = view.ScreenPointToRay(Pointer());
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance))
            {
                var delta = ray.GetPoint(distance) - player.position;
                delta.y = 0;
                if (delta.sqrMagnitude > .08f)
                    facing = delta.normalized;
            }
        }

        private void LateUpdate()
        {
            if (player != null)
                Follow();
        }

        private void Follow()
        {
            view.transform.position = player.position + new Vector3(0, 11, -10);
            view.transform.LookAt(player.position + Vector3.forward * 2);
        }

        private Station Nearest()
        {
            return stations.Where(station => FlatDistance(station.position, player.position) <= Reach)
                .OrderBy(station => FlatDistance(station.position, player.position)).FirstOrDefault();
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private void Interact()
        {
            var station = Nearest();
            if (station == null)
                return;

            switch (station.feature)
            {
                case Feature.Oak:
                    progress.wood++;
                    Gather(station, "Wood", "bark", "split");
                    break;
                case Feature.Ore:
                    progress.ore++;
                    Gather(station, "Iron ore", "iron", "crack");
                    break;
                case Feature.Bench:
                    if (progress.chair)
                        Say("The chair is beside the workbench.");
                    else if (progress.wood >= 2)
                    {
                        progress.wood -= 2;
                        progress.chair = true;
                        BuildChair(true);
                        Say("Crafted a chair.");
                    }
                    else
                        Say("A chair needs 2 wood.");
                    break;
                case Feature.Beekeeper:
                    Talk();
                    break;
                case Feature.Fire:
                    Discover("fire");
                    break;
                case Feature.Throw:
                    Discover("throw");
                    break;
                case Feature.Cube:
                    Discover("cube");
                    break;
                case Feature.Chair:
                    if (seatMotion != null)
                        StopCoroutine(seatMotion);
                    seated = !seated;
                    player.position = chairPosition + Vector3.up * (seated ? .92f : 1f)
                        + Vector3.forward * (seated ? .1f : 1f);
                    Say(seated ? "Seated. Press E or move to get up." : "Stood up.");
                    if (seated && progress.starter == "bounce")
                        seatMotion = StartCoroutine(SpringSeat());
                    break;
            }
            Save();
        }

        private System.Collections.IEnumerator SpringSeat()
        {
            Vector3 rest = player.position;
            float elapsed = 0;
            while (seated && elapsed < .45f)
            {
                player.position = rest + Vector3.up * (Mathf.Sin(elapsed / .45f * Mathf.PI) * .55f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (seated)
                player.position = rest;
            seatMotion = null;
        }

        private void Talk()
        {
            if (progress.quest == 0)
            {
                progress.quest = 1;
                Say("Beekeeper quest: bring 2 wood to repair the hive.");
            }
            else if (progress.quest == 1 && progress.wood >= 2)
            {
                progress.wood -= 2;
                progress.quest = 2;
                Learn("honey");
                Learn("swarm");
                Say("Hive repaired. Learned Honey and Swarm.");
            }
            else
                Say(progress.quest == 1 ? "The hive still needs 2 wood." : "The hive is safe. Thank you.");
        }

        private void Gather(Station station, string resource, params string[] pool)
        {
            string[] available = pool.Where(word => !progress.learned.Contains(word)).ToArray();
            string learned = "";
            if (available.Length > 0 && UnityEngine.Random.value < .65f)
            {
                learned = available[UnityEngine.Random.Range(0, available.Length)];
                Learn(learned);
            }
            Say(learned.Length == 0 ? $"+1 {resource}" : $"+1 {resource}. Learned {WordBank.Display(learned)}.");

            bool cube = progress.starter == "cube";
            var part = Block(resource, cube ? PrimitiveType.Cube : PrimitiveType.Sphere,
                station.position + Vector3.up * .85f, Vector3.one * .35f,
                station.feature == Feature.Oak ? new Color(.66f, .43f, .25f) : Color.gray);
            Vector3 direction = (player.position - station.position).normalized;
            direction.y = 0;
            pieces.Add(new LoosePiece
            {
                body = part,
                velocity = direction * (progress.starter == "throw" ? 6 : 2) + Vector3.up * 3,
                bounces = progress.starter == "bounce" ? 3 : 0
            });
        }

        private void Discover(string word)
        {
            Say(Learn(word) ? $"Discovered {WordBank.Display(word)}." : $"You already know {WordBank.Display(word)}.");
        }

        private bool Learn(string word)
        {
            if (!bank.Contains(word) || word == progress.starter || progress.learned.Contains(word))
                return false;
            progress.learned.Add(word);
            return true;
        }

        private void Say(string message)
        {
            feedback = message;
            feedbackUntil = Now + 4;
        }

        private List<string> Choices()
        {
            return progress.learned.Where(word => !cast.Words.Contains(word))
                .OrderBy(bank.Group).ThenBy(word => word).ToList();
        }

        private int PageCount(List<string> choices) => Mathf.Max(1, (choices.Count + 4) / 5);

        private void NextPage()
        {
            page = (page + 1) % PageCount(Choices());
        }

        private void AddSlot(int slot)
        {
            var choices = Choices();
            int index = page * 5 + slot;
            if (index < choices.Count && cast.Append(choices[index], Now))
                page = Mathf.Min(page, PageCount(Choices()) - 1);
        }

        private void ConfirmCast()
        {
            if (cast.Remaining(Now) == 0 || !cast.Ready)
                return;
            Fire(cast, castDirection);
            Say($"Cast {cast.Preview}.");
            cast = null;
        }

        private void Fire(Cast spell, Vector3 direction)
        {
            bool burning = spell.Words.Contains("fire");
            bool iron = spell.Words.Contains("iron");
            bool thrown = spell.Words.Contains("throw");
            bool bouncing = spell.Words.Contains("bounce");
            var colour = burning ? new Color(1, .32f, .06f) : iron ? new Color(.65f, .72f, .8f)
                : new Color(.45f, .82f, 1);
            var shape = spell.Words.Contains("cube") ? PrimitiveType.Cube : PrimitiveType.Sphere;
            var body = Block("Spell", shape, player.position + direction * .65f, Vector3.one * .48f, colour);
            projectiles.Add(new Projectile
            {
                body = body,
                direction = direction,
                damage = burning ? 40 : iron ? 32 : 20,
                ricochets = bouncing ? 2 : 0,
                speed = thrown ? 21 : 14
            });
        }

        private void TickProjectiles()
        {
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var shot = projectiles[i];
                Vector3 start = shot.body.position;
                Vector3 end = start + shot.direction * (shot.speed * Time.deltaTime);
                Vector3 travel = end - start;
                float along = travel.sqrMagnitude > 0
                    ? Mathf.Clamp01(Vector3.Dot(target.position - start, travel) / travel.sqrMagnitude) : 0;
                bool hit = targetHealth > 0 && (start + travel * along - target.position).sqrMagnitude < .7f;
                if (hit)
                {
                    targetHealth = Mathf.Max(0, targetHealth - shot.damage);
                    Say($"Training dummy hit for {shot.damage}.");
                    if (targetHealth == 0)
                    {
                        target.gameObject.SetActive(false);
                        targetResetAt = Now + 3;
                    }
                }

                bool edgeX = Mathf.Abs(end.x) > 12;
                bool edgeZ = Mathf.Abs(end.z) > 12;
                if ((edgeX || edgeZ) && shot.ricochets > 0)
                {
                    if (edgeX)
                        shot.direction.x *= -1;
                    if (edgeZ)
                        shot.direction.z *= -1;
                    shot.ricochets--;
                    end.x = Mathf.Clamp(end.x, -12, 12);
                    end.z = Mathf.Clamp(end.z, -12, 12);
                }
                shot.life -= Time.deltaTime;
                if (hit || shot.life <= 0 || Mathf.Abs(end.x) > 12 || Mathf.Abs(end.z) > 12)
                {
                    Destroy(shot.body.gameObject);
                    projectiles.RemoveAt(i);
                }
                else
                    shot.body.position = end;
            }
        }

        private void TickPieces()
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var piece = pieces[i];
                piece.life -= Time.deltaTime;
                if (piece.life <= 0)
                {
                    Destroy(piece.body.gameObject);
                    pieces.RemoveAt(i);
                    continue;
                }

                if (piece.velocity.sqrMagnitude == 0)
                    continue;

                piece.velocity += Vector3.down * (12 * Time.deltaTime);
                var position = piece.body.position + piece.velocity * Time.deltaTime;
                if (position.y <= .18f)
                {
                    position.y = .18f;
                    piece.velocity = piece.bounces-- > 0
                        ? new Vector3(piece.velocity.x * .65f, -piece.velocity.y * .65f, piece.velocity.z * .65f)
                        : Vector3.zero;
                }
                piece.body.position = position;
            }
        }

        private void OnGUI()
        {
            if (player == null)
                return;
            if (hud == null)
            {
                hud = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                title = new GUIStyle(hud) { fontSize = 20, fontStyle = FontStyle.Bold };
            }

            GUI.Box(new Rect(12, 12, 380, 119), "");
            GUI.Label(new Rect(24, 18, 350, 30), "Wordbound  /  " + WordBank.Display(progress.starter), title);
            GUI.Label(new Rect(24, 51, 350, 24),
                $"Wood {progress.wood}   Ore {progress.ore}   Learned {progress.learned.Count}", hud);
            string quest = progress.quest == 0 ? "Speak to the beekeeper" :
                progress.quest == 1 ? "Bring 2 wood to the beekeeper" : "Hive repaired";
            GUI.Label(new Rect(24, 75, 350, 23), quest, hud);
            GUI.Label(new Rect(24, 99, 350, 23), $"Training dummy {targetHealth} / 100", hud);

            if (cast != null)
            {
                DrawWheel();
                return;
            }

            foreach (Station station in stations)
                WorldLabel(station.position + Vector3.up * (station.feature == Feature.Oak ? 3.8f : 1.9f), station.label);
            if (targetHealth > 0)
                WorldLabel(target.position + Vector3.up * 1.3f, "Training dummy");

            Station closest = Nearest();
            if (closest != null)
                CentreLabel(Screen.height - 86, $"E  {closest.label}");
            if (Now < feedbackUntil)
                CentreLabel(Screen.height - 57, feedback);
            CentreLabel(Screen.height - 29, "WASD Move   |   Mouse Aim   |   Left click Attack   |   Q Cast");
        }

        private void WorldLabel(Vector3 position, string label)
        {
            Vector3 screen = view.WorldToScreenPoint(position);
            if (screen.z > 0)
            {
                float width = hud.CalcSize(new GUIContent(label)).x + 14;
                GUI.Box(new Rect(screen.x - width / 2, Screen.height - screen.y - 12, width, 24), label);
            }
        }

        private void CentreLabel(float y, string label)
        {
            float width = hud.CalcSize(new GUIContent(label)).x + 24;
            GUI.Box(new Rect((Screen.width - width) / 2, y, width, 25), label);
        }

        private void DrawWheel()
        {
            float x = Screen.width / 2f;
            float y = Screen.height - 109;
            float radiusX = Mathf.Min(225, Screen.width / 2f - 58);
            const float radiusY = 118;
            var choices = Choices();
            int count = Mathf.Min(5, choices.Count - page * 5);
            for (int slot = 0; slot < count; slot++)
            {
                float angle = Mathf.PI * (.10f + .80f * (1 - slot / 4f));
                string word = choices[page * 5 + slot];
                var bounds = new Rect(x + Mathf.Cos(angle) * radiusX - 46,
                    y - Mathf.Sin(angle) * radiusY - 15, 92, 30);
                var content = new GUIContent($"{slot + 1} {WordBank.Display(word)}", bank.Group(word));
                if (GUI.Button(bounds, content))
                {
                    AddSlot(slot);
                    return;
                }
            }

            CentreLabel(y - 27, string.Join(" + ", cast.Words.Select(WordBank.Display)));
            CentreLabel(y, $"{cast.Remaining(Now):0.00}s   |   {cast.Preview}");
            if (choices.Count == 0)
                CentreLabel(y - 75, "Discover more words in the clearing.");

            GUI.enabled = PageCount(choices) > 1;
            if (GUI.Button(new Rect(x - 156, y + 34, 100, 30), $"Tab {page + 1}/{PageCount(choices)}"))
                NextPage();
            GUI.enabled = cast.Ready && cast.Remaining(Now) > 0;
            bool confirm = GUI.Button(new Rect(x - 51, y + 34, 102, 30), "Cast [Enter]");
            GUI.enabled = true;
            bool cancel = GUI.Button(new Rect(x + 56, y + 34, 100, 30), "Cancel [Esc]");
            if (confirm)
                ConfirmCast();
            else if (cancel)
                cast = null;
        }

        private void OnDestroy()
        {
            foreach (var material in materials.Values)
                Destroy(material);
        }

#if ENABLE_INPUT_SYSTEM
        private static UnityEngine.InputSystem.Controls.KeyControl Control(KeyCode key)
        {
            if (Keyboard.current == null)
                return null;
            string name = key.ToString();
            if (name.StartsWith("Alpha", StringComparison.Ordinal))
                name = "Digit" + name.Substring(5);
            if (key == KeyCode.Return)
                name = "Enter";
            return Enum.TryParse(name, out Key inputKey) ? Keyboard.current[inputKey] : null;
        }

        private static bool Held(KeyCode key) => Control(key)?.isPressed ?? false;
        private static bool Pressed(KeyCode key) => Control(key)?.wasPressedThisFrame ?? false;
        private static bool AttackPressed() => Mouse.current?.leftButton.wasPressedThisFrame ?? false;
        private static Vector2 Pointer() => Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
#else
        private static bool Held(KeyCode key) => Input.GetKey(key);
        private static bool Pressed(KeyCode key) => Input.GetKeyDown(key);
        private static bool AttackPressed() => Input.GetMouseButtonDown(0);
        private static Vector2 Pointer() => Input.mousePosition;
#endif
    }
}
