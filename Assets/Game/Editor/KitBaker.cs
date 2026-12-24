using System;
using System.Collections.Generic;
using System.IO;
using Hexpunk.Core;
using Hexpunk.View;
using UnityEditor;
using UnityEngine;

namespace Hexpunk.EditorTools
{
    /// Converts Models/kit.fbx into Resources/TileKit.asset.
    public static class KitBaker
    {
        const string Fbx = "Assets/Game/Models/kit.fbx", Out = "Assets/Game/Resources/TileKit.asset";

        [MenuItem("Hexpunk/Bake models")]
        public static void Bake()
        {
            AssetDatabase.ImportAsset(Fbx);
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.isReadable = true;
            imp.importAnimation = false; imp.importCameras = false; imp.importLights = false;
            imp.importNormals = ModelImporterNormals.Calculate;
            imp.normalSmoothingAngle = 40f;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.optimizeMeshPolygons = false; imp.optimizeMeshVertices = false;
            imp.SaveAndReimport();

            AssetDatabase.DeleteAsset(Out);
            var kit = ScriptableObject.CreateInstance<TileKit>();
            AssetDatabase.CreateAsset(kit, Out);
            var entries = new List<TileKit.Entry>();
            foreach (var mf in AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).GetComponentsInChildren<MeshFilter>())
            {
                var e = new TileKit.Entry { Name = mf.name, Solid = Convert(mf, false), Holo = Convert(mf, true) };
                foreach (var m in new[] { e.Solid, e.Holo }) if (m != null) AssetDatabase.AddObjectToAsset(m, kit);
                entries.Add(e);
            }
            kit.Entries = entries.ToArray();
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"HEXPUNK kit: {entries.Count} models");
        }

        static Mesh Convert(MeshFilter mf, bool holo)
        {
            var src = mf.sharedMesh;
            var mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
            var at = mf.transform.localToWorldMatrix;
            Vector3[] sv = src.vertices, sn = src.normals; var su = src.uv;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var uv = new List<Vector4>(); var tri = new List<int>();
            var (main, second) = Colors(mf.name);
            for (int s = 0; s < src.subMeshCount; s++)
            {
                string mat = mats[s].name;
                if (mat == "holo" != holo) continue;
                var (kind, color, smooth) = Look(mat, main, second);
                foreach (int i in src.GetTriangles(s))
                {
                    tri.Add(v.Count);
                    v.Add(at.MultiplyPoint3x4(sv[i])); n.Add(at.MultiplyVector(sn[i]).normalized);
                    c.Add(new Color(color.r, color.g, color.b, smooth));
                    uv.Add(new Vector4(su[i].x, su[i].y, (int)kind, 0));
                }
                if (kind == Surface.Paint)
                    // Painted parts get their own colour per height, so stacks look patched together.
                    for (int i = tri.Count - src.GetTriangles(s).Length; i < tri.Count; i++)
                    {
                        int k = tri[i] - tri[i] % 3;
                        float y = (v[k].y + v[Mathf.Min(k + 1, v.Count - 1)].y + v[Mathf.Min(k + 2, v.Count - 1)].y) / 3f;
                        var q = uv[tri[i]]; q.w = Mathf.Repeat(Mathf.Floor(y * 1.8f) * 0.382f, 1f); uv[tri[i]] = q;
                    }
            }
            if (tri.Count == 0) return null;
            var m = new Mesh { name = mf.name + (holo ? " holo" : "") };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            MeshUtility.Optimize(m);
            return m;
        }

        static (Color, Color) Colors(string name)
        {
            foreach (Edge t in Enum.GetValues(typeof(Edge)))
                if (name.StartsWith(t + "_", StringComparison.Ordinal)) return (Palette.Main[(int)t], Palette.Second[(int)t]);
            switch (name)
            {
                case "Landmark_ZaibatsuSpire": return (new Color(0.1f, 0.55f, 1f), new Color(1f, 0.05f, 0.3f));
                case "Landmark_NightMarket": return (new Color(1f, 0.5f, 0.05f), new Color(1f, 0.06f, 0.4f));
                case "Landmark_Biodome": return (new Color(0.1f, 1f, 0.5f), new Color(1f, 0.35f, 0.7f));
                case "Landmark_OracleCore": return (new Color(0.55f, 0.25f, 1f), new Color(0.15f, 0.9f, 1f));
                case "Landmark_GrandTerminal": return (new Color(0.15f, 1f, 0.95f), new Color(1f, 0.6f, 0.1f));
                default: return (new Color(0.1f, 0.9f, 1f), new Color(1f, 0.1f, 0.6f));
            }
        }

        static (Surface, Color, float) Look(string mat, Color main, Color second)
        {
            switch (mat)
            {
                case "body": return (Surface.Solid, new Color(0.17f, 0.18f, 0.25f), 0.45f);
                case "dark": return (Surface.Solid, new Color(0.045f, 0.045f, 0.07f), 0.6f);
                case "metal": return (Surface.Solid, new Color(0.2f, 0.215f, 0.27f), 0.65f);
                case "bark": return (Surface.Solid, new Color(0.09f, 0.05f, 0.08f), 0.2f);
                case "paint": return (Surface.Paint, Color.white, 0.6f);
                case "win": return (Surface.Window, main, 0.6f);
                case "glass": return (Surface.Glass, Color.Lerp(main, second, 0.35f), 0.9f);
                case "neon": return (Surface.Neon, main, 0.5f);
                case "neon2": return (Surface.Neon, second, 0.5f);
                case "leaf": return (Surface.Leaf, new Color(0.03f, 0.55f, 0.28f), 0.25f);
                case "bloom": return (Surface.Leaf, new Color(1f, 0.16f, 0.5f), 0.25f);
                case "ad": return (Surface.Ad, main, 0.8f);
                case "warn": return (Surface.Warn, new Color(1f, 0.05f, 0.03f), 0.5f);
                case "lamp": return (Surface.Lamp, new Color(1f, 0.66f, 0.34f), 0.5f);
                case "holo": return (Surface.Neon, Color.Lerp(main, second, 0.4f), 0.5f);
                case "water": return (Surface.Water, new Color(0.02f, 0.4f, 0.6f), 0.95f);
                case "grow": return (Surface.Grow, new Color(0.62f, 0.08f, 1f), 0.5f);
                default: throw new Exception("Unknown material in the kit: " + mat);
            }
        }
    }
}
