using System;
using UnityEngine;

namespace Diorama
{
    [Serializable]
    public class Flyer
    {
        public Transform body;
        public Vector2 radius;
        public float height, phase, speed;
    }

    [Serializable]
    public class Walker
    {
        public Transform body;
        public Vector3 center;
        public Vector2 half;
        public float offset, speed;
    }

    /// Sky cars, monorail, pedestrians, spinning holograms, scrolling adverts and beacons.
    public class Ambient : MonoBehaviour
    {
        public Flyer[] flyers;
        public Walker[] walkers;
        public Transform[] trainCars;
        public float trackHalf = 24f, trackCorner = 9f, trackHeight = 9f, trainSpeed = 14f, carSpacing = 5.4f;
        public Transform[] spinners;
        public Renderer[] scrollers;
        public Renderer[] beacons;

        float travelled;

        void Update()
        {
            float t = Time.time;
            foreach (var f in flyers)
            {
                float a = f.phase + t * f.speed;
                var p = new Vector3(Mathf.Cos(a) * f.radius.x, f.height + Mathf.Sin(a * 3f) * 0.8f, Mathf.Sin(a) * f.radius.y);
                var ahead = new Vector3(-Mathf.Sin(a) * f.radius.x, 0f, Mathf.Cos(a) * f.radius.y) * Mathf.Sign(f.speed);
                f.body.SetPositionAndRotation(p, Quaternion.LookRotation(ahead) * Quaternion.Euler(0, 0, -12f * Mathf.Sign(f.speed)));
            }

            foreach (var w in walkers)
            {
                float per = 4f * (w.half.x + w.half.y);
                float d = Mathf.Repeat(w.offset + t * w.speed, per);
                Vector3 p;
                if (d < 2f * w.half.x) p = new Vector3(-w.half.x + d, 0, -w.half.y);
                else if ((d -= 2f * w.half.x) < 2f * w.half.y) p = new Vector3(w.half.x, 0, -w.half.y + d);
                else if ((d -= 2f * w.half.y) < 2f * w.half.x) p = new Vector3(w.half.x - d, 0, w.half.y);
                else p = new Vector3(-w.half.x, 0, w.half.y - (d - 2f * w.half.x));
                w.body.position = w.center + p;
            }

            travelled += trainSpeed * Time.deltaTime;
            for (int i = 0; i < trainCars.Length; i++)
            {
                float d = travelled - i * carSpacing;
                Vector3 front = TrackPoint(d + 1.8f), back = TrackPoint(d - 1.8f);
                trainCars[i].SetPositionAndRotation((front + back) * 0.5f, Quaternion.LookRotation(front - back));
            }

            for (int i = 0; i < spinners.Length; i++)
                spinners[i].Rotate(0f, (i % 2 == 0 ? 22f : -34f) * Time.deltaTime, 0f, Space.World);
            foreach (var r in scrollers) r.sharedMaterial.SetTextureOffset("_BaseMap", new Vector2(t * 0.09f, 0f));
            for (int i = 0; i < beacons.Length; i++) beacons[i].enabled = Mathf.Repeat(t * 0.9f + i * 0.37f, 1f) < 0.45f;
        }

        /// Point at distance d along the rounded square the monorail runs on.
        public Vector3 TrackPoint(float d)
        {
            float h = trackHalf, r = trackCorner, straight = 2f * (h - r), arc = Mathf.PI * 0.5f * r;
            float side = straight + arc;
            d = Mathf.Repeat(d, side * 4f);
            int k = (int)(d / side);
            d -= k * side;
            Vector3 p;
            if (d < straight) p = new Vector3(-(h - r) + d, 0, -h);
            else
            {
                float a = (d - straight) / r;
                p = new Vector3(h - r + Mathf.Sin(a) * r, 0, -(h - r) - Mathf.Cos(a) * r);
            }
            return Quaternion.Euler(0, -90f * k, 0) * p + Vector3.up * trackHeight;
        }
    }
}
