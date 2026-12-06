using UnityEngine;

namespace Wordbound
{
    internal sealed class WordboundTraveller : MonoBehaviour
    {
        public const float ReleaseTime = .14f;
        private const float RecoveryTime = .40f;
        private MaterialPropertyBlock properties;
        [SerializeField, HideInInspector] private Texture2D[] frames;
        private MeshRenderer art;
        private int displayedFrame = -1;
        private float step;
        private double castingStartedAt = double.NegativeInfinity;

        public void Initialise(Texture2D[] textures)
        {
            frames = textures;
            art = GetComponent<MeshRenderer>();
            properties = new MaterialPropertyBlock();
            art.GetPropertyBlock(properties);
            SetFrame(0);
        }

        public void BeginCast()
        {
            castingStartedAt = Time.unscaledTimeAsDouble;
            SetFrame(3);
        }

        public void Animate(Quaternion cameraRotation, bool walking)
        {
            // Keep the drawing parallel to the screen while the feet stay anchored in the world.
            transform.rotation = cameraRotation;
            if (walking)
                castingStartedAt = double.NegativeInfinity;
            double castingTime = Time.unscaledTimeAsDouble - castingStartedAt;
            step = walking ? step + Time.deltaTime * 6 : 0;
            int frame;
            if (castingTime < ReleaseTime)
                frame = 3;
            else if (castingTime < .25f)
                frame = 4;
            else if (castingTime < RecoveryTime)
                frame = 5;
            else
            {
                int phase = Mathf.FloorToInt(step * 2) % 4;
                frame = phase == 1 ? 1 : phase == 3 ? 2 : 0;
            }
            SetFrame(frame);
            transform.localPosition = new Vector3(0, -1 + (walking ? Mathf.Abs(Mathf.Sin(step * Mathf.PI)) * .035f : 0), 0);
        }

        private void SetFrame(int index)
        {
            if (displayedFrame == index)
                return;
            displayedFrame = index;
            properties.SetTexture("_BaseMap", frames[index]);
            art.SetPropertyBlock(properties);
        }
    }
}
