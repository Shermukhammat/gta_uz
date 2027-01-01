using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Who fills a car with his own hands: the hero, or a man of the station.
public interface IFiller
{
    Vector3 At { get; }
    float Yaw { get; }
    float Size { get; }
    /// Out of the car until he stands beside its door, and back onto the seat. true = done. In a hurry dt is many seconds: at once.
    bool Out(float dt);
    bool In(float dt);
    void Stand(Vector3 at, float yaw, float speed, float dt);
}

/// One filling as somebody does it: he walks to the tool, takes it from its holder, opens the flap, pushes it into the car, waits, and brings all of it back.
/// It knows nothing of the scene. Where hands, tool and flap are at this moment stands in its fields, Fuelling shows it.
public class Errand
{
    /// Home = he only walks back to where he waits.
    public enum Job : byte { Fill, Gas, Plug, Unplug, Home }

    public FuelPlan plan { get; private set; }
    public readonly IFiller who;
    public readonly Job job;
    readonly bool fromSeat, toSeat;
    readonly FuelPlan.Place? home;
    readonly Acts acts = new Acts();

    // ---- what one sees now
    public bool Taken { get; private set; }            // the tool is out of its holder
    public bool Plugged { get; private set; }          // it sits in the car
    public float Hold { get; private set; }            // his right hand is on it, 0..1
    public bool Left { get; private set; }             // his left hand is at the flap or at the edge of the bonnet
    public float Flap { get; private set; }            // 0 shut, 1 open
    public bool Bonnet { get; private set; }           // it should be open
    public bool Outside { get; private set; }          // he is not (any more) in the car
    public bool Touches { get; private set; }          // he is busy at the car: its flap or bonnet is open, or the tool sits in it
    FuelPlan.Grip rest; float carried;                 // where the tool is when he does not carry it, and how much he carries it

    // ---- what somebody else decides
    /// A man of the station waits at the holder until his customer has chosen.
    public bool asked;
    /// He shall bring it back and go.
    public bool Back { get; private set; }
    FuelPlan next;
    /// The tool went into the car, or is about to come out of it: pays, starts, stops.
    public Action In, Off;
    public Action<string, Vector3, float> Sound;

    public bool Runs => acts.Runs;
    public bool Hurry => acts.Hurry;

    /// home = where he goes when all is done, for a man of the station.
    public Errand(FuelPlan plan, IFiller who, Job job, bool fromSeat, bool toSeat, FuelPlan.Place? home = null)
    {
        this.plan = plan; this.who = who; this.job = job; this.fromSeat = fromSeat; this.toSeat = toSeat; this.home = home;
        rest = plan.hangs; Outside = !fromSeat;
        if (job == Job.Unplug) { rest = plan.sits; Taken = Plugged = Touches = true; Flap = 1f; }
        acts.Begin(Play());
    }

    public void Return() { Back = true; next = null; }
    /// Another kind of petrol, or the same again when he was on his way back already.
    public void Change(FuelPlan other) { if (job == Job.Fill) { next = other; Back = true; } else asked = true; }
    public void Skip() => acts.Skip();
    /// One picture. false = he has finished.
    public bool Step(float dt) => acts.Step(dt);

    // ---------------------------------------------------------------- where the tool is
    /// Carried: beside his right hip, the spout ahead and a little up.
    FuelPlan.Grip Carried()
    {
        var q = Quaternion.Euler(0f, who.Yaw, 0f);
        return new FuelPlan.Grip { at = who.At + q * new Vector3(0.22f, 0.97f, 0.31f) * who.Size, turn = q * Quaternion.Euler(-14f, -10f, 0f) };
    }

    static FuelPlan.Grip Mix(FuelPlan.Grip a, FuelPlan.Grip b, float k) => k <= 0f ? a : k >= 1f ? b : new FuelPlan.Grip { at = Vector3.Lerp(a.at, b.at, k), turn = Quaternion.Slerp(a.turn, b.turn, k) };
    static FuelPlan.Grip Apart(FuelPlan.Grip g, float metres) { g.at -= g.turn * Vector3.forward * metres; return g; }
    public FuelPlan.Grip Tool => Mix(rest, Carried(), carried);

    /// Where his left hand goes: the front edge of the flap, or the middle of the bonnet's edge.
    public Vector3 LeftAt => plan.underBonnet ? plan.car.W(new Vector3(0.12f, plan.car.valve.y + 0.02f, plan.car.front - 0.05f)) : plan.lid + plan.lidOut * 0.01f + Vector3.up * 0.02f - plan.car.Ahead * 0.07f;

    /// 0 before a, 1 after b, softly in between.
    static float S(float a, float b, float t) { float x = Mathf.Clamp01((t - a) / (b - a)); return x * x * (3f - 2f * x); }
    /// In a hurry one hears only what comes last: it sits in the car, or in its holder again.
    void Say(string id, Vector3 at, float loud) { if (!acts.Hurry || !id.EndsWith("_off") && !id.EndsWith("_out")) Sound?.Invoke(id, at, loud); }

    // ---------------------------------------------------------------- the play
    IEnumerator Play()
    {
        if (fromSeat) { while (!who.Out(acts.Dt)) yield return null; Outside = true; }
        if (job == Job.Home) { if (home != null) yield return Go(home.Value, false); yield break; }
        if (job == Job.Unplug)
        {
            yield return Go(plan.filler, false);
            yield return Over(0.32f, t => Hold = S(0f, 0.32f, t));
            yield return PullOut(); yield return Go(plan.holder, false); yield return HangUp();
        }
        else
        {
            while (true)
            {
                yield return Go(plan.holder, true);
                if (job == Job.Gas) while (!asked && !Back) yield return Acts.Waits;
                if (!Back)
                {
                    yield return Take(); yield return Go(plan.filler, true);
                    if (!Back)
                    {
                        yield return PutIn(); In?.Invoke();
                        if (job == Job.Plug) { yield return Over(0.30f, t => Hold = 1f - S(0f, 0.30f, t)); yield break; }       // the cable stays there
                        while (!Back) yield return Acts.Waits;
                        yield return PullOut();
                    }
                    yield return Go(plan.holder, false); yield return HangUp();
                }
                if (next == null) break;
                plan = next; next = null; Back = false; rest = plan.hangs;
            }
        }
        if (home != null) yield return Go(home.Value, false);
        if (!toSeat) yield break;
        yield return Go(plan.door, false);
        Outside = false;
        while (!who.In(acts.Dt)) yield return null;
    }

    /// So many seconds, every picture with the time that has passed.
    IEnumerator Over(float seconds, Action<float> each)
    {
        for (float t = 0f; t < seconds;) { t = Mathf.Min(seconds, t + acts.Dt); each(t); yield return null; }
    }

    const float OutOf = 0.20f, Before = 0.17f;                        // m the tool is moved straight out of a holder, and out of the car

    IEnumerator Take()
    {
        rest = plan.hangs; carried = 0f;
        yield return Over(0.34f, t => Hold = S(0f, 0.34f, t));
        Taken = true; Say("tool_off", plan.hangs.at, 0.8f);
        yield return Over(0.72f, t => { rest = Apart(plan.hangs, OutOf * S(0f, 0.34f, t)); carried = S(0.22f, 0.72f, t); });
    }

    IEnumerator HangUp()
    {
        yield return Over(0.36f, t => { rest = Apart(plan.hangs, OutOf); carried = 1f - S(0f, 0.36f, t); });
        Say("tool_on", plan.hangs.at, 0.9f);                          // it knocks at the sides of the holder before it sits
        yield return Over(0.24f, t => rest = Apart(plan.hangs, OutOf * (1f - S(0f, 0.24f, t))));
        rest = plan.hangs; Taken = false;
        yield return Over(0.24f, t => Hold = 1f - S(0f, 0.24f, t));
    }

    IEnumerator PutIn()
    {
        bool flap = !plan.underBonnet, heard = plan.kind != FuelPlan.Kind.Petrol; Touches = true;
        if (!flap)
        {
            Left = true; yield return Over(0.30f, t => { }); Bonnet = true;
            yield return Over(0.95f, t => Left = t < 0.22f);
        }
        yield return Over(1.02f, t =>
        {
            if (flap) { Left = t < 0.50f; Flap = S(0.22f, 0.52f, t); }
            carried = 1f - S(flap ? 0.26f : 0.16f, 0.76f, t); rest = Apart(plan.sits, Before * (1f - S(0.74f, 1.00f, t)));
            if (!heard && t > 0.66f) { heard = true; Say("tool_in", plan.sits.at, 1f); }                  // the spout finds the hole
        });
        rest = plan.sits; carried = 0f; Plugged = true;
        if (plan.kind != FuelPlan.Kind.Petrol) Say(plan.kind == FuelPlan.Kind.Plug ? "plug" : "gas_on", plan.sits.at, 1f);
    }

    IEnumerator PullOut()
    {
        bool flap = !plan.underBonnet;
        Off?.Invoke(); Plugged = false;
        Say(plan.kind == FuelPlan.Kind.Plug ? "unplug" : plan.kind == FuelPlan.Kind.Gas ? "gas_off" : "tool_out", plan.sits.at, 1f);
        yield return Over(flap ? 1.02f : 0.74f, t =>
        {
            rest = Apart(plan.sits, Before * S(0f, 0.28f, t)); carried = S(0.24f, 0.74f, t);
            if (flap) { Left = t > 0.32f && t < 0.84f; Flap = 1f - S(0.54f, 0.84f, t); }
        });
        if (!flap) { Bonnet = false; yield return Over(0.35f, t => { }); }
        Touches = false;
    }

    // ---------------------------------------------------------------- walking
    const float Fast = 2.3f, Turning = 430f;
    readonly List<Vector2> way = new List<Vector2>(10), corners = new List<Vector2>(8);
    float pace, whole;

    /// The place so many metres along the way. Corners are rounded: it is the middle of a piece of the way, and that piece ends where the way ends.
    Vector3 Along(float s)
    {
        float w = Mathf.Min(0.20f, Mathf.Min(s, whole - s)); Vector2 sum = Vector2.zero;
        for (int k = -2; k <= 2; k++) sum += Exact(s + w * 0.5f * k);
        sum *= 0.2f; return new Vector3(sum.x, plan.ground, sum.y);
    }

    Vector2 Exact(float s)
    {
        for (int i = 1; i < way.Count; i++)
        {
            float d = (way[i] - way[i - 1]).magnitude;
            if (s <= d || i == way.Count - 1) return d < 1e-5f ? way[i] : Vector2.Lerp(way[i - 1], way[i], s / d);
            s -= d;
        }
        return way[way.Count - 1];
    }

    /// turns: he stops on the way when he is called back.
    IEnumerator Go(FuelPlan.Place goal, bool turns)
    {
        plan.Way(who.At, goal.at, corners); way.Clear(); way.Add(new Vector2(who.At.x, who.At.z)); way.AddRange(corners); whole = 0f;
        for (int i = 1; i < way.Count; i++) whole += (way[i] - way[i - 1]).magnitude;
        float s = 0f, yaw = who.Yaw;
        while (true)
        {
            if (turns && Back) yield break;
            float dt = acts.Dt;
            if (dt > 1f) break;
            float left = whole - s; Vector3 dir = Along(Mathf.Min(whole, s + 0.06f)) - Along(Mathf.Max(0f, s - 0.02f));
            float to = left > 0.42f && dir.sqrMagnitude > 1e-6f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : goal.yaw, off = Mathf.DeltaAngle(yaw, to);
            yaw += Mathf.Clamp(off, -Turning * dt, Turning * dt);
            float slow = left > 0.42f ? Mathf.Clamp(1.35f - Mathf.Abs(off) / 80f, 0.12f, 1f) : 1f;                                  // first he turns, then he walks away
            pace = Mathf.MoveTowards(pace, left > 1e-4f ? Mathf.Min(Fast, 0.45f + 3.2f * left) * slow : 0f, 7f * dt);
            s = Mathf.Min(whole, s + pace * dt);
            who.Stand(Along(s), yaw, left > 1e-4f ? pace : 0f, dt);
            if (s >= whole - 1e-4f && Mathf.Abs(Mathf.DeltaAngle(yaw, goal.yaw)) < 0.3f) break;
            yield return null;
        }
        pace = 0f; who.Stand(new Vector3(goal.at.x, plan.ground, goal.at.z), goal.yaw, 0f, acts.Dt);
    }
}
