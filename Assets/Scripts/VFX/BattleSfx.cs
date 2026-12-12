using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays the battle's one-shot sounds through a small pool of hidden AudioSources. The same clip can't restart within
/// a few real-time milliseconds, so many simultaneous hits (multi-target skills, 8x speed) don't stack into noise.
/// </summary>
public static class BattleSfx
{
    const float MinGap = 0.06f;
    static readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();

    public static void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f)
    {
        var lib = BattleFxLibrary.Instance;
        if (clip == null || lib == null) return;
        Emit(clip, volume * lib.volume, pitchJitter);
    }

    public static void PlayAny(AudioClip[] clips, float volume = 1f)
    {
        if (clips == null || clips.Length == 0) return;
        Play(clips[Random.Range(0, clips.Length)], volume);
    }

    public static void PlayUi(AudioClip clip)
    {
        var lib = BattleFxLibrary.Instance;
        if (clip == null || lib == null || !GameSettings.ButtonSounds) return;
        Emit(clip, lib.uiVolume, 0f);
    }

    static void Emit(AudioClip clip, float volume, float pitchJitter)
    {
        if (BattleVisuals.Quiet) return;
        volume *= GameSettings.SfxVolume;   // Profile > Settings
        if (volume <= 0.001f) return;
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(clip, out float last) && now - last < MinGap && now >= last) return;
        lastPlayed[clip] = now;

        // a voice of its own, so its pitch nudge doesn't bend sounds that are still playing
        var src = NextVoice();
        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.clip = clip;
        src.volume = volume;
        src.Play();
    }

    static AudioSource NextVoice()
    {
        if (voices == null || voices[0] == null)
        {
            var go = new GameObject("BattleSfx");
            Object.DontDestroyOnLoad(go);
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = go.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }
        }
        // prefer a free voice; otherwise steal the next one in turn
        for (int i = 0; i < Voices; i++)
        {
            var v = voices[(next + i) % Voices];
            if (!v.isPlaying) { next = (next + i + 1) % Voices; return v; }
        }
        var stolen = voices[next];
        next = (next + 1) % Voices;
        return stolen;
    }

    const int Voices = 10;
    static AudioSource[] voices;
    static int next;

#if UNITY_EDITOR
    [UnityEditor.InitializeOnEnterPlayMode]
    static void ResetStatics() { voices = null; next = 0; lastPlayed.Clear(); }
#endif
}
