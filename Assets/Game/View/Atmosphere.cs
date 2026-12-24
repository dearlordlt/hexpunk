using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hexpunk.View
{
    /// Time of day, sky, sea, rain, smog, fireworks and the picture's overall grading.
    public sealed class Atmosphere : MonoBehaviour
    {
        public float Hour = 20.2f, DaySeconds = 300f;
        public bool ClockRuns = true;
        /// Forces festival weather, for pictures.
        public float Party;
        public float Night { get; private set; }

        Light sun;
        Camera cam;
        Material sky, sea, glow, smog;
        ParticleSystem fire, puffs;
        MeshRenderer rain;
        Bloom bloom; ColorAdjustments grade; DepthOfField dof; Vignette vignette; ChromaticAberration fringe;
        Cubemap mirror; float mirrorNight = -1f;
        float gloom, gloomTo, party, partyTo, wet, rainTo, rainNow, factionTo, faction;
        Color factionColor = Color.white;
        float nextRocket, nextSmog;
        Game game;
        readonly List<Vector3> stacks = new List<Vector3>();

        public void Setup(Camera camera, Shader skyShader, Shader seaShader, Shader rainShader, Shader glowShader)
        {
            cam = camera;
            sun = new GameObject("Sun and moon").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;
            sky = new Material(skyShader);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            mirror = new Cubemap(16, TextureFormat.RGBAHalf, false);

            sea = new Material(seaShader);
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(plane.GetComponent<Collider>());
            plane.name = "Sea";
            plane.transform.SetParent(transform, false);
            plane.transform.localPosition = Vector3.down * 1.15f;
            plane.transform.localScale = Vector3.one * 160f;
            var pr = plane.GetComponent<MeshRenderer>();
            pr.sharedMaterial = sea;
            pr.shadowCastingMode = ShadowCastingMode.Off;

            BuildRain(rainShader);
            glow = new Material(glowShader);
            smog = new Material(glowShader);
            smog.SetFloat("_Soft", 1f);
            fire = Particles("Sparks", glow, 6000, 0.35f);
            puffs = Particles("Smog", smog, 500, -0.01f);
            var size = puffs.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 1.6f));
            BuildVolume();
        }

        ParticleSystem Particles(string name, Material mat, int max, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = gravity; m.playOnAwake = true; m.loop = true;
            var e = ps.emission; e.enabled = false;
            var s = ps.shape; s.enabled = false;
            var c = ps.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(gravity < 0 ? 0f : 1f, 0), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 2f;
            ps.Play();
            return ps;
        }

        void BuildRain(Shader shader)
        {
            const int Drops = 7000;
            var v = new Vector3[Drops * 4]; var uv = new Vector2[Drops * 4]; var t = new int[Drops * 6];
            var rng = new System.Random(3);
            for (int i = 0; i < Drops; i++)
            {
                var p = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                for (int k = 0; k < 4; k++) v[i * 4 + k] = p;
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(0, 1); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(1, 0);
                int q = i * 6, b = i * 4;
                t[q] = b; t[q + 1] = b + 1; t[q + 2] = b + 2; t[q + 3] = b; t[q + 4] = b + 2; t[q + 5] = b + 3;
            }
            var m = new Mesh { name = "Rain", vertices = v, uv = uv, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 4000f) };
            var go = new GameObject("Rain", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = m;
            rain = go.GetComponent<MeshRenderer>();
            rain.sharedMaterial = new Material(shader);
            rain.shadowCastingMode = ShadowCastingMode.Off;
        }

        void BuildVolume()
        {
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var p = volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 0.95f; bloom.intensity.value = 0.95f; bloom.scatter.value = 0.68f; bloom.highQualityFiltering.value = true;
            p.Add<Tonemapping>(true).mode.value = TonemappingMode.ACES;
            grade = p.Add<ColorAdjustments>(true);
            grade.contrast.value = 14f; grade.saturation.value = 14f; grade.postExposure.value = 0.3f;
            vignette = p.Add<Vignette>(true);
            vignette.intensity.value = 0.24f; vignette.smoothness.value = 0.5f;
            fringe = p.Add<ChromaticAberration>(true);
            fringe.intensity.value = 0.06f;
            dof = p.Add<DepthOfField>(true);
            dof.mode.value = DepthOfFieldMode.Bokeh;
            var ssr = p.Add<ScreenSpaceReflectionVolumeSettings>(true);
            ssr.reflectionStrength.value = 1f;
            ssr.clampReflectedColor.value = true;
            ssr.maxColorValue.value = 5f;
            ssr.minimumSmoothness.value = 0.5f;
            ssr.smoothnessFadeStart.value = 0.7f;
        }

        // ------------------------------------------------------------ what the game tells us

        public void Clear() { game = null; stacks.Clear(); partyTo = gloomTo = rainTo = factionTo = 0f; }

        public void Refresh(Game g)
        {
            game = g;
            float mood = g.Mood;
            gloomTo = Mathf.Clamp01((0.6f - mood) * 5f);
            partyTo = Mathf.Clamp01((mood - 0.74f) * 5f);
            rainTo = Mathf.Clamp01((0.58f - mood) * 6f);
            if (g.Event != null && g.Turn >= g.Event.Starts)
            {
                if (g.Event.Kind == Happening.NeonFestival) { partyTo = 1f; rainTo = 0f; }
                if (g.Event.Kind == Happening.AcidRain) rainTo = 1f;
                if (g.Event.Kind == Happening.DataStorm) { rainTo = 0.7f; gloomTo = Mathf.Max(gloomTo, 0.35f); }
            }
            var ruling = g.Ruling;
            factionTo = ruling.HasValue ? 1f : 0f;
            if (ruling.HasValue) factionColor = Palette.Factions[(int)ruling.Value];
            stacks.Clear();
            foreach (var t in g.Board.Tiles)
                for (int d = 0; d < 6; d++) if (t.At(d) == Edge.Industry) stacks.Add(Layout.World(t.Pos) + Layout.Dir(d) * 2.7f);
        }

        public void Burst(Vector3 at, Color color, int count, float speed, float size = 0.35f, float life = 1.1f)
        {
            size *= Mathf.Max(1f, CameraRig.Distance / 65f);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                e.position = at;
                e.velocity = Random.onUnitSphere * speed * Random.Range(0.6f, 1f) + Vector3.up * speed * 0.35f;
                e.startColor = Color.Lerp(color, Color.white, Random.value * 0.3f);
                e.startSize = size * Random.Range(0.5f, 1.2f);
                e.startLifetime = life * Random.Range(0.6f, 1.3f);
                fire.Emit(e, 1);
            }
        }

        /// A ring of light that runs outward over the ground.
        public void Shockwave(Vector3 at, Color color, int count = 70)
        {
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                e.position = at + dir * 4f + Vector3.up * 0.3f;
                e.velocity = dir * 5f + Vector3.up * Random.Range(0.5f, 2f);
                e.startColor = color; e.startSize = 0.4f; e.startLifetime = Random.Range(0.5f, 0.9f);
                fire.Emit(e, 1);
            }
        }

        // ------------------------------------------------------------ every frame

        void Update()
        {
            float dt = Time.deltaTime;
            if (ClockRuns) Hour = Mathf.Repeat(Hour + dt * 24f / DaySeconds, 24f);
            gloom = Mathf.MoveTowards(gloom, gloomTo, dt * 0.15f);
            party = Mathf.MoveTowards(party, Mathf.Max(partyTo, Party), dt * 0.2f);
            rainNow = Mathf.MoveTowards(rainNow, rainTo, dt * 0.15f);
            wet = Mathf.MoveTowards(wet, Mathf.Max(rainNow, 0.25f), dt * 0.1f);
            faction = Mathf.MoveTowards(faction, factionTo, dt * 0.1f);
            LightUp(Hour);

            Shader.SetGlobalFloat("_HexTime", Main.Clock);
            Shader.SetGlobalFloat("_HexNight", Night);
            Shader.SetGlobalFloat("_HexWet", wet);
            Shader.SetGlobalFloat("_HexParty", party);
            Shader.SetGlobalFloat("_HexGloom", gloom);
            Shader.SetGlobalFloat("_HexRain", rainNow);
            Shader.SetGlobalVector("_HexFaction", new Vector4(factionColor.r, factionColor.g, factionColor.b, faction));
            rain.enabled = rainNow > 0.01f;
            Shader.SetGlobalVector("_RainCenter", cam.transform.position + cam.transform.forward * 34f);
            Shader.SetGlobalColor("_RainColor", Color.Lerp(new Color(0.5f, 0.6f, 0.75f), game?.Event != null && game.Event.Kind == Happening.AcidRain ? new Color(0.5f, 1f, 0.25f) : new Color(0.55f, 0.6f, 0.95f), 0.7f));

            if (party > 0.3f && Night > 0.35f && Main.Clock > nextRocket && game != null)
            {
                nextRocket = Main.Clock + Random.Range(0.5f, 2.2f) / party;
                var t = game.Board.Tiles[Random.Range(0, game.Board.Tiles.Count)];
                Burst(Layout.World(t.Pos) + new Vector3(Random.Range(-4, 4), Random.Range(15f, 23f), Random.Range(-4, 4)), Color.HSVToRGB(Random.value, 0.85f, 1f), 90, 6.5f, 0.5f, 1.6f);
            }
            if (stacks.Count > 0 && Main.Clock > nextSmog)
            {
                nextSmog = Main.Clock + Mathf.Max(0.05f, 2.2f / stacks.Count);
                var e = new ParticleSystem.EmitParams
                {
                    position = stacks[Random.Range(0, stacks.Count)] + Vector3.up * Random.Range(1.5f, 2.6f), velocity = new Vector3(0.35f, 0.5f, 0.1f),
                    startSize = Random.Range(1.6f, 2.8f), startLifetime = Random.Range(5f, 9f),
                    startColor = Color.Lerp(new Color(0.2f, 0.16f, 0.24f, 0.2f), new Color(0.24f, 0.17f, 0.11f, 0.42f), gloom),
                };
                puffs.Emit(e, 1);
            }
        }

        void LightUp(float h)
        {
            float elevation = Mathf.Sin((h - 6f) / 24f * Mathf.PI * 2f) * 62f;
            Night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-8f, 20f, elevation));
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(elevation - 3f) / 20f), dim = 1f - gloom * 0.4f;
            float azimuth = h * 15f + 60f;
            if (elevation > 0f)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(elevation, 9f), azimuth, 0f);
                sun.color = Color.Lerp(new Color(1f, 0.93f, 0.85f), new Color(1f, 0.42f, 0.35f), dusk);
                sun.intensity = 1.7f * Mathf.InverseLerp(0f, 12f, elevation) * dim;
            }
            else
            {
                sun.transform.rotation = Quaternion.Euler(48f, azimuth + 180f, 0f);
                sun.color = new Color(0.42f, 0.5f, 1f);
                sun.intensity = 0.75f * Mathf.InverseLerp(0f, -12f, elevation) * dim;
            }
            var ambient = Color.Lerp(new Color(0.5f, 0.54f, 0.68f), new Color(0.17f, 0.14f, 0.36f), Night);
            RenderSettings.ambientLight = Color.Lerp(ambient, new Color(0.42f, 0.22f, 0.42f), dusk * 0.6f) * dim;

            Color horizon = Color.Lerp(new Color(0.62f, 0.62f, 0.85f), new Color(0.2f, 0.03f, 0.3f), Night);
            horizon = Color.Lerp(horizon, new Color(0.95f, 0.22f, 0.45f), dusk * 0.8f);
            horizon = Color.Lerp(horizon, new Color(0.12f, 0.11f, 0.1f) * (1.3f - Night), gloom * 0.7f);
            // The ruling faction colours the light over the horizon.
            horizon = Color.Lerp(horizon, factionColor * Mathf.Lerp(0.8f, 0.3f, Night), faction * 0.4f);
            Color top = Color.Lerp(new Color(0.12f, 0.24f, 0.55f), new Color(0.012f, 0.008f, 0.045f), Night);
            top = Color.Lerp(top, new Color(0.16f, 0.05f, 0.3f), dusk * 0.7f);
            Color low = Color.Lerp(horizon * 0.32f, new Color(0.012f, 0.008f, 0.03f), 0.35f + Night * 0.35f);
            sky.SetColor("_Top", top); sky.SetColor("_Horizon", horizon); sky.SetColor("_Low", low);
            Shader.SetGlobalColor("_SeaColor", Color.Lerp(new Color(0.03f, 0.05f, 0.11f), new Color(0.008f, 0.008f, 0.025f), Night));
            Shader.SetGlobalColor("_SeaGrid", Color.Lerp(new Color(0.95f, 0.08f, 0.75f), new Color(0.4f, 0.3f, 0.35f), gloom) * (1f - faction * 0.75f) + factionColor * (faction * 0.75f));
            RenderSettings.fogColor = Color.Lerp(low, horizon, 0.45f);
            Shader.SetGlobalVector("unity_FogColor", RenderSettings.fogColor);
            Shader.SetGlobalVector("_HexHaze", RenderSettings.fogColor);
            float far = CameraRig.Distance;
            Shader.SetGlobalVector("unity_FogParams", new Vector4(far * 1.15f, 1f / (190f + far * 2f - gloom * 90f), 0, 0));
            Shader.SetGlobalVector("_HexGlow", Color.Lerp(horizon, new Color(0.34f, 0.06f, 0.36f), 0.45f * Night * (1f - gloom)) * Mathf.Lerp(0.85f, 0.75f, Night));
            RenderSettings.reflectionIntensity = 0.75f;

            if (Mathf.Abs(mirrorNight - Night) > 0.04f)
            {
                mirrorNight = Night;
                for (int f = 0; f < 6; f++)
                    for (int y = 0; y < 16; y++)
                    {
                        float v = f == 2 ? 1f : f == 3 ? 0f : 1f - (y + 0.5f) / 16f;
                        var c = v < 0.5f ? Color.Lerp(low, horizon, v * 2f) : Color.Lerp(horizon, top, (v - 0.5f) * 2.4f);
                        for (int x = 0; x < 16; x++) mirror.SetPixel((CubemapFace)f, x, y, c * 0.8f);
                    }
                mirror.Apply();
                RenderSettings.customReflectionTexture = mirror;
            }

            grade.saturation.value = Mathf.Lerp(16f, -28f, gloom) + party * 8f;
            grade.postExposure.value = Mathf.Lerp(0.12f, 0.38f, Night);
            bloom.intensity.value = Mathf.Lerp(0.45f, 1.0f, Night) + party * 0.25f;
            // The fringe grows toward the edges, so very wide screens need much less of it.
            fringe.intensity.value = 0.06f * Mathf.Pow(1.78f / Mathf.Max(1.78f, cam.aspect), 2.5f);
            dof.focusDistance.value = CameraRig.Distance;
            dof.focalLength.value = Mathf.Lerp(62f, 92f, Mathf.InverseLerp(25f, 120f, CameraRig.Distance));
            dof.aperture.value = 3.2f;
        }
    }
}
