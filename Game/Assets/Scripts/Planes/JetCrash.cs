using UnityEngine;

/// A plane that touches something. Lightly: paint, sparks and a dent, and it is pushed off. Harder: the outer wing, a fin or the nose breaks, it smokes, burns and is hard to hold.
/// Only a very hard blow is the end at once (JetHarm). On its belly it slides until it stops.
public partial class Jet
{
    public readonly JetHarm Harm = new JetHarm();
    /// It was hit, m/s: the pilot feels it.
    public event System.Action<float> Shaken;

    const float Smashed = 70f;                                            // m/s: nothing of the hull is left
    readonly float[] still = new float[8];                                // s until a feeler feels again: what it cut is still there
    readonly Vector4[] dents = new Vector4[6], pushes = new Vector4[6]; int dented; bool charred;
    static MaterialPropertyBlock look_; static int[] dentId, pushId; static readonly int CharId = Shader.PropertyToID("_Char");
    float smoke, blaze, scratch; Vector3 falling; bool wreck; LODGroup levels;

    JetHarm.Where Of(int feeler) => feeler == 0 ? JetHarm.Where.Nose : feeler <= 2 ? JetHarm.Where.Wing : feeler == 3 ? JetHarm.Where.Tail : feeler == 4 ? JetHarm.Where.Belly : JetHarm.Where.Inner;

    /// Did a wing tip, the nose or the tail go through something since the last frame? True = that was the end of it.
    bool Hits(float dt)
    {
        for (int i = 0; i < feelers.Length; i++)
        {
            if (i < still.Length && still[i] > 0f) { still[i] -= dt; continue; }
            Vector3 to = transform.TransformPoint(feelers[i]), d = to - was[i]; float far = d.magnitude;
            if (far < 0.001f) continue;
            int n = Physics.SphereCastNonAlloc(was[i], 0.35f, d / far, hits, far, Flight.grounded ? Against & ~(1 << Layers.Ground) : Against, QueryTriggerInteraction.Ignore), best = -1;
            for (int k = 0; k < n; k++) if (hits[k].collider.name != Border && hits[k].distance > 0f && (best < 0 || hits[k].distance < hits[best].distance)) best = k;
            if (best < 0) continue;
            Vector3 at = hits[best].point, face = hits[best].normal; if (Vector3.Dot(face, d) > 0f) face = -face;
            if (Hit(i, at, face, d, hits[best].distance / far, Mathf.Max(dt, 0.001f))) return true;
        }
        return false;
    }

    bool Hit(int i, Vector3 at, Vector3 face, Vector3 d, float share, float dt)
    {
        var w = Of(i); float hard = Mathf.Min(-Vector3.Dot(d, face) / dt, Flight.Speed + 15f); var blow = JetHarm.Judge(w, hard, numbers.heavy);
        Touched = Time.time;
        if (blow == JetHarm.Blow.End) { Break(at, hard); return true; }
        bool quiet = blow <= JetHarm.Blow.Scrape && Time.time < scratch; if (!quiet) { Harm.Take(w, blow, hard); scratch = Time.time + 0.2f; Feel(at, face, hard, blow, w != JetHarm.Where.Nose && w != JetHarm.Where.Belly); }
        if (blow == JetHarm.Blow.Tear && w != JetHarm.Where.Nose && w != JetHarm.Where.Belly)
        {
            if (i < still.Length) still[i] = 0.5f;
            int side = w == JetHarm.Where.Tail ? 0 : feelers[i].x > 0f ? 1 : -1; Lose(w, side, at); Flight.Yank(side, w == JetHarm.Where.Inner ? 1f : 0.6f); Show(); return false;
        }
        // Pushed back to where it touched, and it slides on along it.
        Flight.position -= face * Vector3.Dot(d * (1f - share), face) - face * 0.04f; float into = -Vector3.Dot(Flight.velocity, face);
        if (into > 0f) Flight.Bounce(Flight.velocity + face * (into * 1.15f)); if (Flight.Speed < 3f && Flight.grounded) Flight.velocity = Vector3.zero;
        if (blow == JetHarm.Blow.Tear) { Flight.dead = true; Tell("Dvigatel o‘chdi, samolyot yonmoqda!"); }
        Show(); return false;
    }

    void Feel(Vector3 at, Vector3 face, float hard, JetHarm.Blow blow, bool loose = false)
    {
        bool light = blow == JetHarm.Blow.Scrape;
        Sfx.Play(light ? "crash_light" : "hit_metal", at, Mathf.Clamp01(0.25f + hard * 0.03f), light ? 0.9f : 0.7f); if (blow == JetHarm.Blow.Tear) Sfx.Play("crash_heavy", at, 1f, 0.8f);
        CrashEffects.Crash(at, face, hard * 0.6f); CrashEffects.Sparks(at, Flight.velocity * 0.5f, light ? 6 : 16);
        if (!light) Dent(at, -face, Mathf.InverseLerp(6f, 38f, hard));
        if (hard > 2f) Shaken?.Invoke(blow == JetHarm.Blow.Tear && loose ? Mathf.Min(hard, 15f) : hard);                // a wing that goes takes the blow with it
    }

    /// What breaks off, and how it flies without it.
    void Lose(JetHarm.Where w, int side, Vector3 at)
    {
        Vector3 v = Flight.velocity * 0.75f; var s = surfaces;
        if (levels) levels.ForceLOD(0);                                    // only the near shape has loose parts
        if (w == JetHarm.Where.Tail) { if (s) { int fin = s.Find(JetSurfaces.Kind.Fin, transform.InverseTransformPoint(at).x > 0f ? 1 : -1); s.Tear(fin < 0 ? s.Find(JetSurfaces.Kind.Fin, 0) : fin, v); } Tell("Dum qanoti uzildi!"); return; }
        if (s) { s.Tear(s.Find(JetSurfaces.Kind.Tip, side), v); if (w == JetHarm.Where.Inner) s.Tear(s.Find(JetSurfaces.Kind.Flap, side), v); }
        bool second = Flight.lame != 0f && Mathf.Sign(Flight.lame) != side; Flight.lame = second ? 0.01f * side : side;
        if (w == JetHarm.Where.Inner || second) { Flight.spins = true; Harm.Ignite(); Tell("Qanot uzildi! Samolyot qulamoqda"); } else Tell("Qanot uchi uzildi! Ehtiyot bo‘lib qo‘ning");
    }

    /// The ground took it hard, or it came down without wheels.
    void Landed(float hard)
    {
        Vector3 at = transform.position - transform.up * (Flight.belly - 0.1f); bool tears = hard > 20f;
        Harm.Take(JetHarm.Where.Belly, tears ? JetHarm.Blow.Tear : hard > 7f ? JetHarm.Blow.Dent : JetHarm.Blow.Scrape, hard); Feel(at, Vector3.up, hard, tears ? JetHarm.Blow.Tear : hard > 7f ? JetHarm.Blow.Dent : JetHarm.Blow.Scrape);
        if (tears) Lose(JetHarm.Where.Wing, Flight.bank > 0f ? 1 : -1, at);
        if (Flight.Lies) Tell(tears ? "Samolyot parchalanmoqda!" : "Qorni bilan qo‘ndi");
    }

    /// Sparks and dust under it while it slides on its belly.
    void Slide(float dt)
    {
        if (!Flight.Lies || Flight.Speed < 2f) return;
        Vector3 v = Flight.velocity; scrape -= dt * v.magnitude; if (scrape > 0f) return; scrape = 2.2f;
        for (int k = -1; k <= 1; k++)
        {
            Vector3 p = transform.TransformPoint(new Vector3(k * 0.5f, -Flight.belly + 0.05f, (k & 1) * 2f - 1f)); CrashEffects.Sparks(p, v * 0.55f, 5); CrashEffects.Dust(p, v * 0.3f + Vector3.up, 2.6f, 1.6f, new Color(0.5f, 0.46f, 0.4f, 0.4f));
        }
        if (Time.time > grind) { grind = Time.time + 0.28f; Sfx.Play("crash_light", transform.position, Mathf.Clamp01(v.magnitude * 0.012f), 0.55f); }
    }
    float scrape, grind;

    // ------------------------------------------------------------------ smoke and fire
    /// Also while nobody sits in it. True = now it explodes.
    bool Burns(float dt)
    {
        if (!Harm.Smokes && !Broken) return false;
        bool fire = Harm.Burning || Broken && mend > 4f; Vector3 v = Flown ? Flight.velocity : falling, tail = nozzles.Length > 0 ? nozzles[0].position : transform.position, at = Vector3.Lerp(transform.position, tail, 0.55f) + transform.up * 0.5f;
        smoke += dt * (fire ? 26f : 11f); blaze += fire ? dt * 34f : 0f; float g = fire ? 0.06f : 0.45f;
        for (; smoke >= 1f; smoke -= 1f) CrashEffects.Dust(at - v * (dt * Random.value), v * 0.25f + Random.insideUnitSphere + Vector3.up * 1.5f, (fire ? 3.4f : 2f) * Random.Range(0.8f, 1.3f), Random.Range(1.6f, 3f), new Color(g, g, g, fire ? 0.6f : 0.3f));
        for (; blaze >= 1f; blaze -= 1f) CrashEffects.Flames(at + Random.insideUnitSphere * 0.7f - v * (dt * Random.value), v * 0.9f + Vector3.up * 1.5f, Random.Range(1f, 2.2f), Random.Range(0.25f, 0.55f));
        if (fire && Time.time > crackle) { crackle = Time.time + 2.6f; Sfx.Play("fire", transform.position, 0.9f); }
        return !Broken && Harm.Step(dt);
    }
    float crackle;

    void Dent(Vector3 at, Vector3 into, float much)
    {
        int k = dented++ % dents.Length; Vector3 p = transform.InverseTransformPoint(at), d = transform.InverseTransformDirection(into) * Mathf.Lerp(0.08f, 0.45f, much); dents[k] = new Vector4(p.x, p.y, p.z, 1f / Mathf.Lerp(0.6f, 1.9f, much)); pushes[k] = new Vector4(d.x, d.y, d.z, 0f); Paint();
    }

    void Paint()
    {
        if (look_ == null) { look_ = new MaterialPropertyBlock(); dentId = new int[6]; pushId = new int[6]; for (int k = 0; k < 6; k++) { dentId[k] = Shader.PropertyToID("_Dent" + k); pushId[k] = Shader.PropertyToID("_Push" + k); } }
        bool clean = dented == 0 && !charred;
        foreach (var r in views)
        {
            if (!r) continue; if (clean) { r.SetPropertyBlock(null); continue; }
            look_.Clear(); look_.SetFloat(CharId, charred ? 1f : 0f);
            if (r.transform.parent == transform) for (int k = 0; k < 6; k++) { look_.SetVector(dentId[k], dents[k]); look_.SetVector(pushId[k], pushes[k]); }       // the hull; its parts have a space of their own
            r.SetPropertyBlock(look_);
        }
    }

    // ------------------------------------------------------------------ without a pilot
    /// He shot himself out: it flies on with nobody in it.
    void Tell(string s) { if (!Empty) Toast.Say(s); }        // nobody sits in it: nobody has to know
    public bool Empty { get; private set; }
    float alone;

    public void Abandon() { Empty = true; alone = 0f; Flight.forcedHeading = float.NaN; if (roof && roof.lid) roof.lid.gameObject.SetActive(false); }

    /// It leans more and more to one side and comes down. On the ground it rolls until it stands.
    void Alone(float dt)
    {
        alone += dt; bool low = Flight.grounded; if (Flight.Hover) Flight.SetHover(false);
        Fly(dt, new JetInput { throttle = low ? 0f : 0.55f, brake = low, stunt = !low, roll = low ? 0f : Flight.bank >= 0f ? 0.07f : -0.07f, pitch = low ? 0f : Mathf.Lerp(-0.05f, -0.3f, alone / 12f) });
        if (Broken) return;
        if (alone > 50f) { Break(transform.position); return; }
        if (Flight.grounded && Flight.Speed < 0.5f) { Empty = false; Leave(); }
    }

    // ------------------------------------------------------------------ the end
    /// It explodes. What is left of it falls, burns out on the ground, and is gone after a while.
    void Break(Vector3 at, float hard = 40f)
    {
        if (Broken) return;
        if (Empty) { Empty = false; Flown = false; if (surfaces) surfaces.Wake(false); }
        Broken = true; Vector3 v = Flight.velocity; if (hard > 1e3f) v = Vector3.zero; Burn(0f); charred = true; mend = 14f;
        CrashEffects.Explosion(at); CrashEffects.Explosion(transform.position, 1.6f);
        if (levels) levels.ForceLOD(0);
        if (surfaces) for (int k = 0; k < surfaces.parts.Length; k++) { var p = surfaces.parts[k]; if (p.under < 0 && (p.kind == JetSurfaces.Kind.Tip || p.kind == JetSurfaces.Kind.Fin || p.kind == JetSurfaces.Kind.Stab)) surfaces.Tear(k, v * 0.3f + (Vector3.up * 9f + transform.right * (p.side * 8f))); }
        Paint();
        bool gone = hard > Smashed || numbers.heavy; if (gone) foreach (var r in views) if (r && r.transform.IsChildOf(transform)) r.enabled = false;
        wreck = !gone; falling = v * 0.25f; Flight.velocity = Vector3.zero;
        if (!Flown && Game.Focus is Transform who && who) { float far = Vector3.Distance(who.position, transform.position); if (far < 14f) Health.Hurt(Mathf.Lerp(110f, 15f, (far - 4f) / 10f)); }
        Crashed?.Invoke(at);
    }

    /// The burnt hull falls down and lies there.
    void Fall(float dt)
    {
        if (!wreck) return;
        Vector3 p = transform.position; falling += Vector3.down * (9.81f * dt); Ground = Look(p); float low = Ground + Flight.belly * 0.9f; p += falling * dt;
        if (p.y <= low) { p.y = low; falling.y = 0f; falling = Vector3.MoveTowards(falling, Vector3.zero, 12f * dt); Vector3 n = Flat(transform.forward); if (n.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(n) * Quaternion.Euler(3f, 0f, 7f), 5f * dt); }
        else transform.rotation *= Quaternion.Euler(18f * dt, 0f, 40f * dt);
        transform.position = p; Flight.position = p;
    }

    void Mend()
    {
        Harm.Mend(); charred = wreck = false; dented = 0; for (int k = 0; k < 6; k++) dents[k] = pushes[k] = Vector4.zero; for (int k = 0; k < still.Length; k++) still[k] = 0f;
        if (levels) levels.ForceLOD(-1); if (surfaces) surfaces.Whole(); if (cockpit) { cockpit.Empty(false); cockpit.Rest(); } if (roof && roof.lid) roof.lid.gameObject.SetActive(true); Paint();
    }
}
