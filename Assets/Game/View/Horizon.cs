using System.Collections.Generic;
using UnityEngine;

namespace Hexpunk.View
{
    /// The megacity on the far shore: real towers in a wide ring, so they shift against each other as the view turns.
    public sealed class Horizon : MonoBehaviour
    {
        sealed class Group { public TileKit.Entry Model; public readonly List<Matrix4x4> At = new List<Matrix4x4>(); }

        readonly List<Group> groups = new List<Group>();
        readonly List<Matrix4x4> traffic = new List<Matrix4x4>(), beams = new List<Matrix4x4>();
        Vector4[] lanes, lights;            // angle, radius, height, speed
        RenderParams solid, holo;
        TileKit.Entry car;
        Mesh beam;
        Camera cam;

        public void Setup(TileKit kit, Material cityMat, Material holoMat, Camera camera)
        {
            cam = camera;
            var world = new Bounds(Vector3.zero, Vector3.one * 4000f);
            var a = new Material(cityMat) { enableInstancing = true }; var b = new Material(holoMat) { enableInstancing = true };
            // Always lively, whatever happens in the player's own city.
            a.SetVector("_State", new Vector4(0.85f, 1f, -100f, 0f)); b.SetVector("_State", new Vector4(0.85f, 1f, -100f, 0f));
            solid = new RenderParams(a) { worldBounds = world, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            holo = new RenderParams(b) { worldBounds = world };
            car = kit.Get("Prop_SkyCar");

            string[] low = { "Habitat_1_a", "Habitat_1_b", "Commerce_1_a", "Industry_1_a", "Science_1_a" };
            string[] tall = { "Habitat_2_a", "Habitat_2_b", "Commerce_2_a", "Commerce_2_b", "Commerce_2_a", "Commerce_2_b", "Industry_2_a", "Science_2_b" };
            string[] icons = { "Landmark_ZaibatsuSpire", "Landmark_ZaibatsuSpire", "Landmark_OracleCore" };
            var by = new Dictionary<string, Group>();
            void Put(string name, Vector3 at, float yaw, Vector3 scale)
            {
                if (!by.TryGetValue(name, out var g)) { by[name] = g = new Group { Model = kit.Get(name) }; groups.Add(g); }
                g.At.Add(Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), scale));
            }

            var r = new System.Random(2077);
            float R(float x, float y) => x + (float)r.NextDouble() * (y - x);
            for (int i = 0; i < 1500; i++)
            {
                float angle = R(0f, Mathf.PI * 2f), radius = Mathf.Lerp(330f, 640f, Mathf.Pow((float)r.NextDouble(), 0.8f));
                // Downtowns with quieter stretches between them.
                float dense = Mathf.PerlinNoise(Mathf.Cos(angle) * 2.3f + 7f, Mathf.Sin(angle) * 2.3f + 3f);
                dense = Mathf.Clamp01((dense - 0.3f) * 2.4f);
                if (r.NextDouble() > 0.25f + dense * 0.75f) continue;
                var at = new Vector3(Mathf.Sin(angle) * radius, -2f, Mathf.Cos(angle) * radius);
                double roll = r.NextDouble();
                if (roll < 0.012f + dense * 0.012f) { float s = R(3.2f, 5.2f); Put(icons[r.Next(icons.Length)], at, R(0, 360), new Vector3(s, s * R(1f, 1.35f), s)); }
                else if (roll < 0.25f + dense * 0.45f) { float s = R(3.4f, 5.4f); Put(tall[r.Next(tall.Length)], at, R(0, 360), new Vector3(s, s * R(0.6f, 0.9f + dense * 0.9f), s)); }
                else { float s = R(4f, 7f); Put(low[r.Next(low.Length)], at, R(0, 360), new Vector3(s, s * R(0.6f, 1.3f), s)); }
            }

            lanes = new Vector4[260];
            for (int i = 0; i < lanes.Length; i++)
            {
                int lane = r.Next(7);       // a few busy air corridors instead of a random swarm
                lanes[i] = new Vector4(R(0, Mathf.PI * 2f), 300f + lane * 38f, 22f + lane * 7.5f + R(-0.7f, 0.7f), (lane % 2 == 0 ? 1f : -1f) * R(0.012f, 0.016f));
            }
            lights = new Vector4[9];
            for (int i = 0; i < lights.Length; i++) lights[i] = new Vector4(i * Mathf.PI * 2f / lights.Length + R(-0.25f, 0.25f), R(400f, 520f), R(0, 6.28f), R(0.12f, 0.25f));
            beam = Beam();
        }

        /// A slim upside-down cone, bright kind of light that sweeps the clouds.
        static Mesh Beam()
        {
            var s = new MeshSink();
            const int N = 10;
            var c = (Color32)new Color(0.45f, 0.5f, 1f, 1f);
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)), up = Vector3.up * 230f;
                s.Quad(p, p * 9f + up, q * 9f + up, q, c, Surface.Neon, Vector2.zero, new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), i * 0.1f);
            }
            return s.Build("Beam");
        }

        void Update()
        {
            // Looking down at the table the far shore is out of sight, so it costs nothing there.
            if (cam.transform.eulerAngles.x - cam.fieldOfView * 0.5f > 4f && cam.transform.eulerAngles.x < 90f) return;
            foreach (var g in groups)
            {
                Draw(g.Model.Solid, g.At, solid);
                Draw(g.Model.Holo, g.At, holo);
            }
            float t = Main.Clock;
            traffic.Clear(); beams.Clear();
            foreach (var l in lanes)
            {
                float a = l.x + t * l.w;
                var dir = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * Mathf.Sign(l.w);
                traffic.Add(Matrix4x4.TRS(new Vector3(Mathf.Sin(a) * l.y, l.z, Mathf.Cos(a) * l.y), Quaternion.LookRotation(dir), Vector3.one * 3.6f));
            }
            Draw(car.Solid, traffic, solid);
            foreach (var l in lights)
                beams.Add(Matrix4x4.TRS(new Vector3(Mathf.Sin(l.x) * l.y, 0, Mathf.Cos(l.x) * l.y),
                    Quaternion.Euler(Mathf.Sin(t * l.w + l.z) * 24f, 0, Mathf.Cos(t * l.w * 0.8f + l.z) * 24f), Vector3.one));
            Draw(beam, beams, holo);
        }

        static void Draw(Mesh m, List<Matrix4x4> at, RenderParams rp)
        {
            if (m == null) return;
            for (int i = 0; i < at.Count; i += 500) Graphics.RenderMeshInstanced(rp, m, 0, at, Mathf.Min(500, at.Count - i), i);
        }
    }
}
