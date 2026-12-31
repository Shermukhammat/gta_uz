using UnityEngine;

/// The loudspeaker of the player's engine: a source that plays a constant 1, onto which the engine is multiplied on the sound
/// thread. So the engine gets the loudness and the direction that Unity gives the source.
[RequireComponent(typeof(AudioSource))]
public class EngineSpeaker : MonoBehaviour
{
    public readonly EnginePlayer player = new EnginePlayer();
    public bool Playing => source && source.isPlaying;

    static AudioClip ones;
    AudioSource source; volatile float rate = 48000f; float still;

    void Awake()
    {
        source = GetComponent<AudioSource>(); source.loop = true; source.playOnAwake = false; source.volume = 1f; source.priority = 10;
        Listen(false);
        if (!ones) { ones = AudioClip.Create("One", 4096, 1, (int)rate, false); var x = new float[4096]; for (int i = 0; i < x.Length; i++) x[i] = 1f; ones.SetData(x, 0); }
        source.clip = ones;
    }

    void OnEnable() { AudioSettings.OnAudioConfigurationChanged += Listen; }
    void OnDisable() { AudioSettings.OnAudioConfigurationChanged -= Listen; }

    // Other headphones, another rate.
    void Listen(bool deviceChanged) { rate = AudioSettings.outputSampleRate; }

    /// Silent, it costs nothing.
    public void Gate(bool wanted, float dt)
    {
        still = wanted || !player.Silent ? 0f : still + dt;
        if (still <= 0f) { if (!source.isPlaying) source.Play(); }
        else if (still > 0.4f && source.isPlaying) source.Stop();
    }

    void OnAudioFilterRead(float[] data, int channels) { player.Fill(data, channels, rate); }
}
