using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Wordbound
{
    internal sealed partial class WordboundTravellerModel : MonoBehaviour
    {
        private const string AnimationPath = "Traveller3D/";
        private const string OutfitPath = "CharacterOutfits/";
        private Material outfitMaterial, skinMaterial;
        private Material eyeMaterial, browMaterial;
        private SkinnedMeshRenderer headwear;
        private bool wearingHeadwear;
        private string body;
        private const float JumpTakeoffDuration = .17f;
        private const float JumpLandingDuration = .3f;
        private const float CastWindupDuration = .31f;
        private const float CastShootDuration = .25f;
        private const float CastRecoveryDuration = .24f;
        private const float MeleePlaybackSpeed = 1.25f;
        private static AnimationClip[] universalClips;
        private bool playerControlled;
        private Transform attackShoulder, attackHand;
        private AnimationClip walk;
        private AnimationClip run;
        private AnimationClip jumpStart, jumpAir, jumpLand;
        private AnimationClip castWindup, castRecovery;
        private AnimationClip cast;
        private AnimationClip melee;
        private AnimationClip idle;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable playable;
        private AnimationClipPlayable fadingPlayable;
        private AnimationClip currentClip;
        private float playbackSpeed;
        private double blendStartedAt;
        private double jumpStartedAt = double.NegativeInfinity;
        private double landedAt = double.NegativeInfinity;
        private bool jumping;
        private double castStartedAt = double.NegativeInfinity;
        private double meleeEndsAt = double.NegativeInfinity;

        public bool CanHideHeadwear => headwear != null;
        public bool HasOutfit => outfitFamily != "None";

        public float CastReleaseDelay => castWindup != null ? CastWindupDuration + .08f :
            cast != null ? cast.length * .45f : WordboundTraveller.ReleaseTime;
        public float MeleeContactDelay => .22f / MeleePlaybackSpeed;
        public bool IsActing => Time.unscaledTimeAsDouble < meleeEndsAt ||
            Time.unscaledTimeAsDouble - castStartedAt < CastDuration;
        private float CastDuration => castWindup != null
            ? CastWindupDuration + CastShootDuration + CastRecoveryDuration : cast != null ? cast.length : 0f;

        public static WordboundTravellerModel Create(Transform player, string outfit)
        {
            var traveller = CreateVisual(player, outfit);
            if (traveller == null)
                return null;

            player.localScale = Vector3.one;
            traveller.playerControlled = true;
            var animator = traveller.GetComponent<Animator>();
            // Both the simple cast and the jab extend the left arm.
            traveller.attackShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            traveller.attackHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            traveller.transform.localPosition = Vector3.down;
            player.GetComponent<MeshRenderer>().enabled = false;
            return traveller;
        }

        internal static WordboundTravellerModel CreateVisual(Transform parent, string outfit)
        {
            bool baseBody = outfit.EndsWith("_None", System.StringComparison.Ordinal);
            var model = Resources.Load<GameObject>(OutfitPath + (baseBody ? "BaseBodies/" : "") + outfit);
            var walkClip = UniversalClip("Walk_Loop") ?? LoadClip("Walk");
            var runClip = LoadClip("Run") ?? LoadClip("Traveller");
            var idleClip = UniversalClip("Idle_Loop") ?? LoadClip("Idle");
            if (model == null || runClip == null || idleClip == null)
                return null;

            var sourceAnimator = model.GetComponent<Animator>();
            if (sourceAnimator == null || sourceAnimator.avatar == null ||
                !sourceAnimator.avatar.isValid || !sourceAnimator.avatar.isHuman)
            {
                Debug.LogWarning("Wordbound could not load the humanoid avatar for " + outfit + ".", model);
                return null;
            }

            var instance = Instantiate(model, parent, false);
            var traveller = instance.AddComponent<WordboundTravellerModel>();
            traveller.ApplyOutfitMaterials(outfit);
            var animator = instance.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.fireEvents = false;

            traveller.idle = idleClip;
            traveller.walk = walkClip ?? runClip;
            traveller.run = runClip;
            traveller.jumpStart = UniversalClip("Jump_Start");
            traveller.jumpAir = UniversalClip("Jump_Loop");
            traveller.jumpLand = UniversalClip("Jump_Land");
            traveller.castWindup = UniversalClip("Spell_Simple_Enter");
            traveller.cast = UniversalClip("Spell_Simple_Shoot") ?? LoadClip("Cast");
            traveller.castRecovery = UniversalClip("Spell_Simple_Exit");
            traveller.melee = UniversalClip("Punch_Jab");
            traveller.graph = PlayableGraph.Create("Wordbound Character");
            traveller.graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
            traveller.mixer = AnimationMixerPlayable.Create(traveller.graph, 2);
            var output = AnimationPlayableOutput.Create(traveller.graph, "Character", animator);
            output.SetSourcePlayable(traveller.mixer);
            traveller.Play(idleClip, 1);
            traveller.graph.Play();
            return traveller;
        }

        private void ApplyOutfitMaterials(string outfit)
        {
            string[] parts = outfit.Split('_');
            body = parts[0];
            outfitFamily = parts[1];
            skinMaterial = MakeOutfitMaterial("T_Regular_" + parts[0] + "_Dark_BaseColor", .16f);
            if (!HasOutfit)
            {
                eyeMaterial = MakeOutfitMaterial("Heads/T_Eye_Brown", .47f);
                browMaterial = MakeOutfitMaterial(body == "Male" ? "Heads/T_Hair_1_BaseColor" :
                    "Heads/T_Hair_2_BaseColor", .15f);
                foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    renderer.sharedMaterial = renderer.name switch
                    {
                        "Eyes" => eyeMaterial,
                        "Eyebrows" => browMaterial,
                        _ => skinMaterial
                    };
                }
                return;
            }

            outfitMaterial = MakeOutfitMaterial("T_" + parts[1] + "_BaseColor", .22f);
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var fittedClothing = Resources.Load<Mesh>(OutfitPath + "Fitted/" + outfit + "/" + renderer.name);
                if (fittedClothing != null)
                    renderer.sharedMesh = fittedClothing;
                if (renderer.name.EndsWith("_Head_Armet", System.StringComparison.Ordinal) ||
                    renderer.name.EndsWith("_Head_Horns", System.StringComparison.Ordinal) ||
                    renderer.name.EndsWith("_Head_Hood", System.StringComparison.Ordinal))
                    headwear = renderer;
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = slots[i] != null && slots[i].name.StartsWith("MI_Regular_", System.StringComparison.Ordinal)
                        ? skinMaterial : outfitMaterial;
                renderer.sharedMaterials = slots;
            }
            AttachBaseBody();
        }

        private void LateUpdate() => GroundFootwear();

        private static Material MakeOutfitMaterial(string texture, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = texture,
                mainTexture = Resources.Load<Texture2D>(OutfitPath + texture)
            };
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        private static AnimationClip LoadClip(string name)
        {
            foreach (var clip in Resources.LoadAll<AnimationClip>(AnimationPath + name))
                if (clip.isHumanMotion && clip.length > 0 &&
                    !clip.name.StartsWith("__preview__", System.StringComparison.Ordinal))
                    return clip;
            return null;
        }

        private static AnimationClip UniversalClip(string name)
        {
            universalClips ??= Resources.LoadAll<AnimationClip>(AnimationPath + "Universal/UAL1");
            return System.Array.Find(universalClips, clip => clip.isHumanMotion &&
                clip.name == "Armature|" + name);
        }

        public void BeginJump()
        {
            jumping = true;
            jumpStartedAt = Time.timeAsDouble;
            landedAt = double.NegativeInfinity;
        }

        public void BeginCast()
        {
            castStartedAt = Time.unscaledTimeAsDouble;
        }

        public float AttackArmYaw(Transform player)
        {
            if (attackShoulder == null || attackHand == null)
                return 0f;

            var arm = player.InverseTransformDirection(attackHand.position - attackShoulder.position);
            // Follow the active reach without letting a tucked or backwards arm spin the body.
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.07f, .35f, arm.z));
            float yaw = Mathf.Atan2(arm.x, arm.z) * Mathf.Rad2Deg;
            return Mathf.Clamp(yaw, -55f, 55f) * reach;
        }

        public bool BeginMelee()
        {
            if (melee == null || IsActing || !graph.IsValid())
                return false;
            meleeEndsAt = Time.unscaledTimeAsDouble + melee.length / MeleePlaybackSpeed;
            Play(melee, MeleePlaybackSpeed);
            playable.SetTime(0);
            return true;
        }

        public void Animate(bool moving, bool running, bool airborne)
        {
            if (!graph.IsValid())
                return;
            double now = Time.unscaledTimeAsDouble;
            UpdateAnimationBlend(now);
            if (AnimateJump(airborne))
                return;
            if (now < meleeEndsAt)
                return;
            double timeCasting = now - castStartedAt;
            if (timeCasting < CastDuration)
            {
                if (castWindup == null)
                    Sample(cast, timeCasting, cast.length);
                else if (timeCasting < CastWindupDuration)
                    Sample(castWindup, timeCasting, CastWindupDuration);
                else if (timeCasting < CastWindupDuration + CastShootDuration)
                    Sample(cast, timeCasting - CastWindupDuration, CastShootDuration);
                else if (castRecovery != null)
                    Sample(castRecovery, timeCasting - CastWindupDuration - CastShootDuration, CastRecoveryDuration);
                return;
            }

            AnimationClip locomotion = moving ? (running ? run : walk) : idle;
            float rate = moving && !running ? (walk == run ? .6f : playerControlled ? 1.25f : .8f) : 1f;
            Play(locomotion, rate);
            LoopCurrentClip();
        }

        private bool AnimateJump(bool airborne)
        {
            if (jumpAir == null || !jumping)
                return false;
            double now = Time.timeAsDouble;
            if (airborne)
            {
                landedAt = double.NegativeInfinity;
                double elapsed = now - jumpStartedAt;
                if (elapsed < JumpTakeoffDuration && jumpStart != null)
                    Sample(jumpStart, elapsed, JumpTakeoffDuration, .48f);
                else
                {
                    Play(jumpAir, 1);
                    LoopCurrentClip();
                }
                return true;
            }

            if (double.IsNegativeInfinity(landedAt))
                landedAt = now;
            double landingTime = now - landedAt;
            if (jumpLand != null && landingTime < JumpLandingDuration)
            {
                Sample(jumpLand, landingTime, JumpLandingDuration, .86f);
                return true;
            }
            jumping = false;
            return false;
        }

        private void Sample(AnimationClip clip, double elapsed, float duration, float clipEnd = float.PositiveInfinity)
        {
            Play(clip, 0f);
            playable.SetTime(System.Math.Min(clip.length, clipEnd) * Mathf.Clamp01((float)(elapsed / duration)));
        }

        private void LoopCurrentClip()
        {
            if (playable.GetTime() >= currentClip.length)
                playable.SetTime(playable.GetTime() % currentClip.length);
        }

        private void UpdateAnimationBlend(double now)
        {
            if (!fadingPlayable.IsValid())
                return;
            float weight = Mathf.Clamp01((float)(now - blendStartedAt) / .10f);
            mixer.SetInputWeight(0, weight);
            mixer.SetInputWeight(1, 1f - weight);
            if (weight >= 1f)
            {
                mixer.DisconnectInput(1);
                graph.DestroyPlayable(fadingPlayable);
            }
        }

        private void Play(AnimationClip clip, float speed)
        {
            if (currentClip == clip && playbackSpeed == speed)
                return;

            if (fadingPlayable.IsValid())
            {
                mixer.DisconnectInput(1);
                graph.DestroyPlayable(fadingPlayable);
            }
            bool blend = playable.IsValid();
            if (blend)
            {
                mixer.DisconnectInput(0);
                fadingPlayable = playable;
                graph.Connect(fadingPlayable, 0, mixer, 1);
                mixer.SetInputWeight(1, 1f);
                blendStartedAt = Time.unscaledTimeAsDouble;
            }
            playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetSpeed(speed);
            graph.Connect(playable, 0, mixer, 0);
            mixer.SetInputWeight(0, blend ? 0f : 1f);
            currentClip = clip;
            playbackSpeed = speed;
        }

        private void OnDestroy()
        {
            if (graph.IsValid())
                graph.Destroy();
            Destroy(outfitMaterial);
            Destroy(skinMaterial);
            Destroy(eyeMaterial);
            Destroy(browMaterial);
            ReleaseCosmeticMaterials();
        }
    }
}
