using System.Collections.Generic;
using UnityEngine;

namespace Hexpunk.View
{
    /// Plays clips from Resources/Sound by name (a missing clip is simply silent) and shuffles the music:
    /// every clip that starts with "music_" takes its turn and melts into the next one.
    public sealed class Sound : MonoBehaviour
    {
        const float Crossfade = 9f;
        static Sound self;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] voices; int next;

        sealed class Deck { public AudioSource Source; public AudioLowPassFilter Filter; public float Level; }
        readonly Deck[] decks = new Deck[2];
        int deck; float started;
        readonly List<AudioClip> songs = new List<AudioClip>(), queue = new List<AudioClip>();
        AudioClip last;

        AudioSource city, rain;
        float musicLevel = 0.6f, soundLevel = 0.8f, mood = 0.7f, moodNow = 0.7f, rainNow;

        public static float RainLevel;
        public static string NowPlaying => self == null || self.decks[self.deck].Source.clip == null ? "-" : self.decks[self.deck].Source.clip.name;

        void Awake()
        {
            self = this;
            foreach (var c in Resources.LoadAll<AudioClip>("Sound"))
            {
                clips[c.name] = c;
                if (c.name.StartsWith("music_")) songs.Add(c);
            }
            voices = new AudioSource[14];
            for (int i = 0; i < voices.Length; i++) voices[i] = gameObject.AddComponent<AudioSource>();
            for (int i = 0; i < 2; i++)
            {
                // A filter works on everything on its own object, so each deck gets one.
                var go = new GameObject("Deck " + i);
                go.transform.SetParent(transform, false);
                decks[i] = new Deck { Source = go.AddComponent<AudioSource>(), Filter = go.AddComponent<AudioLowPassFilter>() };
            }
            city = Loop("city"); rain = Loop("rain");
            SetLevel("music", PlayerPrefs.GetFloat("music", 0.6f)); SetLevel("sound", PlayerPrefs.GetFloat("sound", 0.8f));
        }

        AudioSource Loop(string name)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.loop = true; a.volume = 0f;
            if (clips.TryGetValue(name, out var c)) { a.clip = c; a.Play(); }
            return a;
        }

        public void SetLevel(string key, float v) { if (key == "music") musicLevel = v; else if (key == "sound") soundLevel = v; }
        public void SetMood(float m) => mood = m;

        public static void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (self == null || !self.clips.TryGetValue(name, out var c)) return;
            var v = self.voices[self.next++ % self.voices.Length];
            v.pitch = pitch; v.PlayOneShot(c, volume * self.soundLevel);
        }

        /// Every song once before any repeats, and never the same one twice in a row.
        AudioClip NextSong()
        {
            if (queue.Count == 0)
            {
                queue.AddRange(songs);
                for (int i = queue.Count - 1; i > 0; i--) { int k = Random.Range(0, i + 1); (queue[i], queue[k]) = (queue[k], queue[i]); }
                if (queue.Count > 1 && queue[0] == last) { queue.RemoveAt(0); queue.Add(last); }
            }
            last = queue[0];
            queue.RemoveAt(0);
            return last;
        }

        public static void Skip() { if (self != null && self.songs.Count > 0) self.StartNext(); }

        void StartNext()
        {
            deck = 1 - deck;
            started = Time.unscaledTime;
            var d = decks[deck];
            d.Source.clip = NextSong();
            d.Source.time = 0f;
            d.Source.Play();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            moodNow = Mathf.MoveTowards(moodNow, mood, dt * 0.05f);
            if (songs.Count > 0)
            {
                var now = decks[deck].Source;
                // Leave a new song a moment to start before deciding that it stopped.
                if (now.clip == null || (!now.isPlaying && Time.unscaledTime - started > 3f) || now.time > now.clip.length - Crossfade) StartNext();
                // Bright and open in a happy city, muffled as if behind a wall in a sad one.
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.62f, moodNow));
                float cutoff = Mathf.Lerp(900f, 21000f, open * open);
                for (int i = 0; i < 2; i++)
                {
                    var d = decks[i];
                    d.Level = Mathf.MoveTowards(d.Level, i == deck ? 1f : 0f, dt / Crossfade);
                    // Sine curves keep the loudness even while two songs overlap.
                    d.Source.volume = Mathf.Sin(d.Level * Mathf.PI * 0.5f) * musicLevel * 0.7f;
                    d.Filter.cutoffFrequency = cutoff;
                    if (d.Level <= 0f && i != deck && d.Source.isPlaying) d.Source.Stop();
                }
            }
            city.volume = soundLevel * 0.2f;
            rainNow = Mathf.MoveTowards(rainNow, RainLevel, dt * 0.3f);
            rain.volume = soundLevel * rainNow * 0.5f;
        }
    }
}
