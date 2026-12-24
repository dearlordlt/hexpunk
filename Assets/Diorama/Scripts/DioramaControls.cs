using UnityEngine;
using UnityEngine.InputSystem;

namespace Diorama
{
    /// Orbit camera plus clock keys.
    public class DioramaControls : MonoBehaviour
    {
        public DayNight clock;
        public Vector3 target = new Vector3(0, 9, 0);
        public float yaw = 35f, pitch = 34f, distance = 205f;
        public bool autoOrbit = true;
        float lastSpeed = 1f;

        void LateUpdate()
        {
            var kb = Keyboard.current;
            if (kb != null && clock != null)
            {
                if (kb.spaceKey.wasPressedThisFrame)
                {
                    if (clock.speed > 0f) { lastSpeed = clock.speed; clock.speed = 0f; }
                    else clock.speed = lastSpeed;
                }
                if (kb.rightArrowKey.isPressed) clock.hour = Mathf.Repeat(clock.hour + 4f * Time.deltaTime, 24f);
                if (kb.leftArrowKey.isPressed) clock.hour = Mathf.Repeat(clock.hour - 4f * Time.deltaTime, 24f);
                if (kb.upArrowKey.wasPressedThisFrame) clock.speed = Mathf.Min(8f, Mathf.Max(0.25f, clock.speed * 2f));
                if (kb.downArrowKey.wasPressedThisFrame) clock.speed *= 0.5f;
                if (kb.cKey.wasPressedThisFrame) autoOrbit = !autoOrbit;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    yaw += d.x * 0.2f;
                    pitch = Mathf.Clamp(pitch - d.y * 0.15f, 12f, 80f);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0f) distance = Mathf.Clamp(distance * (wheel > 0 ? 0.92f : 1.08f), 60f, 300f);
            }

            if (autoOrbit) yaw += 3f * Time.deltaTime;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target - rot * Vector3.forward * distance, rot);
        }
    }
}
