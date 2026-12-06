using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Interaction = Wordbound.WordBank.Interaction;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Wordbound
{
    public sealed partial class WordboundPrototype : MonoBehaviour
    {
        private const string SaveKey = "Wordbound.Prototype.v1";
        private const float Reach = 2.5f;
        private const float CityAimDistance = 52f;

        [SerializeField] private bool medievalLane;
        [SerializeField] private bool storybook;
        private CharacterController laneController;
        private MedievalCity city;
        private Vector3 SpawnPosition => storybook ? GroundedAt(transform.position, 1) :
            medievalLane ? transform.position + Vector3.up : Vector3.up;
        private Vector3 GroundedAt(Vector3 position, float height = 0)
        {
            position.y = (storybook && city != null ? city.GroundHeight(position) : 0f) + height;
            return position;
        }
        private Vector3 WordBookPosition => storybook ? city.Landmark("Spellbook clearing") : medievalLane
            ? new Vector3(-2.65f, 0, 3.4f) : new Vector3(-1.9f, 0, .9f);

        private readonly List<Projectile> projectiles = new List<Projectile>();
        private readonly List<LoosePiece> pieces = new List<LoosePiece>();
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private Progress progress;
        private WordBank bank;
        private Camera view;
        private float cameraYaw;
        private float cameraPitch;
        private float followCameraDistance;
        private readonly RaycastHit[] cameraObstructions = new RaycastHit[16];
        private static readonly float[] CameraEscapeAngles = { -30f, 30f, -65f, 65f, -110f, 110f, 180f };
        private Vector2 lastOrbitPointer;
        private bool cameraOrbiting;
        private Mesh treeSketchMesh;
        private readonly List<Transform> treeSketches = new List<Transform>();
        private Transform world;
        private Transform player;
        private WordboundTravellerModel travellerModel;
        private bool travellerMoving;
        private bool travellerRunning;
        private float jumpVelocity;
        private string[] queuedCast;
        private bool CastQueued => queuedCast != null && queuedCast.Length > 0;
        private Vector3 queuedDirection;
        private Vector3 queuedAim;
        private Transform queuedTarget;
        private double releaseCastAt;
        private Transform target;
        private Transform beekeeper;
        private Transform castTarget;
        private double beekeeperReactionUntil;
        private Vector3 facing = Vector3.forward;
        private Cast cast;
        private string[] activeSpell;
        private Vector3 castDirection;
        private Vector3 castPoint;
        private int page;
        private const int CloudSlots = 9;
        private bool spellbookOpen;
        private Vector2 spellbookScroll;
        private int targetHealth = 100;
        private double targetResetAt;
        private double attackReadyAt;
        private string feedback = "";
        private double feedbackUntil;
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
            public TeleportArrival arrival;
            public Vector3 origin;
            public bool animal;
            public bool fallingAnimal;
            public bool lightning;
            public Transform lockedTarget;
            public WordboundAnimalSketch animalSketch;
            public Vector3 swordTipAxis;
            public WordBank.Interaction element;
            public Transform groundedAnimalVisual;
            public float animalSole;
            public float age;
            public float radius;
            public WordBank.Interaction[] movement;
            public WordBank.Interaction[] impacts;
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
            // Older copies of the street scene can lack the serialized environment flag.
            medievalLane |= storybook || gameObject.scene.name == "MedievalLane";
            var text = Resources.Load<TextAsset>("Wordbound_Word_List");
            var interactions = Resources.Load<TextAsset>("Wordbound_Interactions");
            if (text == null || interactions == null)
            {
                Debug.LogError("Wordbound needs both its word list and interaction catalogue.");
                enabled = false;
                return;
            }
            try
            {
                bank = new WordBank(text.text, interactions.text);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is FormatException)
            {
                Debug.LogError(exception.Message);
                enabled = false;
                return;
            }
            Load();
            activeSpell = new[] { progress.starter };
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

            if (progress == null)
                progress = new Progress();
            if (progress.learned == null)
                progress.learned = new List<string>();
            progress.learned = progress.learned.Where(word => !string.IsNullOrEmpty(word)
                && bank.Contains(word)).Distinct().ToList();

            progress.disabledWords = (progress.disabledWords ?? new List<string>())
                .Where(progress.learned.Contains).Distinct().ToList();

            var words = bank.Words;
            var candidates = words.Length > 1 ? words.Where(word => word != progress.starter).ToArray() : words;
            progress.starter = candidates[UnityEngine.Random.Range(0, candidates.Length)];
            Save();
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
            var renderer = body.GetComponent<Renderer>();
            renderer.sharedMaterial = VisualMaterial(colour, renderer.sharedMaterial);
            return body.transform;
        }

        private Material VisualMaterial(Color colour, Material template)
        {
            if (!materials.TryGetValue(colour, out Material material))
            {
                material = new Material(template) { color = colour };
                materials.Add(colour, material);
            }
            return material;
        }

        private void BuildWorld()
        {
            world = new GameObject(medievalLane ? "Medieval Lane gameplay" : "Wordbound clearing").transform;
            world.SetParent(transform);
            player = Block("Player", PrimitiveType.Capsule, SpawnPosition, new Vector3(.7f, .78f, .7f),
                new Color(.2f, .68f, .85f));
            LoadAppearance();
            if (medievalLane)
            {
                cameraYaw = transform.eulerAngles.y;
                facing = transform.forward;
                laneController = player.gameObject.AddComponent<CharacterController>();
                laneController.height = 1.8f / player.localScale.y;
                laneController.radius = .29f / player.localScale.x;
                laneController.stepOffset = .15f;
            }
            view = Camera.main;
            if (view == null)
            {
                view = new GameObject("Wordbound camera").AddComponent<Camera>();
                view.transform.SetParent(world);
                view.tag = "MainCamera";
            }
            view.fieldOfView = 54;
            view.clearFlags = CameraClearFlags.SolidColor;
            if (!medievalLane)
                view.backgroundColor = new Color(.38f, .39f, .34f);
            if (!storybook && FindObjectOfType<Light>() == null)
            {
                var lamp = new GameObject("Sun").AddComponent<Light>();
                lamp.type = LightType.Directional;
                lamp.intensity = 1.1f;
                lamp.transform.SetParent(world);
                lamp.transform.rotation = Quaternion.Euler(42, -32, 0);
            }

            if (!medievalLane)
            {
                BuildWoodland();
                Tree(new Vector3(-7, 0, -3), "oak", 3.65f, 3.5f);
                DrawPropSketch("Iron outcrop", "ore", new Vector3(7, 0, -3), 1.1f, 2.4f);
                DrawPropSketch("Campfire", "campfire", new Vector3(-4, 0, 8), 1f, 1.45f);
            }
            else
            {
                city = world.gameObject.AddComponent<MedievalCity>();
                city.Initialise(view, player.position,
                    (animal, damage) => TakeWorldDamage(damage, $"A {animal} drove you back to the lane entrance."),
                    storybook);
            }

            if (storybook)
            {
                player.position = SpawnPosition;
                travellerModel?.SetGroundSurface(city.WalkingSurfaceHeight);
            }

            var keeperPosition = storybook ? city.Landmark("Beekeeper yard") : medievalLane ? new Vector3(3, 0, 7) : new Vector3(7.5f, 0, 4);
            beekeeper = new GameObject("Beekeeper").transform;
            beekeeper.SetParent(world, false);
            beekeeper.position = keeperPosition + Vector3.up;
            PlaceProp("Beekeeper sketch", "Beekeeper", "beekeeper", beekeeper, keeperPosition, 1.95f, 1.4f, 24f);
            PlaceProp("Beehive", "Beehive", "hive", world, GroundedAt(keeperPosition + new Vector3(1.05f, 0, .8f)), .95f, 1.1f, 24f);
            if (storybook)
                PlaceProp("Second beehive", "Beehive", "hive", world, city.Landmark("Beekeeper yard", -1.45f, 2f), .95f, 1.1f, 40f);
            PlaceProp("Magic spellbook", "Spellbook", "spellbook", world, WordBookPosition, 1.2f, 1.45f, -18f);

            target = new GameObject("Training dummy").transform;
            target.SetParent(world, false);
            target.position = TargetHome;
            PlaceProp("Dummy sketch", "TrainingDummy", "dummy", target, TargetHome - Vector3.up, 1.9f, 1.8f, -8f);
            Follow();
        }

        private void PlaceProp(string label, string modelName, string sketchName, Transform parent, Vector3 position,
            float height, float maxWidth, float yaw)
        {
            if (storybook && city.PlaceStorybookProp(modelName, parent, position))
                return;

            if (medievalLane)
            {
                RegisterLaneProp(label, modelName, sketchName, parent, position, height, maxWidth, yaw);
                return;
            }

            DrawPropSketch(label, sketchName, position, height, maxWidth)?.SetParent(parent, true);
        }

        private void Tree(Vector3 origin, string species, float height, float maxWidth)
        {
            DrawWoodlandSketch(WordBank.Display(species) + " sketch", "Plants/" + species, origin, height, maxWidth);
        }

        private Transform DrawWoodlandSketch(string name, string resource, Vector3 origin, float height, float maxWidth,
            bool facesPlayer = true, Quaternion rotation = default)
        {
            var texture = Resources.Load<Texture2D>(resource);
            return texture == null ? null : DrawSketch(name, texture, origin, height, maxWidth, facesPlayer, rotation, Color.white);
        }

        private Transform DrawSketch(string name, Texture2D texture, Vector3 origin, float height, float maxWidth,
            bool facesCamera, Quaternion rotation, Color tint)
        {
            if (treeSketchMesh == null)
            {
                treeSketchMesh = new Mesh { name = "Tree sketch quad" };
                treeSketchMesh.vertices = new[]
                {
                    new Vector3(-.5f, 0, 0), new Vector3(.5f, 0, 0),
                    new Vector3(-.5f, 1, 0), new Vector3(.5f, 1, 0)
                };
                treeSketchMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                treeSketchMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                treeSketchMesh.RecalculateBounds();
            }

            var tree = new GameObject(name);
            tree.transform.SetParent(world, false);
            tree.transform.position = origin;
            if (facesCamera)
                treeSketches.Add(tree.transform);
            else
                tree.transform.rotation = rotation;
            float aspect = texture.width / (float)texture.height;
            float width = Mathf.Min(height * aspect, maxWidth);
            tree.transform.localScale = new Vector3(width, width / aspect, 1);
            tree.AddComponent<MeshFilter>().sharedMesh = treeSketchMesh;
            SetWoodlandMaterial(tree, texture, tint);
            return tree.transform;
        }

        private void StartPlayerCast(string[] words, Vector3 direction, Vector3 point, Transform lockedTarget)
        {
            if (travellerModel == null)
            {
                Fire(words, direction, point, lockedTarget);
                return;
            }
            queuedCast = words;
            queuedDirection = direction;
            queuedAim = point;
            queuedTarget = lockedTarget;
            releaseCastAt = Now + travellerModel.CastReleaseDelay;
            BeginAttackFacing(direction, point, lockedTarget);
            travellerModel.BeginCast();
        }

        private double meleeStrikeAt = double.PositiveInfinity;
        private Transform attackFacingTarget;
        private Vector3 attackFacingPoint, attackFacingDirection;

        private void BeginAttackFacing(Vector3 direction, Vector3 point, Transform lockedTarget)
        {
            attackFacingTarget = lockedTarget;
            attackFacingPoint = point;
            attackFacingDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        }

        private Vector3 ReadAttackFacing()
        {
            if (IsSpellTargetActive(attackFacingTarget))
                attackFacingPoint = SpellTargetPoint(attackFacingTarget);
            if (attackFacingDirection.sqrMagnitude < .001f)
                return facing;

            Vector3 direction = Vector3.ProjectOnPlane(attackFacingPoint - player.position, Vector3.up);
            return direction.sqrMagnitude > .08f ? direction.normalized : attackFacingDirection;
        }

        private void TurnDuringAttack()
        {
            if (travellerModel == null || !travellerModel.IsActing)
                return;

            Vector3 aim = ReadAttackFacing();
            float armYaw = jumpVelocity == 0 ? travellerModel.AttackArmYaw(player) : 0f;
            Vector3 aligned = Quaternion.AngleAxis(-armYaw, Vector3.up) * aim;
            float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            float desired = Mathf.Atan2(aligned.x, aligned.z) * Mathf.Rad2Deg;
            float angle = Mathf.MoveTowardsAngle(yaw, desired, 1080f * Time.unscaledDeltaTime);
            facing = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
        }

        private void StartPlayerMelee()
        {
            if (jumpVelocity != 0 || travellerModel == null || !travellerModel.BeginMelee())
                return;

            ReadSpellAim(out Vector3 direction, out Vector3 point, out Transform selected);
            BeginAttackFacing(direction, point, selected);
            meleeStrikeAt = Now + travellerModel.MeleeContactDelay;
        }

        private void TickPlayerMelee()
        {
            if (Now < meleeStrikeAt)
                return;

            meleeStrikeAt = double.PositiveInfinity;
            Transform victim = null;
            float nearest = 1.85f;
            Vector3 aim = ReadAttackFacing();
            foreach (var candidate in ActiveSpellTargets())
            {
                if (!IsSpellTargetActive(candidate))
                    continue;
                var point = SpellTargetPoint(candidate);
                Vector3 delta = point - player.position;
                if (Mathf.Abs(delta.y) > 1.2f)
                    continue;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance > nearest || Vector3.Dot(aim, delta) < distance * .5f ||
                    Physics.Linecast(player.position, point, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                    continue;

                nearest = distance;
                victim = candidate;
            }

            if (victim != null)
            {
                HitSpellTarget(victim, new Projectile
                {
                    direction = aim, damage = 12, impacts = System.Array.Empty<WordBank.Interaction>()
                }, SpellTargetPoint(victim));
                Say($"Melee hit {victim.name}.");
            }
        }

        private Transform DrawPropSketch(string name, string resource, Vector3 position, float height, float maxWidth)
        {
            return DrawWoodlandSketch(name, "Props/" + resource, position, height, maxWidth);
        }

        private void Update()
        {
            travellerMoving = false;
            if (UpdateAppearanceMenu())
                return;
            UpdateCameraOrbit();
            bool acting = travellerModel != null && travellerModel.IsActing;
            bool canMove = !spellbookOpen && cast == null && !Pressed(KeyCode.B) && !acting;
            Move(canMove);
            if (CastQueued && Now >= releaseCastAt)
            {
                var words = queuedCast;
                queuedCast = null;
                Fire(words, queuedDirection, queuedAim, queuedTarget);
            }
            TickPlayerMelee();
            TickProjectiles();
            TickPieces();
            TickSummons();
            TickFields();
            TickTraining();
            if (targetHealth == 0 && Now >= targetResetAt)
            {
                targetHealth = 100;
                target.position = TargetHome;
                dummyAttackAt = Now + 1;
                restrainedUntil = 0;
                burnUntil = 0;
                burnDamage = 0;
                markedUntil = 0;
                target.gameObject.SetActive(true);
            }

            if (spellbookOpen)
            {
                if (Pressed(KeyCode.B) || Pressed(KeyCode.Escape))
                    spellbookOpen = false;
                return;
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
                    if (Pressed(KeyCode.B))
                    {
                        cast = null;
                        spellbookOpen = true;
                    }
                    else if (Pressed(KeyCode.Escape) || Pressed(KeyCode.Q))
                        cast = null;
                    else if (Pressed(KeyCode.Space))
                        ConfirmCast();
                    else if (Pressed(KeyCode.Tab))
                        NextPage(Held(KeyCode.LeftShift) || Held(KeyCode.RightShift) ? -1 : 1);
                    else
                    {
                        for (int slot = 0; slot < CloudSlots; slot++)
                            if (Pressed((KeyCode)((int)KeyCode.Alpha1 + slot)))
                                AddSlot(slot);
                    }
                }
                return;
            }

            if (Pressed(KeyCode.B))
            {
                spellbookOpen = true;
                return;
            }

            if (Pressed(KeyCode.E))
                ReadWordBook();
            if (Pressed(KeyCode.F) && !CastQueued && !acting)
                StartPlayerMelee();
            else if (Pressed(KeyCode.Q) && !CastQueued && !acting)
            {
                ReadSpellAim(out castDirection, out castPoint, out castTarget);
                cast = new Cast(Now);
                page = 0;
            }
            else if (AttackPressed() && !CastQueued && !acting && Now >= attackReadyAt)
            {
                attackReadyAt = Now + .35;
                ReadSpellAim(out Vector3 direction, out Vector3 point, out Transform selected);
                StartPlayerCast(activeSpell, direction, point, selected);
            }
        }

        private void Move(bool canMove)
        {
            var movement = canMove ? new Vector3(
                (Held(KeyCode.D) ? 1 : 0) - (Held(KeyCode.A) ? 1 : 0), 0,
                (Held(KeyCode.W) ? 1 : 0) - (Held(KeyCode.S) ? 1 : 0)) : Vector3.zero;

            var previous = player.position;
            var next = previous;
            travellerRunning = Held(KeyCode.LeftShift) || Held(KeyCode.RightShift);
            if (movement.sqrMagnitude > 0)
            {
                facing = Quaternion.Euler(0, cameraYaw, 0) * movement.normalized;
                float speed = travellerModel != null && !travellerRunning ? 3f : 5.5f;
                next = Bound(previous + facing * (speed * Time.deltaTime));
            }

            float floor = storybook ? GroundedAt(next, 1).y : SpawnPosition.y;
            float previousFloor = storybook ? GroundedAt(previous, 1).y : floor;
            bool grounded = jumpVelocity <= 0 &&
                ((jumpVelocity == 0 && previous.y <= previousFloor + .03f) ||
                 (laneController != null && laneController.isGrounded));
            if (canMove && travellerModel != null && grounded && Pressed(KeyCode.Space))
            {
                jumpVelocity = 5f;
                travellerModel.BeginJump();
            }

            float elapsed = Time.deltaTime;
            if (!grounded || jumpVelocity > 0)
            {
                float falling = previous.y + (jumpVelocity - 6f * elapsed) * elapsed;
                next.y = storybook ? falling : Mathf.Max(floor, falling);
                jumpVelocity -= 12f * elapsed;
            }

            else if (storybook)
                next.y -= 2.5f * elapsed;

            var collisions = CollisionFlags.None;
            if (laneController != null)
                collisions = laneController.Move(next - previous);
            else
                player.position = next;

            if ((jumpVelocity <= 0 && ((collisions & CollisionFlags.Below) != 0 || (!storybook && next.y <= floor))) ||
                (jumpVelocity > 0 && (collisions & CollisionFlags.Above) != 0))
                jumpVelocity = 0;

            Vector3 travelled = player.position - previous;
            travellerMoving = travelled.x * travelled.x + travelled.z * travelled.z > .000001f;
        }

        private void ReadSpellAim(out Vector3 direction, out Vector3 point, out Transform selected)
        {
            PositionCamera();
            var ray = view.ScreenPointToRay(Pointer());
            selected = PickSpellTarget(ray);
            if (selected != null)
                point = SpellTargetPoint(selected);
            else if (storybook && Physics.Raycast(ray, out var terrainHit, 150f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                point = terrainHit.point;
            else if (new Plane(Vector3.up, new Vector3(0, GroundedAt(player.position).y, 0)).Raycast(ray, out float distance))
            {
                point = ray.GetPoint(distance);
            }
            else
            {
                Vector3 bearing = Vector3.ProjectOnPlane(ray.direction, Vector3.up).normalized;
                point = player.position + bearing * 20;
            }

            Vector3 delta = Vector3.ProjectOnPlane(point - player.position, Vector3.up);
            direction = delta.sqrMagnitude > .08f ? delta.normalized : facing;
            if (city != null && delta.sqrMagnitude > CityAimDistance * CityAimDistance)
            {
                point = player.position + direction * CityAimDistance;
                point = GroundedAt(point);
            }
        }

        private bool IsSpellTargetActive(Transform candidate) =>
            candidate != null && (candidate == beekeeper || (candidate == target && targetHealth > 0) ||
                city?.FindWildAnimal(candidate)?.Health > 0);

        private Vector3 SpellTargetPoint(Transform candidate) =>
            candidate.position + (city?.FindWildAnimal(candidate) != null
                ? Vector3.up * (.56f * candidate.lossyScale.y) : Vector3.zero);

        private IEnumerable<Transform> ActiveSpellTargets()
        {
            if (targetHealth > 0)
                yield return target;
            yield return beekeeper;
            if (city != null)
                foreach (var animal in city.WildTargets)
                    if (IsSpellTargetActive(animal))
                        yield return animal;
        }

        private Transform PickSpellTarget(Ray ray)
        {
            Transform nearest = null;
            float closest = float.PositiveInfinity;
            foreach (Transform candidate in ActiveSpellTargets())
            {
                bool wild = city?.FindWildAnimal(candidate) != null;
                var size = wild ? new Vector3(1.8f, 1.15f, 1.8f) * candidate.lossyScale.y
                    : new Vector3(1.45f, 2f, 1.45f);
                if (!new Bounds(SpellTargetPoint(candidate), size).IntersectRay(ray, out float distance) ||
                    distance >= closest || (wild && FlatDistance(player.position, candidate.position) > CityAimDistance))
                    continue;
                nearest = candidate;
                closest = distance;
            }
            return nearest;
        }

        private Transform FindSpellTargetNear(Vector3 point, float radius)
        {
            Transform nearest = null;
            foreach (var candidate in ActiveSpellTargets())
            {
                float distance = FlatDistance(point, candidate.position);
                if (distance > radius)
                    continue;
                radius = distance;
                nearest = candidate;
            }
            return nearest;
        }

        private void LateUpdate()
        {
            if (player != null)
                Follow();
            if (city != null)
                city.Stream(player.position, view);
            UpdateLanePropStreaming();
        }

        private void Follow()
        {
            TurnDuringAttack();
            player.rotation = Quaternion.LookRotation(facing, Vector3.up);
            PositionCamera();
            travellerModel?.Animate(travellerMoving, travellerRunning, jumpVelocity != 0);
            foreach (var sketch in treeSketches)
                FaceSketchTowardsCamera(sketch, view.transform.position);
            foreach (var shot in projectiles)
            {
                if (shot.animalSketch != null)
                    shot.animalSketch.Animate(view.transform.position, shot.direction, !shot.fallingAnimal);
                if (shot.groundedAnimalVisual != null)
                    SeatSummonedAnimal(shot.groundedAnimalVisual, shot.animalSole);
            }
        }

        private void UpdateCameraOrbit()
        {
            if (!OrbitHeld() || spellbookOpen || cast != null)
            {
                cameraOrbiting = false;
                return;
            }

            Vector2 pointer = Pointer();
            if (cameraOrbiting)
            {
                Vector2 drag = pointer - lastOrbitPointer;
                cameraYaw = Mathf.Repeat(cameraYaw + drag.x * .25f, 360f);
                cameraPitch = Mathf.Clamp(cameraPitch - drag.y * .25f, -20f, 45f);
            }
            lastOrbitPointer = pointer;
            cameraOrbiting = true;
        }

        private void PositionCamera()
        {
            if (appearanceOpen)
            {
                PositionAppearanceCamera();
                return;
            }
            Vector3 pivot = player.position + Vector3.up * .55f;
            Quaternion orbit = Quaternion.Euler(cameraPitch, cameraYaw, 0);
            Vector3 offset = orbit * (medievalLane ? new Vector3(0, 1.6f, -3.65f) : new Vector3(0, 2.85f, -5.25f));
            if (medievalLane)
                offset = ResolveFollowCameraOffset(pivot, offset);
            view.transform.position = pivot + offset;
            view.transform.LookAt(pivot + orbit * (Vector3.forward * 3f), Vector3.up);
        }

        private Vector3 ResolveFollowCameraOffset(Vector3 pivot, Vector3 offset)
        {
            const float characterClearance = 1.45f;
            float desired = offset.magnitude;
            Vector3 direction = offset / desired;
            float clear = CameraClearDistance(pivot, direction, desired);
            if (clear < characterClearance)
            {
                // Try a higher angle first, then look around the obstruction from the side.
                Vector3 raised = (direction + Vector3.up * .85f).normalized;
                float raisedClear = CameraClearDistance(pivot, raised, desired);
                if (raisedClear > clear)
                {
                    direction = raised;
                    clear = raisedClear;
                }
                if (clear < characterClearance)
                    foreach (float angle in CameraEscapeAngles)
                    {
                        Vector3 side = Quaternion.AngleAxis(angle, Vector3.up) * (offset / desired);
                        float sideClear = CameraClearDistance(pivot, side, desired);
                        if (sideClear > clear)
                        {
                            direction = side;
                            clear = sideClear;
                        }
                        if (clear >= characterClearance)
                            break;
                    }
                if (clear < characterClearance)
                {
                    direction = Vector3.up;
                    clear = characterClearance;
                }
            }

            // Retract immediately for walls, then ease back out when the view clears.
            followCameraDistance = followCameraDistance <= 0f ? clear :
                Mathf.Min(clear, Mathf.MoveTowards(followCameraDistance, clear, Time.unscaledDeltaTime * 7f));
            followCameraDistance = Mathf.Max(characterClearance, followCameraDistance);
            return direction * followCameraDistance;
        }

        private float CameraClearDistance(Vector3 pivot, Vector3 direction, float distance)
        {
            int count = Physics.SphereCastNonAlloc(pivot, .18f, direction, cameraObstructions, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float clear = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = cameraObstructions[i];
                if (hit.transform != null && !hit.transform.IsChildOf(player))
                    clear = Mathf.Min(clear, Mathf.Max(0, hit.distance - .1f));
            }
            return clear;
        }

        internal static void FaceSketchTowardsCamera(Transform sketch, Vector3 cameraPosition)
        {
            Vector3 away = sketch.position - cameraPosition;
            away.y = 0;
            if (away.sqrMagnitude > .001f)
                sketch.rotation = Quaternion.LookRotation(away, Vector3.up);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private bool CanReachWordBook() => FlatDistance(WordBookPosition, player.position) <= Reach;

        private void ReadWordBook()
        {
            if (!CanReachWordBook())
                return;
            var unknown = bank.Words.Where(word => !progress.learned.Contains(word)).ToArray();
            if (unknown.Length == 0)
            {
                Say("You've learned every word in the book.");
                return;
            }

            var choices = unknown.Length > 1 ? unknown.Where(word => word != progress.starter).ToArray() : unknown;
            string word = choices[UnityEngine.Random.Range(0, choices.Length)];
            progress.learned.Add(word);
            Save();
            Say($"Learned {WordBank.Display(word)}. {Describe(bank.Interactions[word])}");
        }

        private void Say(string message)
        {
            feedback = message;
            feedbackUntil = Now + 4;
        }

        private List<string> Choices()
        {
            bool choosingOverride = cast.Words.LastOrDefault() == Cast.OverrideWord;
            var choices = progress.learned.Where(word => !progress.disabledWords.Contains(word))
                .Append(progress.starter).Distinct().Where(word => !cast.Words.Contains(word))
                .OrderBy(bank.Group).ThenBy(word => word).ToList();
            if (choosingOverride)
                return choices.Where(word => bank.MatchesMainWord(progress.starter, word)).ToList();
            if (!cast.Words.Contains(Cast.OverrideWord) && choices.Any(word => word != progress.starter &&
                bank.MatchesMainWord(progress.starter, word)))
                choices.Insert(0, Cast.OverrideWord);
            return choices;
        }

        private int PageCount(List<string> choices) => Mathf.Max(1, (choices.Count + CloudSlots - 1) / CloudSlots);

        private void NextPage(int step = 1)
        {
            int count = PageCount(Choices());
            page = (page + step + count) % count;
        }

        private void AddSlot(int slot)
        {
            var choices = Choices();
            int index = page * CloudSlots + slot;
            if (index < choices.Count && cast.Append(choices[index], Now))
                page = Mathf.Min(page, PageCount(Choices()) - 1);
        }

        private void ConfirmCast()
        {
            if (!cast.CanConfirm || cast.Remaining(Now) == 0)
                return;
            activeSpell = bank.ResolveSpell(progress.starter, cast.Words);
            StartPlayerCast(activeSpell, castDirection, castPoint, castTarget);
            Say("Equipped and cast " + string.Join(" + ", activeSpell.Select(WordBank.Display)) + ".");
            cast = null;
        }

        private void TickProjectiles()
        {
            float dt = Time.deltaTime;
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var shot = projectiles[i];
                Vector3 start = shot.body.position;
                shot.age += dt;
                Vector3 end = shot.fallingAnimal
                    ? start + Vector3.down * ((shot.speed + 16 * shot.age) * dt)
                    : Steer(shot, start, dt);
                float landing = GroundedAt(end, .65f).y;
                bool landed = shot.fallingAnimal && end.y <= landing;
                if (landed)
                    end.y = landing;
                Vector3 travel = end - start;
                Transform victim = FindProjectileVictim(shot, start, travel, out float along);
                bool hit = victim != null;
                float despawnDelay = 0;
                if (hit)
                {
                    Vector3 impactPoint = start + travel * along;
                    if (shot.animalSketch != null)
                        despawnDelay = shot.animalSketch.PlayImpactAttack(victim.position - start);
                    if (shot.lightning)
                        EmitLightning(shot.origin, impactPoint);
                    HitSpellTarget(victim, shot, impactPoint);
                }

                Vector3 bounded = Bound(end, 12);
                bool edgeX = end.x != bounded.x;
                bool edgeZ = end.z != bounded.z;
                bool bounced = false;
                if ((edgeX || edgeZ) && shot.ricochets > 0)
                {
                    if (edgeX)
                        shot.direction.x *= -1;
                    if (edgeZ)
                        shot.direction.z *= -1;
                    shot.ricochets--;
                    end = bounded;
                    edgeX = edgeZ = false;
                    bounced = true;
                }
                shot.life -= dt;
                if (hit || landed || shot.life <= 0 || edgeX || edgeZ)
                {
                    if (shot.arrival != null && !shot.arrival.resolved)
                    {
                        shot.arrival.resolved = true;
                        TeleportPlayer(hit ? start + travel * along : end);
                    }
                    Destroy(shot.body.gameObject, despawnDelay);
                    projectiles.RemoveAt(i);
                }
                else
                {
                    shot.body.position = end;
                    if (shot.swordTipAxis.sqrMagnitude > .001f)
                    {
                        Vector3 swordDirection = bounced ? shot.direction : travel;
                        if (!bounced && IsSpellTargetActive(shot.lockedTarget))
                            swordDirection = SpellTargetPoint(shot.lockedTarget) - end;
                        AimSword(shot.body, shot.swordTipAxis, swordDirection);
                    }
                    if (shot.animalSketch != null)
                    {
                        Transform prey = shot.lockedTarget != null ? shot.lockedTarget : target;
                        if (!shot.animalSketch.HasImpactAttack && IsSpellTargetActive(prey) && (prey.position - end).sqrMagnitude < 6.25f &&
                            Vector3.Dot(prey.position - end, shot.direction) > 0)
                            shot.animalSketch.Attack();

                    }
                    else if (shot.animal)
                        shot.body.rotation = Quaternion.LookRotation(shot.direction) *
                            Quaternion.Euler(0, 0, Mathf.Sin(shot.age * 24) * 9);
                }
            }
        }

        private Transform FindProjectileVictim(Projectile shot, Vector3 start, Vector3 travel, out float along)
        {
            float radius = .68f + shot.radius * .16f;
            if (IsSpellTargetActive(shot.lockedTarget))
                return PassesTarget(shot.lockedTarget, start, travel, radius, out along) ? shot.lockedTarget : null;

            Transform victim = null;
            along = float.PositiveInfinity;
            foreach (var candidate in ActiveSpellTargets())
            {
                if (!PassesTarget(candidate, start, travel, radius, out float candidateAlong) || candidateAlong >= along)
                    continue;
                along = candidateAlong;
                victim = candidate;
            }
            return victim;
        }

        private bool PassesTarget(Transform candidate, Vector3 start, Vector3 travel, float radius, out float along)
        {
            along = 0;
            if (!IsSpellTargetActive(candidate))
                return false;
            Vector3 centre = SpellTargetPoint(candidate);
            if (city?.FindWildAnimal(candidate) != null)
                radius *= Mathf.Max(.5f, candidate.lossyScale.y);
            if (travel.sqrMagnitude > 0)
                along = Mathf.Clamp01(Vector3.Dot(centre - start, travel) / travel.sqrMagnitude);
            return (start + travel * along - centre).sqrMagnitude < radius * radius;
        }

        private void HitSpellTarget(Transform victim, Projectile shot, Vector3 point, Interaction groundedPlant = null)
        {
            PlayCartoonImpact(shot.element, groundedPlant, point, shot.radius > 0 ? shot.radius : 1f, shot.animal);
            var vine = shot.impacts.FirstOrDefault(entry => entry.Word == "vine");
            if (vine != null)
                ShowVineEntanglement(victim, vine);

            if (victim == beekeeper)
            {
                beekeeperReactionUntil = Now + 2.5;
                return;
            }

            int damage = ApplyImpact(victim, shot, point);
            bool killed = DamageSpellTarget(victim, damage);
            if (shot.body != null)
                Say(killed ? $"{victim.name} defeated." : $"{shot.body.name} hit for {damage}.");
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
                float floor = GroundedAt(position, .18f).y;
                if (position.y <= floor)
                {
                    position.y = floor;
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
                if (storybook)
                    hud.normal.textColor = new Color(.98f, .96f, .89f);
                title = new GUIStyle(hud) { fontSize = 20, fontStyle = FontStyle.Bold };
            }

            if (appearanceOpen)
            {
                DrawAppearanceMenu();
                return;
            }

            GUI.Box(new Rect(12, 12, 380, 145), "");
            GUI.Label(new Rect(24, 18, 350, 30), "Wordbound  /  " + WordBank.Display(progress.starter), title);
            GUI.Label(new Rect(24, 51, 350, 24),
                $"Words {progress.learned.Count + (progress.learned.Contains(progress.starter) ? 0 : 1)}/{bank.Interactions.Count}", hud);
            var healthBar = new Rect(24, 78, 350, 22);
            Color previousColor = GUI.color;
            GUI.color = new Color(.19f, .12f, .12f);
            GUI.DrawTexture(healthBar, Texture2D.whiteTexture);
            GUI.color = new Color(.68f, .18f, .21f);
            GUI.DrawTexture(new Rect(healthBar.x, healthBar.y, healthBar.width * vitality / MaxVitality,
                healthBar.height), Texture2D.whiteTexture);
            GUI.color = previousColor;
            GUI.Label(new Rect(30, 77, 340, 23), $"Vitality {vitality}/{MaxVitality}", hud);
            GUI.Label(new Rect(24, 103, 350, 23), $"Ward {ward:0}   Dummy {targetHealth}", hud);
            GUI.Label(new Rect(24, 127, 350, 23),
                "Active spell: " + string.Join(" + ", activeSpell.Select(WordBank.Display)), hud);

            if (spellbookOpen)
            {
                DrawSpellbook();
                return;
            }

            if (Now < beekeeperReactionUntil)
                WorldLabel(beekeeper.position + Vector3.up * 1.3f, "You bastard! Mind the bees!");

            if (cast != null)
            {
                if (IsSpellTargetActive(castTarget))
                {
                    var wild = city?.FindWildAnimal(castTarget);
                    string label = wild == null ? castTarget.name : $"{castTarget.name}  {wild.Health}/{wild.MaxHealth}";
                    WorldLabel(SpellTargetPoint(castTarget) + Vector3.up * 1.1f, label);
                }
                DrawWheel();
                return;
            }

            if (FlatDistance(WordBookPosition, player.position) < 9)
                WorldLabel(WordBookPosition + Vector3.up * 1.5f, "Magic spellbook");
            if (targetHealth > 0)
                WorldLabel(target.position + Vector3.up * 1.3f, Now < markedUntil ? "Marked dummy" :
                    Now < restrainedUntil ? "Restrained dummy" : "Training dummy");

            if (CanReachWordBook())
                CentreLabel(Screen.height - 86, "E  Learn a random word");
            if (Now < feedbackUntil)
                CentreLabel(Screen.height - 57, feedback);
            string movement = travellerModel != null ? "WASD Move   |   Shift Run   |   Space Jump" : "WASD Move";
            CentreLabel(Screen.height - 29, movement + "   |   Mouse Aim   |   Left click Spell   |   F Melee   |   Q Cast   |   B Spellbook   |   C Appearance");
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
            float columnWidth = Mathf.Clamp((Screen.width - 32) / 3f, 80, 155);
            var choices = Choices();
            int count = Mathf.Min(CloudSlots, choices.Count - page * CloudSlots);
            for (int slot = 0; slot < count; slot++)
            {
                int row = slot / 3;
                int column = slot % 3;
                float stagger = (column == 1 ? -10 : 0) + (row == 1 ? 6 : 0);
                string word = choices[page * CloudSlots + slot];
                string description = word == Cast.OverrideWord
                    ? "Choose another word of the main word's type for this spell."
                    : Describe(bank.Interactions[word]);
                var content = new GUIContent($"{slot + 1} {WordBank.Display(word)}", description);
                float width = Mathf.Clamp(hud.CalcSize(content).x + 20, 64, columnWidth - 6);
                var bounds = new Rect(x + (column - 1) * columnWidth - width / 2,
                    y - 153 + row * 37 + stagger, width, 29);
                if (GUI.Button(bounds, content))
                {
                    AddSlot(slot);
                    return;
                }
            }

            string preview = cast.Preview;
            if (cast.CanConfirm)
            {
                string resolved = string.Join(" + ", bank.ResolveSpell(progress.starter, cast.Words).Select(WordBank.Display));
                if (preview != resolved)
                    preview += " → " + resolved;
            }
            CentreLabel(y - 27, preview.Length == 0 ? "Choose a word to start the spell" : preview);
            CentreLabel(y, $"{cast.Remaining(Now):0.00}s");
            if (choices.Count == 0)
                CentreLabel(y - 62, "No more enabled words. Manage known words in the spellbook [B].");
            else if (!string.IsNullOrEmpty(GUI.tooltip))
                CentreLabel(y - 192, GUI.tooltip);

            GUI.enabled = PageCount(choices) > 1;
            if (GUI.Button(new Rect(x - 156, y + 34, 100, 30), $"Tab {page + 1}/{PageCount(choices)}"))
                NextPage();
            GUI.enabled = cast.CanConfirm && cast.Remaining(Now) > 0;
            bool confirm = GUI.Button(new Rect(x - 51, y + 34, 102, 30), "Cast [Space]");
            GUI.enabled = true;
            bool cancel = GUI.Button(new Rect(x + 56, y + 34, 100, 30), "Cancel [Esc]");
            CentreLabel(y + 69, "Click a creature to lock a target");
            if (confirm)
                ConfirmCast();
            else if (cancel)
                cast = null;

            var click = Event.current;
            if (cast != null && click.type == EventType.MouseDown && click.button == 0)
            {
                var screen = new Vector2(click.mousePosition.x, Screen.height - click.mousePosition.y);
                Transform selected = PickSpellTarget(view.ScreenPointToRay(screen));
                if (selected != null)
                {
                    castTarget = selected;
                    castPoint = SpellTargetPoint(selected);
                    click.Use();
                }
            }
        }

        private void DrawSpellbook()
        {
            float width = Mathf.Min(560, Screen.width - 20);
            float height = Mathf.Min(560, Screen.height - 20);
            var panel = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
            GUILayout.BeginArea(panel, GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Spellbook", title);
            if (GUILayout.Button("Close [B / Esc]", GUILayout.Width(112)))
                spellbookOpen = false;
            GUILayout.EndHorizontal();

            GUILayout.Label($"Main word: {WordBank.Display(progress.starter)}");
            GUILayout.Label("Your main word replaces matching words. Add Override before a replacement.");
            GUILayout.Label("Tick a known word to show it in the casting cloud.");
            spellbookScroll = GUILayout.BeginScrollView(spellbookScroll);
            foreach (var group in progress.learned.OrderBy(bank.Group).ThenBy(word => word).GroupBy(bank.Group))
            {
                GUILayout.Label(group.Key, title);
                foreach (string word in group)
                {
                    bool shown = !progress.disabledWords.Contains(word);
                    var sketch = bank.IsNoun(word) ? NounSketch(word) : null;
                    GUILayout.BeginHorizontal();
                    if (sketch != null)
                    {
                        var preview = GUILayoutUtility.GetRect(30, 28, GUILayout.Width(30), GUILayout.Height(28));
                        GUI.DrawTexture(preview, sketch, ScaleMode.ScaleToFit);
                    }
                    bool show = GUILayout.Toggle(shown, new GUIContent(WordBank.Display(word),
                        Describe(bank.Interactions[word])), GUILayout.Height(sketch == null ? 20 : 28));
                    GUILayout.EndHorizontal();
                    if (show == shown)
                        continue;

                    if (show)
                        progress.disabledWords.Remove(word);
                    else
                        progress.disabledWords.Add(word);
                    Save();
                }
            }
            if (progress.learned.Count == 0)
                GUILayout.Label("Read the magic spellbook on the rock to learn words.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void OnDestroy()
        {
            if (treeSketchMesh != null)
                Destroy(treeSketchMesh);
            foreach (var mesh in woodlandMeshes)
                Destroy(mesh);
            if (lightningParticleMaterial != null)
                Destroy(lightningParticleMaterial);
            if (flameParticleMaterial != null)
                Destroy(flameParticleMaterial);
            foreach (var material in elementalMaterials.Values)
                Destroy(material);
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
            return Enum.TryParse(name, out Key inputKey) ? Keyboard.current[inputKey] : null;
        }

        private static bool Held(KeyCode key) => Control(key)?.isPressed ?? false;
        private static bool Pressed(KeyCode key) => Control(key)?.wasPressedThisFrame ?? false;
        private static bool AttackPressed() => Mouse.current?.leftButton.wasPressedThisFrame ?? false;
        private static bool OrbitHeld() => Mouse.current?.rightButton.isPressed ?? false;
        private static Vector2 Pointer() => Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
#else
        private static bool Held(KeyCode key) => Input.GetKey(key);
        private static bool Pressed(KeyCode key) => Input.GetKeyDown(key);
        private static bool AttackPressed() => Input.GetMouseButtonDown(0);
        private static bool OrbitHeld() => Input.GetMouseButton(1);
        private static Vector2 Pointer() => Input.mousePosition;
#endif
    }
}
