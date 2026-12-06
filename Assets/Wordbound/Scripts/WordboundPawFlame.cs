using UnityEngine;

namespace Wordbound
{
    internal sealed class WordboundPawFlame : MonoBehaviour
    {
        private ParticleSystem burst;
        private System.Func<Vector3, float> groundHeight;
        private Vector3 previous;
        private float strideDistance;
        private float nextBurst;
        private float restClearance;

        internal void Initialise(ParticleSystem particles, System.Func<Vector3, float> surface, float strideOffset)
        {
            burst = particles;
            groundHeight = surface;
            previous = transform.position;
            strideDistance = strideOffset;
            restClearance = Mathf.Clamp(previous.y - surface(previous), 0f, .55f);
        }

        private void LateUpdate()
        {
            if (burst == null)
                return;

            transform.rotation = Quaternion.identity;
            Vector3 point = transform.position;
            Vector3 step = point - previous;
            previous = point;
            strideDistance += new Vector2(step.x, step.z).magnitude;

            // Some creatures glide between animated poses. Give those rigs a smaller burst
            // at ground level based on distance travelled, even without a clear downward step.
            float surface = groundHeight(point);
            float clearance = point.y - surface - restClearance;
            bool footfall = step.y <= -.001f && strideDistance >= .16f;
            if (Time.time < nextBurst || clearance > .24f || clearance < -.16f ||
                (!footfall && strideDistance < .34f))
                return;

            strideDistance = 0f;
            nextBurst = Time.time + .24f;
            burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            burst.transform.position = new Vector3(point.x, Mathf.Max(surface, point.y - restClearance), point.z);
            burst.Play(true);
        }
    }
}
