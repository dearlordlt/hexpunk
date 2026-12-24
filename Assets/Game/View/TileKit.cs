using System;
using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;

namespace Hexpunk.View
{
    /// What a surface is; the city shader decides how each kind looks. Keep in step with City.hlsl.
    public enum Surface { Solid, Window, Neon, Leaf, Ad, Lamp, Warn, Water, Grow, Paint, Glass, Rim, Road, Track, Ground = 20 }

    /// Every model from Blender, baked into the one vertex format the city shader reads.
    public sealed class TileKit : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string Name;
            public Mesh Solid, Holo;
        }

        public Entry[] Entries;
        Dictionary<string, Entry> byName;
        readonly Dictionary<string, List<Entry>> variants = new Dictionary<string, List<Entry>>();

        public Entry Get(string name)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, Entry>();
                foreach (var e in Entries) byName[e.Name] = e;
            }
            return byName.TryGetValue(name, out var x) ? x : null;
        }

        public Entry Building(Edge type, int level, int pick)
        {
            string key = type + "_" + level + "_";
            if (!variants.TryGetValue(key, out var list))
            {
                variants[key] = list = new List<Entry>();
                foreach (var e in Entries) if (e.Name.StartsWith(key, StringComparison.Ordinal)) list.Add(e);
            }
            return list.Count == 0 ? null : list[pick % list.Count];
        }
    }

    public static class Palette
    {
        /// Signature colour per edge type: Habitat, Industry, Commerce, Food, Fun, Park, Science, Road, Maglev, Any.
        public static readonly Color[] Main =
        {
            new Color(1.00f, 0.50f, 0.10f), new Color(1.00f, 0.13f, 0.05f), new Color(0.05f, 0.42f, 1.00f), new Color(0.55f, 1.00f, 0.08f),
            new Color(1.00f, 0.05f, 0.62f), new Color(0.04f, 0.95f, 0.45f), new Color(0.50f, 0.22f, 1.00f), new Color(0.75f, 0.72f, 0.85f),
            new Color(0.15f, 1.00f, 0.95f), new Color(1.00f, 0.85f, 0.45f),
        };

        public static readonly Color[] Second =
        {
            new Color(1.00f, 0.12f, 0.42f), new Color(1.00f, 0.62f, 0.05f), new Color(0.10f, 0.95f, 1.00f), new Color(0.75f, 0.15f, 1.00f),
            new Color(0.10f, 0.80f, 1.00f), new Color(1.00f, 0.30f, 0.65f), new Color(0.30f, 0.90f, 1.00f), Color.white,
            new Color(1.00f, 0.10f, 0.70f), new Color(1.00f, 0.15f, 0.60f),
        };

        public static readonly Color[] Factions =
        {
            new Color(0.25f, 0.55f, 1.0f), new Color(1.0f, 0.15f, 0.6f), new Color(0.15f, 1.0f, 0.45f), new Color(0.65f, 0.35f, 1.0f),
        };

        public static readonly Color Good = new Color(0.2f, 1f, 0.6f), Bad = new Color(1f, 0.2f, 0.25f);

        public static Color MoodColor(float mood) =>
            mood < 0.5f ? Color.Lerp(new Color(1f, 0.16f, 0.2f), new Color(1f, 0.72f, 0.15f), mood * 2f)
                        : Color.Lerp(new Color(1f, 0.72f, 0.15f), new Color(0.2f, 1f, 0.62f), Mathf.Clamp01((mood - 0.5f) * 2.6f));
    }

    /// Where hexes are in the world: flat sides face the six directions, 0 is +X and they run clockwise.
    public static class Layout
    {
        public const float Size = 5f;
        public static readonly float Inner = Size * Mathf.Sqrt(3f) / 2f;

        public static Vector3 World(Hex h) => new Vector3(Size * Mathf.Sqrt(3f) * (h.Q + h.R * 0.5f), 0f, -Size * 1.5f * h.R);
        public static Vector3 Dir(float d) { float a = -d * Mathf.PI / 3f; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
        /// Corner between side d and side d+1.
        public static Vector3 Corner(int d) => Dir(d + 0.5f) * Size;

        public static Hex At(Vector3 p)
        {
            float r = -p.z / (Size * 1.5f), q = p.x / (Size * Mathf.Sqrt(3f)) - r * 0.5f, s = -q - r;
            int rq = Mathf.RoundToInt(q), rr = Mathf.RoundToInt(r), rs = Mathf.RoundToInt(s);
            float dq = Mathf.Abs(rq - q), dr = Mathf.Abs(rr - r), ds = Mathf.Abs(rs - s);
            if (dq > dr && dq > ds) rq = -rr - rs; else if (dr > ds) rr = -rq - rs;
            return new Hex(rq, rr);
        }
    }

    /// Collects geometry for one combined mesh.
    public sealed class MeshSink
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Color32> c = new List<Color32>();
        readonly List<Vector4> uv = new List<Vector4>();
        readonly List<int> tri = new List<int>();

        sealed class Data { public Vector3[] V, N; public Color32[] C; public Vector4[] U; public int[] T; }
        static readonly Dictionary<Mesh, Data> cache = new Dictionary<Mesh, Data>();

        public bool Empty => tri.Count == 0;
        public void Clear() { v.Clear(); n.Clear(); c.Clear(); uv.Clear(); tri.Clear(); }

        public void Add(Mesh m, Matrix4x4 at, float seed)
        {
            if (m == null) return;
            if (!cache.TryGetValue(m, out var d))
            {
                var u = new List<Vector4>();
                m.GetUVs(0, u);
                cache[m] = d = new Data { V = m.vertices, N = m.normals, C = m.colors32, U = u.ToArray(), T = m.triangles };
            }
            int first = v.Count;
            for (int i = 0; i < d.V.Length; i++)
            {
                v.Add(at.MultiplyPoint3x4(d.V[i]));
                n.Add(at.MultiplyVector(d.N[i]).normalized);
                c.Add(d.C[i]);
                var q = d.U[i];
                q.w = Mathf.Repeat(q.w + seed, 1f);
                uv.Add(q);
            }
            for (int i = 0; i < d.T.Length; i++) tri.Add(d.T[i] + first);
        }

        /// Corners clockwise as seen from the front.
        public void Quad(Vector3 a, Vector3 b, Vector3 e, Vector3 f, Color32 col, Surface kind, Vector2 ua, Vector2 ub, Vector2 ue, Vector2 uf, float seed = 0f)
        {
            int i = v.Count;
            var nor = Vector3.Cross(b - a, e - a).normalized;
            v.Add(a); v.Add(b); v.Add(e); v.Add(f);
            for (int k = 0; k < 4; k++) { n.Add(nor); c.Add(col); }
            uv.Add(new Vector4(ua.x, ua.y, (int)kind, seed)); uv.Add(new Vector4(ub.x, ub.y, (int)kind, seed));
            uv.Add(new Vector4(ue.x, ue.y, (int)kind, seed)); uv.Add(new Vector4(uf.x, uf.y, (int)kind, seed));
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 e, Color32 col, int kind, float seed = 0f)
        {
            int i = v.Count;
            var nor = Vector3.Cross(b - a, e - a).normalized;
            foreach (var p in new[] { a, b, e }) { v.Add(p); n.Add(nor); c.Add(col); uv.Add(new Vector4(p.x, p.z, kind, seed)); }
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
        }

        public Mesh Build(string name, Mesh reuse = null)
        {
            var m = reuse != null ? reuse : new Mesh { name = name };
            m.Clear();
            m.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
