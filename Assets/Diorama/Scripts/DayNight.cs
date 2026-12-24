using System.Collections.Generic;
using UnityEngine;

namespace Diorama
{
    /// Drives sun/moon, sky, fog, window and neon glow, and street lamps from a 24 h clock.
    public class DayNight : MonoBehaviour
    {
        public float hour = 18.6f;
        public float dayLengthSeconds = 90f;
        public float speed = 1f;
        public Light sun;
        public Camera cam;
        public Material[] glow;
        public Color[] glowColor;
        public float[] glowDay;
        public float[] glowNight;
        public Light[] lamps;
        public float lampIntensity = 45f;

        Material[] runtime;

        void Start()
        {
            Application.runInBackground = true;
            // Work on copies so play mode never changes the material assets.
            var map = new Dictionary<Material, Material>();
            runtime = new Material[glow.Length];
            for (int i = 0; i < glow.Length; i++)
            {
                runtime[i] = new Material(glow[i]);
                map[glow[i]] = runtime[i];
            }
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                if (r.sharedMaterial != null && map.TryGetValue(r.sharedMaterial, out var m))
                    r.sharedMaterial = m;
            Apply(hour);
        }

        void Update()
        {
            hour = Mathf.Repeat(hour + Time.deltaTime * speed * 24f / dayLengthSeconds, 24f);
            Apply(hour);
        }

        public void Apply(float h)
        {
            float elevation = Mathf.Sin((h - 6f) / 24f * Mathf.PI * 2f) * 68f;
            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-6f, 22f, elevation));
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(elevation - 4f) / 22f);

            if (sun != null)
            {
                float azimuth = h / 24f * 360f + 40f;
                if (elevation > 0f)
                {
                    sun.transform.rotation = Quaternion.Euler(Mathf.Max(elevation, 6f), azimuth, 0f);
                    sun.color = Color.Lerp(new Color(1f, 0.95f, 0.86f), new Color(1f, 0.45f, 0.32f), dusk);
                    sun.intensity = 2.1f * Mathf.InverseLerp(0f, 14f, elevation);
                }
                else
                {
                    sun.transform.rotation = Quaternion.Euler(52f, azimuth + 180f, 0f);
                    sun.color = new Color(0.45f, 0.55f, 1f);
                    sun.intensity = 0.75f * Mathf.InverseLerp(0f, -14f, elevation);
                }
            }

            Color sky = Color.Lerp(new Color(0.5f, 0.68f, 0.82f), new Color(0.022f, 0.016f, 0.055f), night);
            sky = Color.Lerp(sky, new Color(0.42f, 0.16f, 0.36f), dusk * 0.85f);
            if (cam != null) cam.backgroundColor = sky;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            Color ambient = Color.Lerp(new Color(0.72f, 0.75f, 0.85f), new Color(0.3f, 0.29f, 0.62f), night);
            RenderSettings.ambientLight = Color.Lerp(ambient, new Color(0.45f, 0.26f, 0.42f), dusk * 0.6f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 190f;
            RenderSettings.fogEndDistance = 520f;

            if (runtime != null)
                for (int i = 0; i < runtime.Length; i++)
                    runtime[i].SetColor("_EmissionColor", glowColor[i] * Mathf.Lerp(glowDay[i], glowNight[i], night));

            if (lamps != null)
                foreach (var l in lamps)
                {
                    l.intensity = lampIntensity * night;
                    l.enabled = night > 0.05f;
                }
        }

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            style.normal.textColor = new Color(0.4f, 1f, 1f);
            int hh = (int)hour, mm = (int)((hour - hh) * 60f);
            GUI.Label(new Rect(14, 10, 700, 26), $"{hh:00}:{mm:00}   x{speed:0.##}", style);
            style.fontSize = 12;
            GUI.Label(new Rect(14, 32, 900, 22),
                "Space: stop/run clock   ←/→: change hour   ↑/↓: clock speed   C: auto-orbit   drag: rotate   wheel: zoom", style);
        }
    }
}
