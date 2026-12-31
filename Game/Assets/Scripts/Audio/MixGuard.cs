using UnityEngine;

/// On the listener, after everything else: many loud things at once are turned down together instead of crackling.
public class MixGuard : MonoBehaviour
{
    readonly Limiter limiter = new Limiter();
    void OnAudioFilterRead(float[] data, int channels) { limiter.Process(data, channels); }
}
