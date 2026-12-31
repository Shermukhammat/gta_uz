using System;

/// Keeps loud moments below full loudness without distorting them: it hears the sound two thousandths of a second ahead, turns
/// it down in time and slowly up again. Quiet sound passes unchanged. Knows nothing of Unity.
public sealed class Limiter
{
    const int Block = 48, Room = 2 * Block, MaxChannels = 8;
    readonly float top, up; readonly float[] ring = new float[Room * MaxChannels];
    float from = 1f, to = 1f, need = 1f, peak; int at, lanes;

    /// top: the loudest allowed; up: how much of the way back to normal it goes in one block.
    public Limiter(float top = 0.93f, float up = 0.012f) { this.top = top; this.up = up; }
    public const int Delay = Room;                         // frames
    public float Gain => to;

    public void Process(float[] data, int channels)
    {
        if (channels > MaxChannels) return;
        if (channels != lanes) { lanes = channels; Array.Clear(ring, 0, ring.Length); at = 0; peak = 0f; from = to = need = 1f; }
        int frames = data.Length / channels;
        for (int i = 0; i < frames; i++)
        {
            float g = from + (to - from) * (at < Block ? at : at - Block) / Block; int o = i * channels, r = at * channels;
            for (int c = 0; c < channels; c++)
            {
                float x = data[o + c]; if (!(x > -100f && x < 100f)) x = 0f;                    // a broken sample must not stay in here
                float a = x < 0f ? -x : x; if (a > peak) peak = a;
                data[o + c] = ring[r + c] * g; ring[r + c] = x;
            }
            if (++at != Block && at != Room) continue;
            // Both blocks that wait are known now. The gain reaches what the next one needs before that one begins.
            if (at == Room) at = 0;
            float next = peak > top ? top / peak : 1f; peak = 0f;
            from = to; to = Math.Min(Math.Min(need, next), to + (1f - to) * up + 1e-5f); need = next;
        }
    }
}
