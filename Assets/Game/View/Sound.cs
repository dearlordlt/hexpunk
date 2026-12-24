using System.Collections.Generic;
using UnityEngine;

namespace Hexpunk.View
{
    /// Plays clips from Resources/Sound by name. A missing clip is simply silent.
    public sealed class Sound : MonoBehaviour
    {
        static Sound self;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] voices; int next;
        AudioSource good, bad, city, rain;
        float musicLevel = 0.6f, soundLevel = 0.8f, mood = 0.6f, moodNow = 0.6f, rainNow;

        public static float RainLevel;

        void Awake()
        {
            self = this;
            foreach (var c in Resources.LoadAll<AudioClip>("Sound")) clips[c.name] = c;
            voices = new AudioSource[14];
            for (int i = 0; i < voices.Length; i++) voices[i] = gameObject.AddComponent<AudioSource>();
            good = Loop("music_bright"); bad = Loop("music_dark"); city = Loop("city"); rain = Loop("rain");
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

        void Update()
        {
            moodNow = Mathf.MoveTowards(moodNow, mood, Time.unscaledDeltaTime * 0.06f);
            // Two pieces fade into each other, so the music follows how the city feels.
            float bright = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.6f, moodNow));
            good.volume = musicLevel * bright * 0.75f; bad.volume = musicLevel * (1f - bright) * 0.75f;
            city.volume = soundLevel * 0.22f;
            rainNow = Mathf.MoveTowards(rainNow, RainLevel, Time.unscaledDeltaTime * 0.3f);
            rain.volume = soundLevel * rainNow * 0.5f;
        }
    }
}
