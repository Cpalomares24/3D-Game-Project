using System;
using UnityEngine;

// A sound with a few versions. Picks one at random and shifts the pitch a little,
// so hearing it over and over doesn't get annoying.
[Serializable]
public class SoundSet
{
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;
    public float pitch = 1f;
    [Range(0f, 0.3f)] public float pitchVariation = 0.05f;
    [Tooltip("Seconds to wait, to line the sound up with the animation.")]
    public float delay;

    public AudioClip Pick()
    {
        return clips == null || clips.Length == 0 ? null : clips[UnityEngine.Random.Range(0, clips.Length)];
    }
}

// Plays one-off sounds on their own object, so they finish even if whatever made them gets destroyed.
public static class GameAudio
{
    // fullVolumeRange is how close you need to be to hear it at full volume. It fades with distance after that.
    // Pass a parent to make the sound follow something. Returns null if there's nothing to play.
    public static AudioSource Play(SoundSet sound, Vector3 position, float fullVolumeRange, Transform parent = null)
    {
        AudioClip clip = sound?.Pick();
        if (clip == null)
            return null;

        AudioSource source = Create(clip, position, fullVolumeRange, parent);
        source.volume = sound.volume;
        source.pitch = sound.pitch * (1f + UnityEngine.Random.Range(-sound.pitchVariation, sound.pitchVariation));
        source.PlayDelayed(sound.delay);
        UnityEngine.Object.Destroy(source.gameObject, sound.delay + clip.length / source.pitch + 0.1f);
        return source;
    }

    // Plays a looping sound until you destroy the returned source's object.
    public static AudioSource Loop(SoundSet sound, Vector3 position, float fullVolumeRange, Transform parent = null)
    {
        AudioClip clip = sound?.Pick();
        if (clip == null)
            return null;

        AudioSource source = Create(clip, position, fullVolumeRange, parent);
        source.volume = sound.volume;
        source.pitch = sound.pitch;
        source.loop = true;
        source.Play();
        return source;
    }

    private static AudioSource Create(AudioClip clip, Vector3 position, float fullVolumeRange, Transform parent)
    {
        var holder = new GameObject("Sound " + clip.name);
        holder.transform.SetParent(parent);
        holder.transform.position = position;

        var source = holder.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = clip;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.minDistance = fullVolumeRange;
        source.maxDistance = fullVolumeRange * 12f;
        return source;
    }
}
