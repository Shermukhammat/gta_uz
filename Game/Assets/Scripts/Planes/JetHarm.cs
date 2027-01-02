using UnityEngine;

/// What a hit does to a plane. Plain numbers, no scene. hard = m/s into what it touched: along a wall it can be fast and still only scrape.
public class JetHarm
{
    public enum Where { Nose, Wing, Inner, Tail, Belly }
    /// Scrape = paint and sparks. Dent = bent metal. Tear = that part breaks off, or the nose is crushed. End = it explodes.
    public enum Blow { None, Scrape, Dent, Tear, End }

    public const float Scrapes = 8f, WingTears = 16f, NoseCrushed = 20f, Ends = 38f;            // m/s. 38 = 137 km/h with the nose into a wall
    public const float Burns = 24f;                                                              // s from the first flame to the explosion

    /// 1 = as new, 0 = scrap.
    public float Hull { get; private set; } = 1f;
    /// Seconds left until it explodes. Below zero = it does not burn.
    public float Fire { get; private set; } = -1f;
    public bool Burning => Fire >= 0f;
    public bool Smokes => Burning || Hull < 0.6f;
    public bool Whole => Hull >= 1f && !Burning;

    public static Blow Judge(Where w, float hard, bool heavy)
    {
        if (hard < 0.4f) return Blow.None;
        if (hard < Scrapes) return Blow.Scrape;
        if (w == Where.Wing || w == Where.Tail || w == Where.Inner) return hard < WingTears ? Blow.Dent : heavy && w == Where.Inner ? Blow.End : Blow.Tear;
        return hard < NoseCrushed ? Blow.Dent : hard < Ends ? Blow.Tear : Blow.End;
    }

    public void Take(Where w, Blow b, float hard)
    {
        if (b == Blow.Scrape) Hull -= 0.015f; else if (b == Blow.Dent) Hull -= 0.06f + 0.14f * Mathf.InverseLerp(Scrapes, NoseCrushed, hard); else if (b == Blow.Tear) Hull -= w == Where.Tail || w == Where.Wing ? 0.3f : 0.5f;
        if (b == Blow.Tear && (w == Where.Nose || w == Where.Belly || w == Where.Inner) || Hull < 0.2f) Ignite();
        Hull = Mathf.Clamp01(Hull);
    }

    public void Ignite(float seconds = Burns) { if (!Burning) Fire = seconds; }

    /// True = now it explodes.
    public bool Step(float dt) { if (!Burning) return false; Fire = Mathf.Max(0f, Fire - dt); return Fire <= 0f; }

    public void Mend() { Hull = 1f; Fire = -1f; }

    /// Health that the pilot loses, of 100.
    public static float Hurts(float hard) => hard <= 9f ? 0f : Mathf.Pow(hard - 9f, 1.3f) * 0.75f;
}
