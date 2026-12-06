using UnityEngine;
using UnityEngine.InputSystem;

namespace Wordbound
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class MedievalLaneWalk : MonoBehaviour
    {
        [SerializeField] private Camera streetCamera;
        private CharacterController controller;
        private float pitch;
        private float fallSpeed;

        public void SetCamera(Camera camera) => streetCamera = camera;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            pitch = Mathf.DeltaAngle(0f, streetCamera.transform.localEulerAngles.x);
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue() * .13f;
                transform.Rotate(0, delta.x, 0);
                pitch = Mathf.Clamp(pitch - delta.y, -78, 78);
                streetCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }

            Vector2 walk = Vector2.zero;
            var keys = Keyboard.current;
            if (keys != null)
            {
                walk.x = (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
                walk.y = (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0);
                walk = Vector2.ClampMagnitude(walk, 1);
            }

            fallSpeed = controller.isGrounded ? -2 : fallSpeed - 18 * Time.deltaTime;
            Vector3 velocity = 3.3f * (transform.right * walk.x + transform.forward * walk.y);
            velocity.y = fallSpeed;
            controller.Move(velocity * Time.deltaTime);
        }
    }
}
