using UnityEngine;
using UnityEngine.InputSystem;

namespace Hexpunk.View
{
    /// Miniature-style camera: pan, orbit, zoom, all softly damped.
    public sealed class CameraRig : MonoBehaviour
    {
        public static float Distance { get; private set; } = 45f;
        public Camera Cam;
        public Vector3 Target;
        public float Yaw = 28f, Zoom = 45f, Spin;
        public bool Locked;
        /// Fixed tilt for the title and the ending, low enough to see the sky; 0 means normal.
        public float Tilt;
        /// Moves the picture sideways, to make room for a panel (0.2 = a fifth of the screen).
        public float Shift;
        public Bounds Limits;
        Vector3 target; float yaw, zoom, tilt, shift;
        Vector2 press; bool dragging;

        /// True while the right button is orbiting the view instead of clicking.
        public bool Orbiting => dragging;

        public void Snap() { target = Target; yaw = Yaw; zoom = Zoom; tilt = Tilt; shift = Shift; Apply(); }

        /// Pulls back until the whole city is in view.
        public void Frame(Bounds city, float margin = 1f)
        {
            Target = new Vector3(city.center.x, 0, city.center.z);
            Zoom = Mathf.Clamp((city.extents.magnitude + 9f) * 2.35f * margin, 30f, 190f);
        }

        public void Tick(bool overUi)
        {
            float dt = Time.unscaledDeltaTime;
            Yaw += Spin * dt;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (!Locked)
            {
                var move = Vector2.zero;
                if (kb != null)
                {
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y++;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y--;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x--;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x++;
                    if (kb.qKey.isPressed) Yaw += 80f * dt;
                    if (kb.eKey.isPressed) Yaw -= 80f * dt;
                }
                var flat = Quaternion.Euler(0, yaw, 0);
                Target += flat * new Vector3(move.x, 0, move.y) * dt * Zoom * 0.75f;
                if (mouse != null)
                {
                    var delta = mouse.delta.ReadValue();
                    if (mouse.rightButton.wasPressedThisFrame) { press = mouse.position.ReadValue(); dragging = false; }
                    if (mouse.rightButton.isPressed)
                    {
                        if ((mouse.position.ReadValue() - press).sqrMagnitude > 64f) dragging = true;
                        if (dragging) Yaw += delta.x * 0.22f;
                    }
                    if (mouse.middleButton.isPressed) Target -= flat * new Vector3(delta.x, 0, delta.y) * Zoom * 0.0014f;
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel != 0f && !overUi) Zoom = Mathf.Clamp(Zoom * Mathf.Pow(0.88f, Mathf.Sign(wheel)), 16f, 190f);
                }
                Target.x = Mathf.Clamp(Target.x, Limits.min.x - 15f, Limits.max.x + 15f);
                Target.z = Mathf.Clamp(Target.z, Limits.min.z - 15f, Limits.max.z + 15f);
            }
            float k = 1f - Mathf.Exp(-9f * dt);
            target = Vector3.Lerp(target, Target, k);
            yaw = Mathf.LerpAngle(yaw, Yaw, k);
            zoom = Mathf.Lerp(zoom, Zoom, k);
            tilt = Mathf.MoveTowards(tilt, Tilt, dt * 0.5f);
            shift = Mathf.MoveTowards(shift, Shift, dt * 0.15f);
            Apply();
        }

        /// Call after reading the right button's release, so a click and a drag stay apart.
        public void EndFrame()
        {
            if (Mouse.current != null && !Mouse.current.rightButton.isPressed) dragging = false;
        }

        void Apply()
        {
            // Close up the view tilts toward the horizon; from afar it looks down on the table.
            float pitch = Mathf.Lerp(Mathf.Lerp(24f, 52f, Mathf.InverseLerp(14f, 110f, zoom)), 6.5f, tilt);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Cam.transform.SetPositionAndRotation(target + Vector3.up * (1.2f + tilt * 9f) - rot * Vector3.forward * zoom, rot);
            Cam.transform.position -= rot * Vector3.right * shift * zoom * 0.61f * Cam.aspect;
            Distance = zoom;
        }
    }
}
