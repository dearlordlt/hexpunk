#!/usr/bin/python3 -I
"""Makes Hexpunk's music and sounds with ElevenLabs. Existing files are kept.

    make.py OUT_DIR name [name...]      names from SOUNDS or MUSIC below; "sounds" means all effects
"""
import concurrent.futures as cf, json, os, pathlib, subprocess, sys, urllib.error, urllib.request

KEY = pathlib.Path("~/.config/elevenlabs/api-key").expanduser().read_text().strip()
API = "https://api.elevenlabs.io/v1/"

# name: (seconds, loop, prompt)
SOUNDS = {
    "place": (1.2, False, "A heavy game tile snaps into place on a glass table: soft deep thud, then a short electric neon buzz switching on. Cozy, satisfying, no reverb tail."),
    "turn": (0.5, False, "A small precise mechanical dial click, one notch, soft and tactile, with a faint synthetic tick."),
    "click": (0.5, False, "A tiny soft user interface tap, rounded glassy tick, very short."),
    "no": (0.6, False, "A gentle low refusal sound for a cozy game: two short muted synth notes going down, soft, not harsh."),
    "perfect": (2.0, False, "A bright rewarding sparkle: four quick rising glassy synth bells in a major chord with a shimmering tail, warm synthwave style."),
    "contract": (2.6, False, "A triumphant short synthwave fanfare: punchy analog brass chord, rising arpeggio, sparkling end. Rewarding, warm."),
    "grow": (2.2, False, "A building rises quickly out of the ground: smooth mechanical whoosh upward, small servo motors, then neon lights flickering on one by one."),
    "message": (1.2, False, "A friendly futuristic incoming message chime, two soft synth notes, cyberpunk phone notification."),
    "event": (2.4, False, "An ominous but soft city alert: deep analog synth swell with a distant siren tone, cinematic, short."),
    "finale": (4.5, False, "A warm emotional synthwave ending chord: wide analog pads swell, a slow sparkling arpeggio rises and fades out."),
    "city": (20.0, True, "Night ambience of a futuristic neon city from a high rooftop: far traffic hum, soft electric buzz, distant monorail passing, faint crowd. Calm, steady, no music."),
    "rain": (15.0, True, "Steady soft rain on a city at night, gentle drops on metal roofs and wet asphalt, calm and even, no thunder."),
}

# name: (seconds, prompt)
MUSIC = {
    "music_lofi": (170, "Cozy lo-fi synthwave instrumental, 84 BPM. Warm analog pads, soft dusty drum machine, mellow round bass, a dreamy electric piano melody with gentle tape wobble. Relaxed late night city feeling, for a calm puzzle game. Gentle intro, develops slowly with variations, soft ending that fades."),
    "music_uplifting": (170, "Uplifting melodic synthwave instrumental, 100 BPM. Bright arpeggiated synths, gated snare, driving but gentle bassline, nostalgic lead melody. Neon skyline, hopeful, for a city building game. Gentle intro, develops slowly with variations, soft ending that fades."),
    "music_ambient": (170, "Atmospheric cyberpunk ambient instrumental, 70 BPM. Wide slow analog brass pads with a futuristic feel, sparse deep bass pulses, distant bells, soft rain mood. Beautiful, spacious, very calm, for a slow strategy game. Gentle intro, develops slowly with variations, soft ending that fades."),
}


def post(path, body, query):
    req = urllib.request.Request(API + path + "?" + query, json.dumps(body).encode(), {"xi-api-key": KEY, "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=240) as r:
            return r.read()
    except urllib.error.HTTPError as e:
        raise SystemExit(f"{path}: {e.code} {e.read()[:400].decode(errors='replace')}")


def make(out, name):
    target = out / (name + ".ogg")
    if target.exists():
        return f"{name}: kept"
    if name in SOUNDS:
        sec, loop, prompt = SOUNDS[name]
        data = post("sound-generation", {"text": prompt, "model_id": "eleven_text_to_sound_v3", "duration_seconds": sec, "loop": loop}, "output_format=mp3_44100_128")
    else:
        sec, prompt = MUSIC[name]
        data = post("music", {"prompt": prompt, "music_length_ms": sec * 1000, "force_instrumental": True}, "output_format=mp3_44100_128")
    raw = out / (name + ".mp3")
    raw.write_bytes(data)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-c:a", "libvorbis", "-q:a", "5", target], check=True)
    raw.unlink()
    return f"{name}: {target.stat().st_size // 1024} KB"


out = pathlib.Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)
names = [n for a in sys.argv[2:] for n in (SOUNDS if a == "sounds" else [a])]
with cf.ThreadPoolExecutor(2) as pool:
    for line in pool.map(lambda n: make(out, n), names):
        print(line, flush=True)
