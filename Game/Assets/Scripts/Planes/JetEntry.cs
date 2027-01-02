using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Getting into a fighter so that one can watch it: the glass roof opens, the hero walks there, climbs up (at the F-35 on its own ladder, which folds out of its side, at the
/// others by himself over the edge of the hull), steps over the sill and sits down, and the roof shuts over him. Out of it is the same way backwards. When there is no time for it (the police are after him) or no room (a wall, another plane) it says no, and
/// JetPilot does it the short way.
/// Comes after the animation of the picture: it bends his body to what he holds and stands on.
[DefaultExecutionOrder(119)]
public class JetEntry : MonoBehaviour
{
    public JetPilot pilot;

    public static JetEntry Instance { get; private set; }
    /// The screen belongs to him now: no buttons of the city.
    public static bool Playing => Instance && Instance.jet;

    const float Fov = 50f, Close = 37f;                                        // degrees: for the whole scene, and for him in the cockpit
    const float Room = 0.34f, Under = 1.85f;                                   // m beside him when he walks; what is higher than that he walks under
    const float Away = 7f, Swing = 1.6f;                                       // m: then the roof shuts behind him; s the view takes back to its place
    const int Walls = Layers.StaticMask | 1;

    PlayerOnFoot hero => pilot.player;
    readonly Acts acts = new Acts(); readonly Stroll walk = new Stroll(); readonly HurryKey key = new HurryKey();
    readonly List<WalkWay.Block> blocks = new List<WalkWay.Block>(); readonly List<Vector2> corners = new List<Vector2>();
    static readonly Collider[] things = new Collider[12]; static readonly RaycastHit[] hits = new RaycastHit[12];

    Func<float, bool> part;
    Jet jet; JetClimb way; ClimbBody body;
    bool into, climbs, sits, holds;                                            // on the way in; the table has his body; the animation below; his hands are at stick and lever
    float q, step, level, next; int touched;                                   // s in the table; how much higher he stands than it thinks; and the ground; how often one heard him
    Vector3 foot, stood, eye, look; bool looks;

    void Awake() { Instance = this; part = Play; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    // ======================================================================== what the pilot asks for
    /// He goes there, climbs in and flies it then. false = do it the short way.
    public bool In(Jet j)
    {
        if (!Fits(j) || !Path(j) || !hero.Play(part)) return false;
        Arsenal.Away(); Begin(j, true); acts.Begin(GoIn()); return true;
    }

    /// He sits in it, and it stands. From here on nobody flies it.
    public bool Out(Jet j)
    {
        if (!Fits(j)) return false;
        hero.BeginOnFoot(foot, j.transform.eulerAngles.y + 90f);
        if (!hero.Play(part)) return true;
        Begin(j, false); q = way.time; step = level; touched = way.Touches(q); climbs = sits = true; hero.person.Do(PersonAction.Sit, 0f); Hands(true, 0.02f); Pose();
        acts.Begin(GoOut()); return true;
    }

    /// The rest of it in the dark.
    public static void Hurry()
    {
        var me = Instance; if (!me || !me.jet || ShortFade.Running) return;
        ShortFade.Run(() => { if (me && me.jet) me.acts.Skip(); });
    }

    // ======================================================================== is there time and room
    bool Fits(Jet j)
    {
        if (jet || !j || !j.roof || !hero || !hero.person || j.Broken || !j.Flight.grounded || Wanted.Stars > 0 || Health.Down || StreetRace.Busy || EndScene.Playing) return false;
        way = new JetClimb(j.roof, hero.person.scale, hero.person.seatHip); foot = j.transform.TransformPoint(way.Foot);
        return Free(j) && Stand(j);
    }

    static bool Own(Jet j, Collider c) => c && c.transform.IsChildOf(j.transform);

    /// The ground below the cockpit is flat, and nothing stands there.
    bool Free(Jet j)
    {
        if (!Physics.Raycast(foot + Vector3.up, Vector3.down, out var ground, 1.6f, Walls, QueryTriggerInteraction.Ignore) || Mathf.Abs(level = ground.point.y - foot.y) > 0.3f) return false;
        int n = Physics.OverlapSphereNonAlloc(foot + Vector3.up * 0.9f, 0.32f, things, Walls | 1 << Layers.Car, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Own(j, things[i])) return false;
        return true;
    }

    /// The way round the plane. Its wings are roofs for him when they are high enough.
    bool Path(Jet j)
    {
        blocks.Clear(); float yaw = j.transform.eulerAngles.y, low = Under - j.numbers.stand; Vector3 f = way.Foot;
        foreach (var c in j.solids)
        {
            if (!(c is BoxCollider b) || b.center.y - b.size.y * 0.5f >= low) continue;
            float back = b.center.z - b.size.z * 0.5f, front = b.center.z + b.size.z * 0.5f;
            if (Mathf.Abs(f.x - b.center.x) < b.size.x * 0.5f + Room && f.z < front + Room) front = f.z - Room - 0.02f;      // he goes up before the air intake, in the corner of its box
            if (front > back) blocks.Add(new WalkWay.Block(j.transform.TransformPoint(new Vector3(b.center.x, 0f, (back + front) * 0.5f)), yaw, b.size.x * 0.5f, (front - back) * 0.5f));
        }
        Fuelling.Cars(foot, null, blocks);
        Vector3 me = hero.At; return WalkWay.Find(new Vector2(me.x, me.z), new Vector2(foot.x, foot.z), blocks, Room, corners);
    }

    // places for the camera: metres to the left of the sill, above it and ahead of it
    static readonly Vector3[] Stands = { new Vector3(-4.4f, 0.8f, 3.5f), new Vector3(-3.6f, 1f, 2.4f), new Vector3(-4.2f, 1f, -3f), new Vector3(-2.2f, 1.3f, 4.6f), new Vector3(4.2f, 1.5f, 3.2f), new Vector3(0.6f, 1.7f, 4.8f) };

    /// From there one sees the cockpit and the ground below it.
    bool Stand(Jet j)
    {
        var l = j.roof.ladder; Vector3 top = j.transform.TransformPoint(l.edge + new Vector3(-0.15f, 0.45f, 0f)), low = foot + Vector3.up * 1.2f;
        foreach (var s in Stands)
        {
            eye = j.transform.TransformPoint(l.edge + s);
            if (!Behind(j, eye, top) && !Behind(j, eye, low)) return true;
        }
        return false;
    }

    /// Something stands between the two that is not the plane itself.
    static bool Behind(Jet j, Vector3 from, Vector3 to)
    {
        int n = Physics.OverlapSphereNonAlloc(from, 0.25f, things, Walls, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Own(j, things[i])) return true;
        Vector3 d = to - from; n = Physics.RaycastNonAlloc(from, d.normalized, hits, d.magnitude, Walls, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Own(j, hits[i].collider)) return true;
        return false;
    }

    // ======================================================================== the play
    void Begin(Jet j, bool getsIn)
    {
        jet = j; into = getsIn; climbs = sits = holds = looks = false; q = step = 0f; touched = 0; stood = j.transform.position; body = new ClimbBody(hero.person);
        Move(j, true);
    }

    /// The roof, and the ladder of who has one.
    static void Move(Jet j, bool open)
    {
        var r = j.roof; Vector3 at = j.transform.TransformPoint(r.ladder.edge);
        if (r.Opens != open) Sfx.Play("canopy", at, 0.9f);
        if (r.ladder.There && r.Falls != open) Sfx.Play(open ? "lever_down" : "lever_up", at, 0.7f, 0.72f);
        r.Want(open, open);
    }

    bool Ready(float open)
    {
        if (acts.Hurry) jet.roof.Put(true, true);
        return jet.roof.Open >= open && jet.roof.Stands;
    }

    IEnumerator GoIn()
    {
        float metres = 0f; Vector2 was = new Vector2(hero.At.x, hero.At.z); foreach (var c in corners) { metres += (c - was).magnitude; was = c; }
        walk.most = Mathf.Clamp(metres / 2.4f, 2.4f, 5f);                       // from the tail he runs
        walk.Begin(hero.At, hero.Yaw, corners, foot, jet.transform.eulerAngles.y + 90f);
        while (!walk.Step(hero, acts.Dt)) yield return null;
        hero.person.Do(PersonAction.Idle, 0.25f);
        while (!Ready(0.3f)) yield return null;
        step = hero.At.y - foot.y; climbs = true;
        while (q < way.time) { q = Mathf.Min(way.time, q + acts.Dt); Pose(); yield return null; }
        var j = jet; bool dark = acts.Hurry; End();
        if (dark) j.roof.Put(false, false);
        pilot.Sit(j, dark ? 0f : Swing);
    }

    IEnumerator GoOut()
    {
        while (!Ready(0.8f)) yield return null;
        Hands(false, 0.35f);
        while (q > 0f) { q = Mathf.Max(0f, q - acts.Dt); Pose(); yield return null; }
        climbs = false;
    }

    /// Puts him where the table has him now.
    void Pose()
    {
        var p = way.At(q); var t = jet.transform;
        hero.Put(t.TransformPoint(p.root) + Vector3.up * (step * (1f - Mathf.Clamp01(q / JetClimb.Lead))), t.rotation * Quaternion.Euler(0f, p.yaw, 0f));
        bool low = into ? way.SitsIn(q) : way.SitsOut(q);
        if (low != sits) { sits = low; hero.person.Do(low ? PersonAction.Sit : PersonAction.Idle, way.Blend); }
        if (into && !holds && q >= way.Grab) Hands(true, 0.35f);
        int now = way.Touches(q); if (now == touched) return;
        if (!acts.Hurry) { if (way.free && now + touched == 1) Sfx.Play(into ? "jump" : "land", foot, 0.5f); else Sfx.Play("step_hard", hero.At, 0.3f, 1.35f); }
        touched = now;
    }

    void Hands(bool hold, float seconds)
    {
        holds = hold; var h = HandReach.Of(hero.person); if (!hold) { h.LetAll(seconds); return; }
        var c = jet.cockpit; if (c) { h.Hold(0, c.lever, c.plan.leverHold, seconds); h.Hold(1, c.stick, c.plan.stickHold, seconds); return; }
        h.Hold(0, jet.transform, jet.roof.ladder.lever, seconds); h.Hold(1, jet.transform, jet.roof.ladder.stick, seconds);
    }

    /// One picture of it. false = it is over.
    bool Play(float dt)
    {
        if (!jet) return false;
        if (jet.Broken || jet.Flown || Health.Down || (jet.transform.position - stood).sqrMagnitude > 0.25f) { Drop(); return false; }
        if (acts.Step(dt)) return true;
        if (jet) End();
        return false;
    }

    /// Something came between: he stands on the ground below the cockpit.
    void Drop() { if (climbs) hero.Put(foot, Quaternion.Euler(0f, jet.transform.eulerAngles.y + 90f, 0f)); Hands(false, 0.1f); End(); }

    void End() { jet = null; climbs = false; acts.Stop(); if (pilot.chase) pilot.chase.Unwatch(0.8f, true); }

    void Update()
    {
        if (jet && !hero.Plays(part)) End();                                    // the hospital or a page has taken him
        if (Game.Paused || Time.time < next) return;
        next = Time.time + 0.3f; Vector3 me = hero.transform.position;
        foreach (var j in Jet.All) if (j != jet && j.roof && (j.roof.Opens || j.roof.Falls) && (j.Flown || j.Away(me) > Away)) Move(j, false);
    }

    // ======================================================================== what one sees
    void LateUpdate()
    {
        key.Show(transform, jet && !Game.Paused && !ShortFade.Running, Hurry);
        if (!jet) return;
        if (climbs) body.Show(jet.transform, way.At(q));
        if (!pilot.chase) return;
        // A camera on a stand. It looks between him and the cockpit, turns after him, and goes closer when he is up there.
        Vector3 chest = hero.person.head.position - Vector3.up * 0.25f, sill = jet.transform.TransformPoint(jet.roof.ladder.edge + new Vector3(0f, 0.3f, 0f)), to = Vector3.Lerp(sill, chest, 0.55f);
        look = looks ? Vector3.Lerp(look, to, 1f - Mathf.Exp(-4f * (Game.Paused ? 0f : Time.deltaTime))) : to; looks = true;
        pilot.chase.Watch(eye, Quaternion.LookRotation(look - eye, Vector3.up), climbs ? Mathf.Lerp(Fov, Close, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(way.climb - 0.6f, way.climb + 1.5f, q))) : Fov);
    }
}
