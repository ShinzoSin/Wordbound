using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Wordbound
{
    internal sealed class WordboundAnimalSketch : MonoBehaviour
    {
        private const int Columns = 36;
        private const int Rows = 18;
        // Keep the live model or illustration texture visible to Unity's unused-asset sweep.
        [SerializeField, HideInInspector] private Texture2D surfaceTexture;
        private Mesh mesh;
        private Vector3[] points;
        private float width;
        private float height;
        private Gait gait;
        private bool horse;
        private enum Gait { Run, Fly, Swim, Crawl, Hop }
        private bool facesRight = true;
        private float stride;
        private float runWeight;
        private float attackStart = float.NegativeInfinity;
        private AnimationClip locomotionClip;
        private AnimationClip attackClip;
        private AnimationClip activeClip;
        private PlayableGraph modelGraph;
        private AnimationPlayableOutput modelOutput;
        private AnimationClipPlayable modelPlayable;
        private Transform animalModel;
        private Transform modelAlignment;
        private Vector3 modelRestPosition;
        private Quaternion modelRestRotation;
        public bool HasImpactAttack => attackClip != null && modelGraph.IsValid();

        public bool Initialise(string animal, Color tint)
        {
            gait = GetGait(animal);
            horse = animal == "horse";
            if (TryLoadModel(animal, tint))
                return true;

            var material = Resources.Load<Material>("WordboundWolf");
            surfaceTexture = Resources.Load<Texture2D>(animal == "wolf" ? "WordboundWolf" : "Animals/" + animal);
            if (material == null || surfaceTexture == null)
                return false;
            float aspect = surfaceTexture.width / (float)surfaceTexture.height;
            height = Mathf.Min(1.25f, 2.2f / aspect);
            width = height * aspect;

            mesh = new Mesh { name = "Animal sketch deformation mesh" };
            mesh.MarkDynamic();
            points = new Vector3[(Columns + 1) * (Rows + 1)];
            var uv = new Vector2[points.Length];
            var normals = new Vector3[points.Length];
            var indices = new int[Columns * Rows * 6];
            for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Columns; x++)
            {
                int index = y * (Columns + 1) + x;
                uv[index] = new Vector2(x / (float)Columns, y / (float)Rows);
                normals[index] = Vector3.back;
                if (x == Columns || y == Rows)
                    continue;

                int next = index + Columns + 1;
                int triangle = (y * Columns + x) * 6;
                indices[triangle] = index;
                indices[triangle + 1] = next;
                indices[triangle + 2] = index + 1;
                indices[triangle + 3] = index + 1;
                indices[triangle + 4] = next;
                indices[triangle + 5] = next + 1;
            }
            FillPose(0, 0);
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.bounds = new Bounds(new Vector3(0, .6f, 0), new Vector3(3.5f, 2, .5f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap", surfaceTexture);
            properties.SetColor("_BaseColor", tint);
            renderer.SetPropertyBlock(properties);
            return true;
        }

        internal void FindLimbTips(System.Collections.Generic.List<Transform> tips)
        {
            if (animalModel == null)
                return;

            foreach (var bone in animalModel.GetComponentsInChildren<Transform>())
            {
                if (bone.childCount != 0)
                    continue;
                string name = bone.name;
                if (name.StartsWith("frontToe.", System.StringComparison.Ordinal) ||
                    name.StartsWith("rearToe.", System.StringComparison.Ordinal) ||
                    name.StartsWith("Leg_", System.StringComparison.Ordinal) ||
                    name.StartsWith("Claw_", System.StringComparison.Ordinal) ||
                    name.StartsWith("Arm_", System.StringComparison.Ordinal) ||
                    name.StartsWith("Wing_", System.StringComparison.Ordinal) ||
                    name.StartsWith("Wing.", System.StringComparison.Ordinal) ||
                    name.StartsWith("Fin_", System.StringComparison.Ordinal))
                    tips.Add(bone);
            }
        }

        public void Attack()
        {
            if (float.IsNegativeInfinity(attackStart))
            {
                attackStart = Time.time;
                if (animalModel != null && attackClip != null)
                    PlayModelClip(attackClip);
            }
        }

        public float PlayImpactAttack(Vector3 heading)
        {
            if (!HasImpactAttack)
                return 0;

            Vector3 forward = Vector3.ProjectOnPlane(heading, Vector3.up);
            if (forward.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(forward);
            PlayModelClip(attackClip);
            return attackClip.length;
        }

        public void Animate(Vector3 cameraPosition, Vector3 heading, bool running, bool moving = true,
            bool fleeing = false)
        {
            if (animalModel != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(heading, Vector3.up);
                if (forward.sqrMagnitude > .001f)
                    transform.rotation = Quaternion.LookRotation(forward);
                if (activeClip == attackClip && attackClip != null && modelPlayable.GetTime() >= attackClip.length)
                    PlayModelClip(locomotionClip);
                if (activeClip == locomotionClip && locomotionClip != null)
                {
                    float playbackSpeed = running ? 1f : .65f;
                    if (horse)
                    {
                        playbackSpeed = fleeing ? 1.8f : running ? 1.2f : .85f;
                        if (!moving)
                            playbackSpeed = 0f;
                    }
                    modelPlayable.SetSpeed(playbackSpeed);
                    if (modelPlayable.GetTime() >= locomotionClip.length)
                        modelPlayable.SetTime(modelPlayable.GetTime() % locomotionClip.length);
                }
                if (locomotionClip == null && activeClip == null)
                    AnimateUnriggedModel(running);
                return;
            }

            WordboundPrototype.FaceSketchTowardsCamera(transform, cameraPosition);
            float facing = Vector3.Dot(heading, transform.right);
            if (Mathf.Abs(facing) > .08f)
                facesRight = facing > 0;

            runWeight = Mathf.MoveTowards(runWeight, running ? 1 : 0, Time.deltaTime * 7);
            stride += Time.deltaTime * 12;
            float attack = Mathf.Clamp01((Time.time - attackStart) / .36f);
            float bite = Mathf.Sin(Mathf.PI * attack) * (1 - .35f * attack);
            float breath = Mathf.Sin(Time.time * 2.6f);
            FillPose(breath, bite);
            mesh.vertices = points;
        }

        private bool TryLoadModel(string animal, Color tint)
        {
            string path = "Animals3D/" + animal;
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null)
                return false;

            foreach (var clip in Resources.LoadAll<AnimationClip>(path))
            {
                if (clip.legacy || clip.length <= 0 || clip.name.StartsWith("__preview__", System.StringComparison.Ordinal))
                    continue;
                string name = clip.name.ToLowerInvariant();
                if (name.Contains("attack") || name.Contains("pounce") || name.Contains("bite") ||
                    name.Contains("strike") || name.EndsWith("leopard_skill2"))
                    attackClip = clip;
                // The horse sprint translates the skeleton forward and snaps back on every loop.
                else if (horse)
                {
                    if (name.EndsWith("_walk", System.StringComparison.Ordinal))
                        locomotionClip = clip;
                }
                else if (name.Contains("run") || name.Contains("sprint") || name.Contains("swim") ||
                         name.Contains("fly") || name.Contains("flight") ||
                         (locomotionClip == null && (name.Contains("walk") || name.Contains("hop") || name.Contains("crawl"))))
                    locomotionClip = clip;
            }

            var alignment = new GameObject("Model alignment").transform;
            alignment.SetParent(transform, false);
            animalModel = Instantiate(prefab, alignment, false).transform;
            var renderers = animalModel.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(alignment.gameObject);
                animalModel = null;
                return false;
            }

            AlignModelForward(alignment);
            var bounds = renderers[0].bounds;
            var properties = new MaterialPropertyBlock();
            surfaceTexture = Resources.Load<Texture2D>(path + "Albedo");
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
                renderer.GetPropertyBlock(properties);
                properties.SetColor("_BaseColor", tint);
                properties.SetColor("_Color", tint);
                if (surfaceTexture != null)
                {
                    properties.SetTexture("_BaseMap", surfaceTexture);
                    properties.SetTexture("_MainTex", surfaceTexture);
                }
                renderer.SetPropertyBlock(properties);
            }

            Vector3 size = bounds.size;
            float worldSize = Mathf.Max(size.x, size.y, size.z);
            if (worldSize > .001f)
            {
                Vector3 centre = transform.InverseTransformPoint(bounds.center);
                float scale = 1.8f * Mathf.Abs(transform.lossyScale.x) / worldSize;
                alignment.localScale = Vector3.one * scale;
                alignment.localPosition = Vector3.up * .56f - centre * scale;
            }
            modelAlignment = alignment;
            modelRestPosition = alignment.localPosition;
            modelRestRotation = alignment.localRotation;

            var animator = animalModel.GetComponent<Animator>();
            if (animator == null && locomotionClip != null)
                animator = animalModel.gameObject.AddComponent<Animator>();
            if (animator == null)
                return true;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            modelGraph = PlayableGraph.Create("Wordbound animal");
            modelOutput = AnimationPlayableOutput.Create(modelGraph, "Animal", animator);
            PlayModelClip(locomotionClip);
            modelGraph.Play();
            return true;
        }

        private void AnimateUnriggedModel(bool running)
        {
            runWeight = Mathf.MoveTowards(runWeight, running ? 1 : 0, Time.deltaTime * 7);
            stride += Time.deltaTime * (gait == Gait.Hop ? 9 : 13);
            float wave = Mathf.Sin(stride) * runWeight;
            float attack = Mathf.Clamp01((Time.time - attackStart) / .36f);
            float lunge = Mathf.Sin(Mathf.PI * attack) * .18f;
            float lift = gait == Gait.Hop ? Mathf.Max(0, wave) * .24f : Mathf.Abs(wave) * .045f;
            float yaw = gait == Gait.Swim ? wave * 9 : 0;
            float roll = gait == Gait.Fly ? wave * 12 : wave * 4;
            modelAlignment.localPosition = modelRestPosition + new Vector3(0, lift, lunge);
            modelAlignment.localRotation = Quaternion.Euler(-lunge * 35, yaw, roll) * modelRestRotation;
        }

        private void AlignModelForward(Transform alignment)
        {
            Transform head = null;
            Transform hips = null;
            foreach (var bone in animalModel.GetComponentsInChildren<Transform>())
            {
                if (bone.name.Equals("head", System.StringComparison.OrdinalIgnoreCase))
                    head = bone;
                else if (bone.name.Equals("hips", System.StringComparison.OrdinalIgnoreCase))
                    hips = bone;
            }

            if (head == null || hips == null)
                return;

            Vector3 forward = alignment.InverseTransformVector(head.position - hips.position);
            forward.y = 0;
            if (forward.sqrMagnitude > .000001f)
                alignment.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward));
        }

        private void PlayModelClip(AnimationClip clip)
        {
            if (!modelGraph.IsValid())
                return;
            modelOutput.SetSourcePlayable(Playable.Null);
            if (modelPlayable.IsValid())
                modelGraph.DestroyPlayable(modelPlayable);
            modelPlayable = default;
            activeClip = clip;
            if (clip == null)
                return;
            modelPlayable = AnimationClipPlayable.Create(modelGraph, clip);
            modelOutput.SetSourcePlayable(modelPlayable);
            modelOutput.SetWeight(1);
        }

        internal static bool WalksOnGround(string animal) =>
            animal == "snake" || GetGait(animal) is Gait.Run or Gait.Crawl or Gait.Hop;

        private static Gait GetGait(string animal)
        {
            switch (animal)
            {
                case "bat": case "bee": case "eagle": case "hawk": case "moth": case "owl": case "raven":
                    return Gait.Fly;
                case "shark": case "octopus": case "snake":
                    return Gait.Swim;
                case "ant": case "crab": case "scorpion": case "spider": case "turtle":
                    return Gait.Crawl;
                case "frog": case "rabbit":
                    return Gait.Hop;
                default:
                    return Gait.Run;
            }
        }

        private void FillPose(float breath, float bite)
        {
            float direction = facesRight ? 1 : -1;
            float step = Mathf.Sin(stride) * runWeight;
            float bounce = Mathf.Abs(Mathf.Cos(stride)) * runWeight * .085f;
            for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Columns; x++)
            {
                float u = x / (float)Columns;
                float v = y / (float)Rows;
                float paw = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .54f, v));
                float pair = u < .25f || (u >= .54f && u < .625f) ? 1 : -1;
                float feet = u > .14f && u < .76f ? paw : 0;
                float head = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.67f, .94f, u));
                float tail = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.06f, .28f, u));
                float along = (u - .5f) * width + bite * (.18f + head * .20f);
                float elevation = v * height + breath * (v * .014f + tail * .025f) - head * bite * .10f;
                switch (gait)
                {
                    case Gait.Fly:
                        elevation += step * (.20f * v + .05f);
                        along += step * (u - .5f) * .12f;
                        break;
                    case Gait.Swim:
                        elevation += Mathf.Sin(stride - u * 5) * runWeight * (.04f + tail * .13f);
                        break;
                    case Gait.Crawl:
                        along += pair * step * feet * .09f;
                        elevation += Mathf.Max(0, pair * step) * feet * .09f;
                        break;
                    case Gait.Hop:
                        elevation += bounce * 2.5f + Mathf.Max(0, step) * feet * .13f;
                        along += step * feet * .10f;
                        break;
                    default:
                        along += pair * step * feet * .15f;
                        elevation += bounce * v + Mathf.Max(0, pair * step) * feet * .17f;
                        break;
                }
                points[y * (Columns + 1) + x] = new Vector3(direction * along, elevation, 0);
            }
        }

        private void OnDestroy()
        {
            if (modelGraph.IsValid())
                modelGraph.Destroy();
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
