using UnityEngine;

public enum SignalColor : byte { Red, Yellow, Green }

/// One lamp housing. The city places it, SignalController colours it.
/// The lamp mesh uses the shader "UZ/SignalLamp": vertex colour r / g / b = red / yellow / green lamp.
public class TrafficLightHead : MonoBehaviour
{
    public int junction;
    public int group;             // signal group, or walk group when forWalkers
    public bool forWalkers;
    public Renderer lamps;

    static readonly int SignalId = Shader.PropertyToID("_Signal");
    static MaterialPropertyBlock mpb;
    SignalColor shown = (SignalColor)255;

    public void Show(SignalColor c)
    {
        if (c == shown || !lamps) return;
        shown = c;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        mpb.SetVector(SignalId, new Vector4(c == SignalColor.Red ? 1f : 0f, c == SignalColor.Yellow ? 1f : 0f, c == SignalColor.Green ? 1f : 0f, 0f));
        lamps.SetPropertyBlock(mpb);
    }
}
