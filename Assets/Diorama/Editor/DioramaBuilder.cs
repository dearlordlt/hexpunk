using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Diorama.EditorTools
{
    public static class DioramaBuilder
    {
        const string Root = "Assets/Diorama";
        const string Art = Root + "/Generated";
        const float Half = 60f, Road = 24f, RoadHalf = 4f;

        static System.Random rng;
        static readonly List<Material> glow = new();
        static readonly List<Color> glowColor = new();
        static readonly List<float> glowDay = new(), glowNight = new();
        static readonly List<Renderer> scrollers = new(), beacons = new();
        static readonly List<Transform> spinners = new();
        static readonly List<Light> lamps = new();

        static Material asphalt, pavement, paint, plinth, soil, metal, darkMetal, glass, red, amber, green, lampHead, headLight, tailLight, beacon, holo, holoPink;
        static Material[] walls, neons, signs, adverts, carPaint;
        static readonly Color[] NeonColors =
        {
            new(0.05f, 0.95f, 1f), new(1f, 0.08f, 0.65f), new(0.55f, 0.15f, 1f), new(1f, 0.55f, 0.05f), new(0.2f, 1f, 0.45f),
        };

        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static int Ri(int n) => rng.Next(n);

        [MenuItem("Diorama/Build Cyberpunk City")]
        public static void Build()
        {
            rng = new System.Random(2077);
            glow.Clear(); glowColor.Clear(); glowDay.Clear(); glowNight.Clear();
            scrollers.Clear(); beacons.Clear(); spinners.Clear(); lamps.Clear();
            Directory.CreateDirectory(Art);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MakeMaterials();

            var city = new GameObject("City").transform;
            Ground(Group("Ground", city));
            Buildings(Group("Buildings", city));
            CentralTower(Group("Central tower", city));
            var traffic = TrafficSystem(Group("Traffic", city));
            var ambient = AmbientLife(Group("Life", city));
            StreetLamps(Group("Street lamps", city));

            var sun = new GameObject("Sun and moon").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.skybox = null;

            var cam = new GameObject("Diorama camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.fieldOfView = 32f;
            cam.farClipPlane = 800f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            PostProcessing();

            var clock = new GameObject("Day-night clock").AddComponent<DayNight>();
            clock.sun = sun;
            clock.cam = cam;
            clock.glow = glow.ToArray();
            clock.glowColor = glowColor.ToArray();
            clock.glowDay = glowDay.ToArray();
            clock.glowNight = glowNight.ToArray();
            clock.lamps = lamps.ToArray();

            var controls = cam.gameObject.AddComponent<DioramaControls>();
            controls.clock = clock;
            var rot = Quaternion.Euler(controls.pitch, controls.yaw, 0f);
            cam.transform.SetPositionAndRotation(controls.target - rot * Vector3.forward * controls.distance, rot);

            ambient.scrollers = scrollers.ToArray();
            ambient.beacons = beacons.ToArray();
            ambient.spinners = spinners.ToArray();
            clock.Apply(clock.hour);

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.shadowDistance = 330f;
                urp.shadowCascadeCount = 4;
                EditorUtility.SetDirty(urp);
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Art }))
                EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)));
            EditorSceneManager.SaveScene(scene, Root + "/CyberCity.unity");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Root + "/CyberCity.unity", true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"Diorama built: {Object.FindObjectsByType<Renderer>().Length} renderers, {lamps.Count} lamps");
        }

        // ---------------------------------------------------------------- assets

        static Material Lit(string name, Color color, float smooth = 0.3f, float metallic = 0f)
        {
            var path = $"{Art}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// Registers an emissive material that the clock dims by day and boosts at night.
        static Material Glow(Material m, Color color, float day, float night, Texture map = null)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", color * night);
            glow.Add(m); glowColor.Add(color); glowDay.Add(day); glowNight.Add(night);
            return m;
        }

        static Material Flat(string name, Color color)
        {
            var m = Lit(name, color * 0.4f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            m.SetColor("_EmissionColor", color);
            return m;
        }

        static Material Hologram(string name, Color color, Texture map)
        {
            var path = $"{Art}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            if (map != null) m.SetTexture("_BaseMap", map);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Texture2D SaveTexture(string name, int w, int h, System.Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel(x, y));
            var path = $"{Art}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Bilinear;
            imp.anisoLevel = 8;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// Invented 5x5 block glyphs that read like street signage.
        static bool[,] GlyphMask(int w, int h, int cell, int cols, int rows)
        {
            var mask = new bool[w, h];
            int stepX = w / cols, stepY = h / rows;
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                {
                    int ox = c * stepX + (stepX - 5 * cell) / 2, oy = r * stepY + (stepY - 5 * cell) / 2;
                    var on = new bool[5, 5];
                    for (int y = 0; y < 5; y += 2)
                        if (rng.NextDouble() < 0.7)
                            for (int x = Ri(2); x < 5 - Ri(2); x++) on[x, y] = true;
                    for (int k = 0; k < 2; k++)
                    {
                        int x = Ri(5), from = Ri(3);
                        for (int y = from; y < from + 3; y++) on[x, y] = true;
                    }
                    for (int x = 0; x < 5 * cell; x++)
                        for (int y = 0; y < 5 * cell; y++)
                            if (on[x / cell, y / cell]) mask[ox + x, oy + y] = true;
                }
            return mask;
        }

        static void MakeMaterials()
        {
            asphalt = Lit("Asphalt", new Color(0.045f, 0.048f, 0.065f), 0.72f);
            pavement = Lit("Pavement", new Color(0.3f, 0.3f, 0.35f), 0.45f);
            paint = Lit("RoadPaint", new Color(0.62f, 0.66f, 0.72f), 0.3f);
            plinth = Lit("Plinth", new Color(0.055f, 0.055f, 0.075f), 0.55f, 0.4f);
            soil = Lit("Strata", new Color(0.12f, 0.08f, 0.11f), 0.15f);
            metal = Lit("Metal", new Color(0.33f, 0.35f, 0.4f), 0.55f, 0.8f);
            darkMetal = Lit("DarkMetal", new Color(0.17f, 0.18f, 0.23f), 0.45f, 0.45f);
            glass = Lit("Glass", new Color(0.04f, 0.08f, 0.13f), 0.92f, 0.3f);
            red = Flat("LampRed", new Color(5f, 0.1f, 0.1f));
            amber = Flat("LampAmber", new Color(4f, 2f, 0.05f));
            green = Flat("LampGreen", new Color(0.1f, 4f, 1f));
            headLight = Flat("HeadLight", new Color(4f, 3.8f, 3f));
            tailLight = Flat("TailLight", new Color(4f, 0.05f, 0.08f));
            beacon = Flat("Beacon", new Color(7f, 0.15f, 0.15f));
            lampHead = Glow(Lit("StreetLampHead", new Color(0.5f, 0.5f, 0.55f)), new Color(0.75f, 0.85f, 1f), 0.05f, 3f);

            neons = new Material[NeonColors.Length];
            for (int i = 0; i < neons.Length; i++)
                neons[i] = Glow(Lit("Neon" + i, NeonColors[i] * 0.45f), NeonColors[i], 0.5f, 2.3f);

            // Facades: 8 x 16 window cells per tile.
            var facade = new[] { new Color(0.3f, 0.33f, 0.44f), new Color(0.5f, 0.4f, 0.45f), new Color(0.19f, 0.32f, 0.38f), new Color(0.6f, 0.6f, 0.68f) };
            var tints = new[] { new Color(1f, 0.72f, 0.38f), new Color(0.35f, 0.85f, 1f), new Color(1f, 0.35f, 0.75f), new Color(0.75f, 0.8f, 1f) };
            walls = new Material[4];
            for (int v = 0; v < 4; v++)
            {
                var lit = new Color[8, 16];
                for (int y = 0; y < 16; y++)
                {
                    bool floorOn = rng.NextDouble() < 0.12;
                    for (int x = 0; x < 8; x++)
                    {
                        var tint = rng.NextDouble() < 0.7 ? tints[v] : tints[Ri(4)];
                        lit[x, y] = floorOn || rng.NextDouble() < 0.3 ? tint * R(0.35f, 1f) : Color.black;
                    }
                }
                int variant = v;
                bool Window(int x, int y) => variant == 2 ? y % 12 >= 4 && y % 12 < 10 : x % 12 >= 2 && x % 12 < 10 && y % 12 >= 3 && y % 12 < 10;
                var albedo = SaveTexture("Facade" + v, 96, 192, (x, y) =>
                    Window(x, y) ? new Color(0.05f, 0.09f, 0.14f) : facade[variant] * ((x % 48 < 2) ? 0.7f : 1f) + new Color(0, 0, 0, 1));
                var emission = SaveTexture("Windows" + v, 96, 192, (x, y) => Window(x, y) ? lit[x / 12, y / 12] : Color.black);
                var m = Lit("Wall" + v, Color.white, 0.55f, 0.15f);
                m.SetTexture("_BaseMap", albedo);
                walls[v] = Glow(m, Color.white, 0.08f, 1.9f, emission);
            }

            signs = new Material[8];
            for (int i = 0; i < signs.Length; i++)
            {
                var mask = GlyphMask(32, 128, 4, 1, 5);
                var tex = SaveTexture("Sign" + i, 32, 128, (x, y) =>
                    x < 2 || x > 29 || y < 2 || y > 125 || mask[x, y] ? Color.white : new Color(0.07f, 0.07f, 0.07f));
                var c = NeonColors[i % NeonColors.Length];
                signs[i] = Glow(Lit("SignMat" + i, c * 0.2f), c, 0.6f, 3f, tex);
                signs[i].SetTexture("_BaseMap", tex);
            }

            adverts = new Material[4];
            for (int i = 0; i < adverts.Length; i++)
            {
                var mask = GlyphMask(256, 64, 6, 6, 1);
                Color a = NeonColors[i], b = NeonColors[(i + 2) % NeonColors.Length];
                var tex = SaveTexture("Advert" + i, 256, 64, (x, y) =>
                    mask[x, y] ? Color.white : (y < 6 || y > 57) && (x + y) % 24 < 12 ? b : Color.Lerp(a, b, x / 255f) * 0.22f + new Color(0, 0, 0, 1));
                var m = Lit("AdvertMat" + i, new Color(0.1f, 0.1f, 0.1f));
                m.SetTexture("_BaseMap", tex);
                adverts[i] = Glow(m, Color.white, 0.75f, 2.3f, tex);
            }

            var bars = SaveTexture("HoloBars", 64, 64, (x, y) =>
                new Color(1, 1, 1, y % 8 < 3 ? 0.85f : (x % 16 < 2 ? 0.5f : 0.08f)));
            holo = Hologram("HoloCyan", new Color(0.1f, 1.6f, 2f, 0.55f), bars);
            holoPink = Hologram("HoloPink", new Color(2f, 0.2f, 1.3f, 0.55f), bars);

            var paints = new[] { new Color(0.75f, 0.06f, 0.14f), new Color(0.05f, 0.45f, 0.6f), new Color(0.85f, 0.6f, 0.05f), new Color(0.35f, 0.12f, 0.6f), new Color(0.7f, 0.72f, 0.78f), new Color(0.04f, 0.04f, 0.06f) };
            carPaint = new Material[paints.Length];
            for (int i = 0; i < paints.Length; i++) carPaint[i] = Lit("CarPaint" + i, paints[i], 0.8f, 0.55f);
        }

        static void PostProcessing()
        {
            var path = Art + "/DioramaPost.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            var bloom = Add<Bloom>();
            bloom.threshold.value = 0.85f;
            bloom.intensity.value = 1.5f;
            bloom.scatter.value = 0.66f;
            Add<Tonemapping>().mode.value = TonemappingMode.ACES;
            var color = Add<ColorAdjustments>();
            color.postExposure.value = 0.25f;
            color.contrast.value = 12f;
            color.saturation.value = 12f;
            var vignette = Add<Vignette>();
            vignette.intensity.value = 0.27f;
            vignette.smoothness.value = 0.45f;
            var volume = new GameObject("Post processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- geometry

        static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// Box with UVs in world units divided by the tile size, so windows keep one size on every building.
        static Mesh BoxMesh(Vector3 s, Vector2 tile)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Face(Vector3 n, Vector3 right, Vector3 up, float w, float h)
            {
                var c = Vector3.Scale(n, s) * 0.5f;
                int i = v.Count;
                v.Add(c - right * w / 2 - up * h / 2); v.Add(c - right * w / 2 + up * h / 2);
                v.Add(c + right * w / 2 + up * h / 2); v.Add(c + right * w / 2 - up * h / 2);
                float u = tile.x > 0 ? w / tile.x : 1f, t = tile.y > 0 ? h / tile.y : 1f;
                uv.Add(new(0, 0)); uv.Add(new(0, t)); uv.Add(new(u, t)); uv.Add(new(u, 0));
                tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
            Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y);
            Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
            var m = new Mesh { name = "Box" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static MeshRenderer Box(Transform parent, Vector3 center, Vector3 size, Material mat, Vector2 tile = default, string name = "Box")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, tile);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        static MeshRenderer Shape(PrimitiveType type, Transform parent, Vector3 center, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        // ---------------------------------------------------------------- city

        static readonly (float a, float b)[] Spans = { (-59f, -29f), (-19f, 19f), (29f, 59f) };

        static void Ground(Transform g)
        {
            Box(g, new(0, -1f, 0), new(Half * 2, 2f, Half * 2), asphalt, name: "Road slab");
            Box(g, new(0, -4f, 0), new(Half * 2 - 1f, 4f, Half * 2 - 1f), soil);
            Box(g, new(0, -8f, 0), new(Half * 2 + 3f, 4f, Half * 2 + 3f), plinth);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(g, new(0, -6.2f, s * (Half + 1.55f)), new(Half * 2 + 3f, 0.35f, 0.2f), neons[0]);
                Box(g, new(s * (Half + 1.55f), -6.2f, 0), new(0.2f, 0.35f, Half * 2 + 3f), neons[1]);
                // Glowing service pipes in the cut-away layer.
                for (int i = -5; i <= 5; i++)
                {
                    Box(g, new(i * 10f + R(-2, 2), -4f + R(-1, 1), s * (Half - 0.4f)), new(R(2f, 7f), 0.3f, 0.3f), neons[Ri(5)]);
                    Box(g, new(s * (Half - 0.4f), -4f + R(-1, 1), i * 10f + R(-2, 2)), new(0.3f, 0.3f, R(2f, 7f)), neons[Ri(5)]);
                }
            }

            // Raised city blocks with a neon kerb.
            for (int ix = 0; ix < 3; ix++)
                for (int iz = 0; iz < 3; iz++)
                {
                    var (x0, x1) = Spans[ix]; var (z0, z1) = Spans[iz];
                    var c = new Vector3((x0 + x1) / 2, 0.15f, (z0 + z1) / 2);
                    float w = x1 - x0 + 2f, d = z1 - z0 + 2f;
                    Box(g, c, new(w, 0.3f, d), pavement, name: "Block");
                    var kerb = neons[(ix + iz) % 2 == 0 ? 0 : 2];
                    Box(g, c + new Vector3(0, 0.16f, d / 2 - 0.1f), new(w, 0.04f, 0.14f), kerb);
                    Box(g, c + new Vector3(0, 0.16f, -d / 2 + 0.1f), new(w, 0.04f, 0.14f), kerb);
                    Box(g, c + new Vector3(w / 2 - 0.1f, 0.16f, 0), new(0.14f, 0.04f, d), kerb);
                    Box(g, c + new Vector3(-w / 2 + 0.1f, 0.16f, 0), new(0.14f, 0.04f, d), kerb);
                }

            // Lane dashes and crossings.
            foreach (float road in new[] { -Road, Road })
            {
                for (float p = -Half + 1.5f; p < Half; p += 4f)
                {
                    if (Mathf.Abs(Mathf.Abs(p) - Road) < 8f) continue;
                    Box(g, new(road, 0.01f, p), new(0.18f, 0.02f, 2f), paint);
                    Box(g, new(p, 0.01f, road), new(2f, 0.02f, 0.18f), paint);
                }
                foreach (float cross in new[] { -Road, Road })
                    for (float o = -3.2f; o <= 3.3f; o += 1.1f)
                        foreach (float side in new[] { -5.4f, 5.4f })
                        {
                            Box(g, new(road + o, 0.012f, cross + side), new(0.55f, 0.02f, 1.6f), paint);
                            Box(g, new(cross + side, 0.012f, road + o), new(1.6f, 0.02f, 0.55f), paint);
                        }
            }
        }

        static void Buildings(Transform g)
        {
            for (int ix = 0; ix < 3; ix++)
                for (int iz = 0; iz < 3; iz++)
                {
                    if (ix == 1 && iz == 1) continue;
                    var (x0, x1) = Spans[ix]; var (z0, z1) = Spans[iz];
                    int nx = x1 - x0 > 32 ? 3 : 2, nz = z1 - z0 > 32 ? 3 : 2;
                    float w = (x1 - x0) / nx, d = (z1 - z0) / nz;
                    bool corner = ix != 1 && iz != 1;
                    for (int i = 0; i < nx; i++)
                        for (int j = 0; j < nz; j++)
                        {
                            var at = new Vector3(x0 + w * (i + 0.5f), 0.3f, z0 + d * (j + 0.5f));
                            float height = rng.NextDouble() < 0.18 ? R(3f, 6f) : R(8f, corner ? 30f : 22f);
                            Building(g, at, w - R(1.6f, 3.4f), d - R(1.6f, 3.4f), height);
                        }
                }
        }

        static void Building(Transform parent, Vector3 at, float w, float d, float height)
        {
            var b = Group("Building", parent);
            b.localPosition = at;
            var wall = walls[Ri(walls.Length)];
            var neon = neons[Ri(neons.Length)];
            var tile = new Vector2(8 * 1.15f, 16 * 1.35f);
            int tiers = height > 18 ? 3 : height > 10 ? 2 : 1;
            float y = 0, tw = w, td = d;

            Box(b, new(0, 0.9f, 0), new(w + 0.35f, 1.8f, d + 0.35f), darkMetal);
            // Lit shop fronts.
            Box(b, new(0, 0.85f, -(d + 0.35f) / 2), new(w * 0.7f, 1.1f, 0.08f), neons[Ri(neons.Length)]);
            Box(b, new((w + 0.35f) / 2, 0.85f, 0), new(0.08f, 1.1f, d * 0.55f), neons[Ri(neons.Length)]);

            for (int t = 0; t < tiers; t++)
            {
                float h = height / tiers * (t == 0 ? 1.25f : 0.875f);
                Box(b, new(0, y + h / 2, 0), new(tw, h, td), wall, tile, "Tier");
                y += h;
                Box(b, new(0, y + 0.15f, 0), new(tw + 0.3f, 0.3f, td + 0.3f), darkMetal);
                if (rng.NextDouble() < 0.65)
                {
                    Box(b, new(0, y - 0.1f, -td / 2 - 0.08f), new(tw, 0.14f, 0.08f), neon);
                    Box(b, new(0, y - 0.1f, td / 2 + 0.08f), new(tw, 0.14f, 0.08f), neon);
                    Box(b, new(-tw / 2 - 0.08f, y - 0.1f, 0), new(0.08f, 0.14f, td), neon);
                    Box(b, new(tw / 2 + 0.08f, y - 0.1f, 0), new(0.08f, 0.14f, td), neon);
                }
                if (t < tiers - 1) { tw *= R(0.66f, 0.82f); td *= R(0.66f, 0.82f); }
            }

            // Corner light strips.
            if (rng.NextDouble() < 0.35)
                foreach (float sx in new[] { -1f, 1f })
                    Box(b, new(sx * (w / 2 + 0.05f), height * 0.22f + 1f, -d / 2 - 0.05f), new(0.16f, height * 0.4f, 0.16f), neon);

            // Vertical signs that stick out from a face.
            int signCount = height > 7 ? 1 + Ri(2) : 0;
            for (int i = 0; i < signCount; i++)
            {
                float sh = Mathf.Min(R(4f, 8f), height * 0.6f), sy = R(2.2f, Mathf.Max(2.4f, height / tiers - sh)) + sh / 2;
                int face = Ri(4);
                var rot = Quaternion.Euler(0, face * 90, 0);
                float outward = (face % 2 == 0 ? d : w) / 2 + 0.75f, along = R(-0.3f, 0.3f) * (face % 2 == 0 ? w : d);
                var sign = Box(b, rot * new Vector3(along, sy, -outward), new(0.25f, sh, 1.3f), signs[Ri(signs.Length)], name: "Sign");
                sign.transform.localRotation = rot;
            }

            // Wide advert screens.
            if (height > 11 && rng.NextDouble() < 0.4)
            {
                int face = Ri(4);
                var rot = Quaternion.Euler(0, face * 90, 0);
                float span = face % 2 == 0 ? w : d, depth = (face % 2 == 0 ? d : w) / 2 + 0.12f;
                var screen = Box(b, rot * new Vector3(0, R(4f, height / tiers), -depth), new(span * 0.85f, span * 0.3f, 0.12f), adverts[Ri(adverts.Length)], name: "Screen");
                screen.transform.localRotation = rot;
                scrollers.Add(screen);
            }

            // Roof clutter.
            for (int i = 0; i < 2 + Ri(3); i++)
                Box(b, new(R(-0.35f, 0.35f) * tw, y + 0.65f, R(-0.35f, 0.35f) * td), new(R(0.6f, 1.6f), R(0.4f, 1f), R(0.6f, 1.6f)), metal);
            if (rng.NextDouble() < 0.3)
                Shape(PrimitiveType.Cylinder, b, new(tw * 0.22f, y + 1.3f, td * 0.22f), new(1.6f, 0.9f, 1.6f), darkMetal);
            if (height > 14 && rng.NextDouble() < 0.7)
            {
                float mast = R(2.5f, 6f);
                Box(b, new(-tw * 0.25f, y + mast / 2, -td * 0.25f), new(0.14f, mast, 0.14f), metal);
                beacons.Add(Shape(PrimitiveType.Sphere, b, new(-tw * 0.25f, y + mast, -td * 0.25f), Vector3.one * 0.4f, beacon));
            }
        }

        static void CentralTower(Transform g)
        {
            var tile = new Vector2(8 * 1.15f, 16 * 1.35f);
            // Plaza rings.
            for (int ring = 0; ring < 2; ring++)
            {
                float r = 12f + ring * 4.5f;
                for (int i = 0; i < 40; i++)
                {
                    var rot = Quaternion.Euler(0, i * 9f, 0);
                    var seg = Box(g, rot * new Vector3(0, 0.34f, r), new(r * 0.12f, 0.06f, 0.22f), neons[ring == 0 ? 1 : 0]);
                    seg.transform.localRotation = rot;
                }
            }
            (float y, float h, float w)[] tiers = { (0.3f, 8f, 12f), (8.3f, 18f, 8.5f), (26.3f, 15f, 6.5f), (41.3f, 9f, 4.5f) };
            for (int t = 0; t < tiers.Length; t++)
            {
                var (y, h, w) = tiers[t];
                Box(g, new(0, y + h / 2, 0), new(w, h, w), walls[t % 2 == 0 ? 2 : 0], tile, "Core");
                Box(g, new(0, y + h + 0.25f, 0), new(w + 1f, 0.5f, w + 1f), darkMetal);
                Box(g, new(0, y + h + 0.55f, 0), new(w + 1.05f, 0.12f, w + 1.05f), neons[t % 2]);
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        Box(g, new(sx * (w / 2 + 0.2f), y + h / 2, sz * (w / 2 + 0.2f)), new(0.35f, h, 0.35f), t % 2 == 0 ? neons[0] : neons[1]);
            }
            Box(g, new(0, 55.5f, 0), new(0.35f, 10f, 0.35f), metal);
            beacons.Add(Shape(PrimitiveType.Sphere, g, new(0, 60.8f, 0), Vector3.one * 0.9f, beacon));

            HoloRing(g, 30f, 9f, 1.4f, holo);
            HoloRing(g, 44f, 6.5f, 1f, holoPink);

            var boards = Group("Holo billboards", g);
            boards.localPosition = new Vector3(0, 19f, 0);
            for (int i = 0; i < 3; i++)
            {
                var rot = Quaternion.Euler(0, i * 120f, 0);
                var panel = Box(boards, rot * new Vector3(0, 0, -8.4f), new(7f, 4.2f, 0.04f), i == 1 ? holo : holoPink);
                panel.transform.localRotation = rot;
                panel.shadowCastingMode = ShadowCastingMode.Off;
            }
            spinners.Add(boards);
        }

        static void HoloRing(Transform parent, float y, float radius, float height, Material mat)
        {
            var ring = Group("Holo ring", parent);
            ring.localPosition = new Vector3(0, y, 0);
            for (int i = 0; i < 28; i++)
            {
                if (i % 7 == 6) continue;
                var rot = Quaternion.Euler(0, i * 360f / 28f, 0);
                var seg = Box(ring, rot * new Vector3(0, 0, radius), new(radius * 0.21f, height, 0.04f), mat);
                seg.transform.localRotation = rot;
                seg.shadowCastingMode = ShadowCastingMode.Off;
            }
            spinners.Add(ring);
        }

        static Transform Car(Transform parent, Vector3 dir)
        {
            var car = Group("Car", parent);
            car.localRotation = Quaternion.LookRotation(dir);
            var body = carPaint[Ri(carPaint.Length)];
            float len = R(2.8f, 3.4f);
            Box(car, new(0, 0.55f, 0), new(1.6f, 0.55f, len), body);
            Box(car, new(0, 1.05f, -0.2f), new(1.45f, 0.5f, len * 0.5f), glass);
            foreach (float sx in new[] { -0.55f, 0.55f })
            {
                Box(car, new(sx, 0.6f, len / 2), new(0.34f, 0.18f, 0.08f), headLight);
                Box(car, new(sx, 0.6f, -len / 2), new(0.38f, 0.16f, 0.08f), tailLight);
                Box(car, new(sx * 1.4f, 0.3f, len * 0.3f), new(0.2f, 0.55f, 0.6f), darkMetal);
                Box(car, new(sx * 1.4f, 0.3f, -len * 0.3f), new(0.2f, 0.55f, 0.6f), darkMetal);
            }
            if (rng.NextDouble() < 0.4) Box(car, new(0, 0.2f, 0), new(1.2f, 0.06f, len * 0.8f), neons[Ri(neons.Length)]);
            return car;
        }

        static Traffic TrafficSystem(Transform g)
        {
            var traffic = g.gameObject.AddComponent<Traffic>();
            traffic.red = red; traffic.amber = amber; traffic.green = green;
            var lanes = new List<Lane>();
            foreach (float road in new[] { -Road, Road })
                foreach (float sign in new[] { 1f, -1f })
                    foreach (bool ew in new[] { true, false })
                    {
                        // Right-hand traffic.
                        float offset = road + (ew ? -sign : sign) * 2f;
                        var dir = ew ? new Vector3(sign, 0, 0) : new Vector3(0, 0, sign);
                        var lane = new Lane
                        {
                            eastWest = ew,
                            dir = dir,
                            start = (ew ? new Vector3(0, 0, offset) : new Vector3(offset, 0, 0)) - dir * 62f,
                            stops = new[] { 62f - Road - 7.8f, 62f + Road - 7.8f },
                            cars = new Transform[7],
                        };
                        for (int i = 0; i < lane.cars.Length; i++)
                        {
                            lane.cars[i] = Car(g, dir);
                            lane.cars[i].position = lane.start + dir * (124f / 7f * i + R(2f, 8f));
                        }
                        lanes.Add(lane);
                    }
            traffic.lanes = lanes.ToArray();

            var ewLamps = new List<Renderer>(); var nsLamps = new List<Renderer>();
            foreach (float x in new[] { -Road, Road })
                foreach (float z in new[] { -Road, Road })
                    foreach (float sx in new[] { -1f, 1f })
                        foreach (float sz in new[] { -1f, 1f })
                        {
                            var at = new Vector3(x + sx * 4.6f, 0, z + sz * 4.6f);
                            Box(g, at + Vector3.up * 2.2f, new(0.2f, 4.4f, 0.2f), darkMetal);
                            Box(g, at + Vector3.up * 4.5f, new(0.5f, 0.5f, 0.5f), darkMetal);
                            ewLamps.Add(Box(g, at + new Vector3(sx * 0.27f, 4.5f, 0), new(0.06f, 0.34f, 0.34f), red));
                            nsLamps.Add(Box(g, at + new Vector3(0, 4.5f, sz * 0.27f), new(0.34f, 0.34f, 0.06f), green));
                        }
            traffic.eastWestLamps = ewLamps.ToArray();
            traffic.northSouthLamps = nsLamps.ToArray();
            return traffic;
        }

        static Ambient AmbientLife(Transform g)
        {
            var life = g.gameObject.AddComponent<Ambient>();

            var trailMats = new Material[NeonColors.Length];
            for (int i = 0; i < trailMats.Length; i++) trailMats[i] = Hologram("Trail" + i, NeonColors[i] * 1.4f, null);

            var flyers = new List<Flyer>();
            for (int i = 0; i < 18; i++)
            {
                var body = Group("Sky car", g);
                int c = Ri(NeonColors.Length);
                Box(body, Vector3.zero, new(1.2f, 0.45f, 2.6f), carPaint[Ri(carPaint.Length)]);
                Box(body, new(0, 0.35f, 0.3f), new(0.9f, 0.35f, 1.1f), glass);
                Box(body, new(0, -0.28f, 0), new(1f, 0.08f, 1.8f), neons[c]);
                Box(body, new(0, 0, 1.32f), new(0.7f, 0.14f, 0.06f), headLight);
                Box(body, new(0, 0, -1.32f), new(0.9f, 0.14f, 0.06f), tailLight);
                var trail = new GameObject("Trail").AddComponent<TrailRenderer>();
                trail.transform.SetParent(body, false);
                trail.transform.localPosition = new Vector3(0, 0, -1.4f);
                trail.time = 0.7f;
                trail.startWidth = 0.32f;
                trail.endWidth = 0f;
                trail.sharedMaterial = trailMats[c];
                trail.shadowCastingMode = ShadowCastingMode.Off;
                var f = new Flyer
                {
                    body = body,
                    radius = new Vector2(R(30f, 54f), R(30f, 54f)),
                    height = 33f + i % 6 * 2.6f,
                    phase = R(0f, 6.28f),
                    speed = R(0.14f, 0.3f) * (i % 3 == 0 ? -1f : 1f),
                };
                body.position = new Vector3(Mathf.Cos(f.phase) * f.radius.x, f.height, Mathf.Sin(f.phase) * f.radius.y);
                flyers.Add(f);
            }
            life.flyers = flyers.ToArray();

            // Monorail: deck, rails and pillars over the inner ring road.
            for (float d = 0; d < 4 * (2 * (Road - 9f) + Mathf.PI * 0.5f * 9f); d += 2f)
            {
                Vector3 a = life.TrackPoint(d), b = life.TrackPoint(d + 2.05f);
                var seg = Group("Track", g);
                seg.SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(b - a));
                Box(seg, new(0, -0.35f, 0), new(1.3f, 0.35f, (b - a).magnitude + 0.05f), darkMetal);
                Box(seg, new(0.68f, -0.35f, 0), new(0.06f, 0.12f, (b - a).magnitude), neons[2]);
                Box(seg, new(-0.68f, -0.35f, 0), new(0.06f, 0.12f, (b - a).magnitude), neons[2]);
            }
            foreach (float road in new[] { -Road, Road })
                foreach (float p in new[] { -10f, 0f, 10f })
                {
                    Box(g, new(p, 4.25f, road), new(0.6f, 8.5f, 0.6f), metal);
                    Box(g, new(road, 4.25f, p), new(0.6f, 8.5f, 0.6f), metal);
                }
            var train = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                var car = Group("Train car", g);
                Box(car, new(0, 0.7f, 0), new(1.8f, 1.6f, 5f), metal);
                Box(car, new(0, 0.9f, 0), new(1.86f, 0.6f, 4.4f), headLight);
                Box(car, new(0, 0.1f, 0), new(1.9f, 0.14f, 5.02f), neons[i == 0 || i == 5 ? 1 : 0]);
                car.position = life.TrackPoint(-i * 5.4f);
                train.Add(car);
            }
            life.trainCars = train.ToArray();

            var walkers = new List<Walker>();
            var coats = new[] { carPaint[0], carPaint[1], carPaint[2], carPaint[4], neons[1], neons[0] };
            for (int ix = 0; ix < 3; ix++)
                for (int iz = 0; iz < 3; iz++)
                {
                    var (x0, x1) = Spans[ix]; var (z0, z1) = Spans[iz];
                    var center = new Vector3((x0 + x1) / 2, 0.75f, (z0 + z1) / 2);
                    int count = ix == 1 && iz == 1 ? 26 : 9;
                    for (int i = 0; i < count; i++)
                    {
                        var body = Shape(PrimitiveType.Capsule, g, center, new(0.42f, 0.5f, 0.42f), coats[Ri(coats.Length)]).transform;
                        float inset = ix == 1 && iz == 1 ? R(0.2f, 11f) : R(0.1f, 0.8f);
                        walkers.Add(new Walker
                        {
                            body = body,
                            center = center,
                            half = new Vector2((x1 - x0) / 2 + 0.6f - inset, (z1 - z0) / 2 + 0.6f - inset),
                            offset = R(0f, 200f),
                            speed = R(0.8f, 1.9f) * (rng.Next(2) == 0 ? 1 : -1),
                        });
                        body.position = center + new Vector3(R(-10, 10), 0, -((z1 - z0) / 2 + 0.6f - inset));
                    }
                }
            life.walkers = walkers.ToArray();
            return life;
        }

        static void StreetLamps(Transform g)
        {
            void Lamp(Vector3 at, Vector3 toRoad, Color color)
            {
                Box(g, at + Vector3.up * 2f, new(0.14f, 4f, 0.14f), darkMetal);
                Box(g, at + Vector3.up * 4f + toRoad * 0.6f, new(0.3f + Mathf.Abs(toRoad.x), 0.14f, 0.3f + Mathf.Abs(toRoad.z)), lampHead);
                var l = new GameObject("Lamp light").AddComponent<Light>();
                l.transform.SetParent(g, false);
                l.transform.localPosition = at + Vector3.up * 3.6f + toRoad * 1.2f;
                l.type = LightType.Point;
                l.color = color;
                l.range = 17f;
                l.intensity = 14f;
                l.shadows = LightShadows.None;
                lamps.Add(l);
            }
            var cyan = new Color(0.25f, 0.85f, 1f);
            var pink = new Color(1f, 0.25f, 0.7f);
            foreach (float road in new[] { -Road, Road })
                foreach (float p in new[] { -52f, -38f, -12f, 12f, 38f, 52f })
                {
                    float side = Mathf.Abs(p) == 38f || p == 12f ? 1f : -1f;
                    var colorA = side > 0 ? cyan : pink;
                    Lamp(new(road + side * 4.5f, 0.3f, p), new(-side, 0, 0), colorA);
                    Lamp(new(p, 0.3f, road + side * 4.5f), new(0, 0, -side), colorA);
                }
        }
    }
}
