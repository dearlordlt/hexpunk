using System;
using UnityEngine;

namespace Diorama
{
    [Serializable]
    public class Lane
    {
        public Vector3 start;
        public Vector3 dir;
        public bool eastWest;
        public float[] stops;      // distance along the lane where a car waits at a red light
        public Transform[] cars;
        [NonSerialized] public float[] s;
        [NonSerialized] public float[] v;
    }

    /// Lane traffic with synchronised traffic lights; cars queue and never overlap.
    public class Traffic : MonoBehaviour
    {
        public Lane[] lanes;
        public float length = 124f;
        public float maxSpeed = 11f;
        public Renderer[] eastWestLamps, northSouthLamps;
        public Material red, amber, green;

        const float Accel = 6f, Brake = 12f, Gap = 4.6f;
        const float Green = 6f, Amber = 1f, AllRed = 1.6f;
        float timer;

        void Start()
        {
            foreach (var lane in lanes)
            {
                int n = lane.cars.Length;
                lane.s = new float[n];
                lane.v = new float[n];
                for (int i = 0; i < n; i++)
                {
                    lane.s[i] = length / n * i + UnityEngine.Random.Range(0f, length / n - Gap * 1.5f);
                    lane.v[i] = maxSpeed * 0.6f;
                }
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float half = Green + Amber + AllRed;
            timer = Mathf.Repeat(timer + dt, half * 2f);
            bool ewTurn = timer < half;
            float t = ewTurn ? timer : timer - half;
            Material active = t < Green ? green : t < Green + Amber ? amber : red;
            foreach (var r in eastWestLamps) r.sharedMaterial = ewTurn ? active : red;
            foreach (var r in northSouthLamps) r.sharedMaterial = ewTurn ? red : active;

            foreach (var lane in lanes)
            {
                bool go = lane.eastWest == ewTurn && t < Green;
                int n = lane.cars.Length;
                for (int i = 0; i < n; i++)
                {
                    // Cars keep their order on the loop, so the one ahead is always the next index.
                    float room = n > 1 ? Mathf.Repeat(lane.s[(i + 1) % n] - lane.s[i], length) - Gap : 999f;
                    if (!go)
                    {
                        float needed = lane.v[i] * lane.v[i] / (2f * Brake) - 0.6f;
                        foreach (var stop in lane.stops)
                        {
                            float d = stop - lane.s[i];
                            if (d >= -0.05f && d >= needed) room = Mathf.Min(room, d);
                        }
                    }
                    room = Mathf.Max(0f, room);
                    float want = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * Brake * room));
                    lane.v[i] = want < lane.v[i] ? want : Mathf.MoveTowards(lane.v[i], want, Accel * dt);
                    float step = Mathf.Min(lane.v[i] * dt, room);
                    lane.s[i] = Mathf.Repeat(lane.s[i] + step, length);

                    var car = lane.cars[i];
                    car.position = lane.start + lane.dir * lane.s[i];
                    // Shrink in and out at the edges of the board.
                    float k = Mathf.Clamp01(Mathf.Min(lane.s[i], length - lane.s[i]) / 4f);
                    car.localScale = Vector3.one * k;
                }
            }
        }
    }
}
