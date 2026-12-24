using System.Collections.Generic;
using Hexpunk.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hexpunk.View
{
    /// Little live models of the cards in the hand, each filmed by its own camera far below the city.
    public sealed class CardArt : MonoBehaviour
    {
        sealed class Stage
        {
            public Camera Cam; public RenderTexture Tex; public Transform Root;
            public MeshFilter Solid, Holo, Rim; public Card Card; public float Yaw, Turn; public bool Selected;
        }

        readonly List<Stage> stages = new List<Stage>();
        TileMesher mesher; Material city, holo;

        public void Setup(TileMesher m, Material cityMat, Material holoMat) { mesher = m; city = cityMat; holo = holoMat; }

        Stage Make(int i)
        {
            var s = new Stage { Root = new GameObject("Card " + i).transform };
            s.Root.SetParent(transform, false);
            s.Root.localPosition = new Vector3(i * 200f, -900f, 0);
            MeshFilter Child(Material mat)
            {
                var go = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(s.Root, false);
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                return go.GetComponent<MeshFilter>();
            }
            s.Solid = Child(city); s.Holo = Child(holo); s.Rim = Child(city);
            s.Tex = new RenderTexture(448, 402, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 4 };
            s.Cam = new GameObject("Card camera " + i).AddComponent<Camera>();
            s.Cam.transform.SetParent(transform, false);
            var rot = Quaternion.Euler(44f, 0, 0);
            s.Cam.transform.SetPositionAndRotation(s.Root.position + Vector3.up * 0.9f - rot * Vector3.forward * 30f, rot);
            s.Cam.fieldOfView = 21f; s.Cam.nearClipPlane = 5f; s.Cam.farClipPlane = 60f;
            s.Cam.clearFlags = CameraClearFlags.SolidColor; s.Cam.backgroundColor = Color.clear;
            s.Cam.targetTexture = s.Tex;
            var data = s.Cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; data.renderShadows = false;
            stages.Add(s);
            return s;
        }

        public RenderTexture Show(int slot, Card card, bool selected, int rot)
        {
            while (stages.Count <= slot) Make(stages.Count);
            var s = stages[slot];
            s.Cam.enabled = true;
            s.Selected = selected;
            if (s.Card != card)
            {
                s.Card = card;
                var (a, b) = mesher.Build(card, 0, new byte[Edges.DistrictTypes], 77, s.Solid.sharedMesh, s.Holo.sharedMesh);
                s.Solid.sharedMesh = a;
                if (b != null) s.Holo.sharedMesh = b;
                s.Rim.sharedMesh = mesher.AllRims(card, 0, s.Rim.sharedMesh);
                s.Yaw = 0;
                s.Root.localScale = Vector3.one * (card.Landmark != Landmark.None ? 0.6f : 0.98f);
            }
            s.Turn = s.Yaw + Mathf.DeltaAngle(s.Yaw, rot * 60f);
            return s.Tex;
        }

        public void Hide(int from) { for (int i = from; i < stages.Count; i++) stages[i].Cam.enabled = false; }

        void LateUpdate()
        {
            // The camera's own turn is copied, so the card always looks like it will on the board.
            float view = Main.ViewYaw;
            foreach (var s in stages)
            {
                if (!s.Cam.enabled) continue;
                if (s.Selected) s.Yaw = Mathf.Lerp(s.Yaw, s.Turn, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                else s.Yaw = s.Turn;
                s.Root.localRotation = Quaternion.Euler(0, s.Yaw - view, 0);
            }
        }
    }
}
