using UnityEngine;

/// The player pulls against somebody: the ring with the bar, the big button, the taps. One at a time.
public static class Scuffle
{
    static readonly Tussle bar = new Tussle(); static readonly StruggleKey key = new StruggleKey();
    static object of; static string words;

    public static bool On => of != null;
    /// This one is going on.
    public static bool Is(object who) => of != null && ReferenceEquals(of, who);
    public static float Bar => bar.Bar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { of = null; }

    /// Afterwards the caller sets how strong they are (Tussle).
    public static Tussle Begin(object who, string say, string button = "QARSHILIK") { of = who; words = say; key.Show(true, button); Arrest.Struggles = true; return bar; }

    public static int Step(object who, float dt, float more = 0f, bool also = false)
    {
        if (!Is(who)) return 0;
        bool tap = GameInput.ResistDown || also;
        int end = bar.Step(dt, tap, more);
        if (tap) { key.Hit(); Sfx.Play("rub", Game.Focus ? Game.Focus.position + Vector3.up : Vector3.zero, 0.3f, Random.Range(1.1f, 1.4f)); }
        if (end != 0) End(who); else Work.Show("kick", words, bar.Bar);
        return end;
    }

    public static void End(object who) { if (!Is(who)) return; of = null; Arrest.Struggles = false; key.Show(false); Work.Hide(); }
}
