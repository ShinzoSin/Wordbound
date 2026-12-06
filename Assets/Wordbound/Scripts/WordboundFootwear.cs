using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wordbound
{
    internal sealed partial class WordboundTravellerModel
    {
        private readonly List<(Transform Bone, Vector3 Point)> soleContacts = new();
        private Func<Vector3, float> groundSurface;
        private Vector3 uncorrectedPosition;
        private float footLift;

        internal void SetGroundSurface(Func<Vector3, float> surface)
        {
            groundSurface = surface;
            uncorrectedPosition = transform.localPosition;
            var animator = GetComponent<Animator>();
            var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (left == null || right == null)
                return;

            var bones = new[]
            {
                left, animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? left,
                right, animator.GetBoneTransform(HumanBodyBones.RightToes) ?? right
            };
            var contacts = new Vector3?[8];
            var baked = new Mesh();
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // Base bodies use one skinned mesh for the entire body.
                if (HasOutfit && !renderer.name.Contains("_Feet", StringComparison.Ordinal))
                    continue;

                renderer.BakeMesh(baked);
                foreach (var vertex in baked.vertices)
                {
                    Vector3 point = renderer.transform.TransformPoint(vertex);
                    int side = (point - left.position).sqrMagnitude < (point - right.position).sqrMagnitude ? 0 : 2;
                    Transform ankle = bones[side];
                    Transform toes = bones[side + 1];
                    if (point.y > ankle.position.y)
                        continue;

                    Vector3 centre = (ankle.position + toes.position) * .5f;
                    int bone = Vector3.Dot(point - centre, transform.forward) > 0 ? side + 1 : side;
                    int sample = bone * 2 + (Vector3.Dot(point - centre, transform.right) > 0 ? 1 : 0);
                    if (!contacts[sample].HasValue || point.y < contacts[sample].Value.y)
                        contacts[sample] = point;
                }
            }
            Destroy(baked);
            for (int i = 0; i < contacts.Length; i++)
                if (contacts[i] is Vector3 point)
                    soleContacts.Add((bones[i / 2], bones[i / 2].InverseTransformPoint(point)));
        }

        private void GroundFootwear()
        {
            if (groundSurface == null)
                return;

            float required = 0;
            foreach (var (bone, point) in soleContacts)
            {
                Vector3 sole = bone.TransformPoint(point);
                required = Mathf.Max(required, groundSurface(sole) + .008f - sole.y + footLift);
            }

            // Correct the visual only. Movement collisions and jump height use the original root.
            footLift = required;
            transform.localPosition = uncorrectedPosition + Vector3.up * footLift;
        }
    }
}
