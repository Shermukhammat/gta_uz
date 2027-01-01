using System;
using System.Collections.Generic;
using UnityEngine;

/// The call to the police. Somebody saw a crime: he is frightened for a moment, then he phones, and only when he has told everything the police
/// know. Who is knocked down before that tells nothing; then the next one who saw it takes over. Nobody left: nobody knows.
/// Only the rules, no scene: PoliceForce asks the street and shows what happens.
public class PoliceCall
{
    public enum Stage : byte { None, Shocked, Phoning }
    /// How somebody is: Gone = his model was put away far from the player, nobody can stop him any more.
    public enum Mood : byte { Fine, Runs, Down, Gone }

    /// The scene answers how somebody is.
    public Func<object, Mood> Ask = _ => Mood.Fine;

    public Stage Now { get; private set; }
    public object Caller { get; private set; }
    /// 0..1 of the call itself.
    public float Progress => Now == Stage.Phoning ? Mathf.Clamp01(1f - left / whole) : 0f;
    /// Seconds he will still phone, or be frightened.
    public float Left => left;
    /// What he tells: how bad it is, and where.
    public float Trouble { get; private set; }
    public Vector3 Where { get; private set; }

    readonly List<object> others = new List<object>();
    float left, whole, shock, talk;

    /// Somebody has seen something. true = he will call; false = a call is going on (it is told there too), or he can't.
    public bool Saw(object who, float trouble, Vector3 where, float shock, float talk)
    {
        if (Now != Stage.None) { Trouble += trouble; Where = where; Also(who); return false; }
        if (who == null || Ask(who) == Mood.Down) return false;
        others.Clear(); Trouble = trouble; Where = where; this.shock = shock; this.talk = Mathf.Max(0.1f, talk);
        Begin(who);
        return true;
    }

    /// He has seen it too and calls when the other one can't.
    public void Also(object who) { if (who != null && who != Caller && !others.Contains(who)) others.Add(who); }

    void Begin(object who) { Caller = who; Now = Stage.Shocked; left = shock; whole = talk; }

    /// He doesn't dare any more: the next one who saw it, or nobody.
    public void Drop()
    {
        while (others.Count > 0) { var next = others[0]; others.RemoveAt(0); if (Ask(next) != Mood.Down) { Begin(next); return; } }
        Stop();
    }

    /// This one has nothing to tell any more.
    public void Forget(object who) { others.Remove(who); if (Now != Stage.None && ReferenceEquals(Caller, who)) Drop(); }

    public void Stop() { Now = Stage.None; Caller = null; others.Clear(); }

    /// true once: the police know now (Trouble, Where).
    public bool Step(float dt)
    {
        if (Now == Stage.None) return false;
        var mood = Ask(Caller);
        if (mood == Mood.Down) { Drop(); return false; }
        if (mood == Mood.Runs) { Now = Stage.Shocked; left = Mathf.Max(left > whole ? 0f : left, shock); if (left > shock) left = shock; return false; }
        if ((left -= dt) > 0f) return false;
        if (Now == Stage.Shocked) { Now = Stage.Phoning; left += whole; if (left > 0f) return false; }
        Stop();
        return true;
    }
}
