using UnityEngine;

/// The catapult seat of a fighter: the glass roof flies off, a rocket shoots the seat out with him, the parachute opens, he steers to where the stick points and lands on his feet.
/// The plane flies on without him until it comes down somewhere.
public class JetEject : MonoBehaviour
{
    public JetPilot pilot;
    public Material cloth;                         // colours in the corners (GameBuilder: the one of the tools at the stations)

    const float Sinks = 4.5f;                      // s until the cloth is gone
    Chute way; Transform seat, dome; GameObject roof; float gone, lean, wasFar, wasHigh, roofGone; bool hangs, lands; Vector3 off; RaycastHit hit; Camera eyes; Person who;
    System.Func<float, bool> play;
    /// He is on his way down.
    public bool Hangs => hangs;
    public Chute Way => way;

    /// Out. false = this plane has no such seat.
    public bool Fire(Jet j)
    {
        if (!j || j.Broken || j.numbers.heavy || !j.roof || hangs || !cloth) return false;
        var t = j.transform; var player = pilot.player; Vector3 at = t.TransformPoint(j.roof.roof.seat), v = j.Flight.velocity, up = t.up; float yaw = j.Flight.heading;
        if (!dome) Make(); if (!seat) Seat();
        if (j.roof.lid)
        {
            if (roof) Destroy(roof); roof = Instantiate(j.roof.lid.gameObject, j.roof.lid.position, j.roof.lid.rotation); JetPiece.Launch(roof.transform, v * 0.92f + up * 15f - t.forward * 5f); roofGone = 40f;
        }
        if (j.cockpit) j.cockpit.Empty(true);
        Sfx.Play("canopy", at, 1f, 1.5f); Sfx.Play("explosion", at, 0.55f, 1.5f); CrashEffects.Sparks(at + up, v, 14);
        j.Abandon();                                                                                    // before the game changes: it must not go home
        way = new Chute(at, v, up, yaw); wasFar = pilot.chase.walkDistance; wasHigh = pilot.chase.walkHeight; pilot.chase.walkDistance = 9.5f; pilot.chase.walkHeight = 2.6f;
        player.BeginOnFoot(at, yaw); play ??= Hang; hangs = true;
        if (!player.Play(play)) { End(); return false; }
        who = player.person; if (who) who.Do(PersonAction.Sit, 0f); seat.gameObject.SetActive(true); dome.gameObject.SetActive(false); gone = 0f;
        Put(player.transform); return true;
    }

    /// One picture of the way down. false = he stands on the ground.
    bool Hang(float dt)
    {
        var player = pilot.player; var was = way.Now; Vector3 stick = GameInput.Move; if (!eyes) eyes = Camera.main;
        Vector3 f = eyes ? eyes.transform.forward : Vector3.forward; f.y = 0f; f = f.normalized; Vector3 want = f * stick.y + new Vector3(f.z, 0f, -f.x) * stick.x;
        float feet = Hip, below = -1e5f; Vector3 from = way.position;
        if (Physics.Raycast(from + Vector3.up * 0.6f, Vector3.down, out hit, 600f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore)) below = hit.point.y + feet;
        way.Step(dt, want, below);
        if (way.Now == Chute.Phase.Rocket) for (int k = 0; k < 2; k++) CrashEffects.Flames(way.position - Vector3.up * (0.7f + Random.value), way.velocity * 0.6f - Vector3.up * 9f, Random.Range(0.5f, 1f), 0.22f);
        if (way.Now == Chute.Phase.Rocket) CrashEffects.Dust(way.position - Vector3.up * 1.4f, way.velocity * 0.15f, 1.6f, 1.4f, new Color(0.85f, 0.85f, 0.87f, 0.45f));
        // A wall beside him: he slides along it.
        Vector3 go = way.position - from; float far = go.magnitude;
        if (far > 1e-3f && Physics.SphereCast(from, 0.45f, go / far, out hit, far, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore) && hit.normal.y < 0.6f && hit.collider.name != Jet.Border)
        { way.position = from + go * (hit.distance / far) + hit.normal * 0.03f; float into = Vector3.Dot(way.velocity, hit.normal); if (into < 0f) way.velocity -= hit.normal * into; }
        if (was == Chute.Phase.Fall && way.Now == Chute.Phase.Glide)
        {
            if (who) who.Do(PersonAction.Jump, 0.6f, 0.3f);              // out of the seat: his legs hang down
            dome.gameObject.SetActive(true); Sfx.Play("rub", way.position, 0.8f, 0.7f); Sfx.Play("wind", way.position, 0.7f); Toast.Say("Parashyut ochildi: dastak qayerga, siz o‘sha yoqqa");
            var hands = who ? HandReach.Of(who) : null; if (hands) { hands.Hold(0, player.transform, new Vector3(-0.26f, 1.36f, 0.08f), 0.35f); hands.Hold(1, player.transform, new Vector3(0.26f, 1.36f, 0.08f), 0.35f); }
            JetPiece.Launch(seat, way.velocity * 0.9f + Vector3.down * 3f); Destroy(seat.gameObject, 40f); seat = null;                        // the seat falls away from him
        }
        Put(player.transform);
        if (way.Now != Chute.Phase.Down) return true;
        Land(player); return false;
    }

    float Hip => who ? who.seatHip * who.scale * 0.55f : 0.5f;             // his legs hang below the hips

    /// Hips at the place, swinging below the cloth.
    void Put(Transform he)
    {
        Quaternion turn = Quaternion.Euler(0f, way.heading, 0f) * Quaternion.Euler(way.Swing.x, 0f, -way.Swing.y); he.SetPositionAndRotation(way.position - turn * Vector3.up * (who ? who.seatHip * who.scale : 0.9f), turn);
        if (seat) seat.SetPositionAndRotation(way.position, turn);
        if (!dome.gameObject.activeSelf) return;
        float o = way.Open, wide = Mathf.Lerp(0.07f, 1f, o * o * (3f - 2f * o)) * (1f + 0.025f * Mathf.Sin(Time.time * 3.1f)); dome.SetPositionAndRotation(way.position + turn * Vector3.up * 0.55f, turn); dome.localScale = new Vector3(wide, Mathf.Lerp(1.15f, 1f, o), wide);
    }

    void Land(PlayerOnFoot player)
    {
        Vector3 p = way.position; p.y -= Hip; player.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, way.heading, 0f));
        var hands = who ? HandReach.Of(who) : null; if (hands) hands.LetAll(0.2f);
        Sfx.Play("land", p, 0.8f); Toast.Say("Eson-omon qo‘ndingiz"); End(); gone = Sinks; lands = true;
        off = eyes ? eyes.transform.forward : Vector3.forward; off.y = 0f; off = off.sqrMagnitude > 1e-4f ? off.normalized : Vector3.forward; dome.rotation = Quaternion.LookRotation(off); lean = 0f;             // the cloth falls over away from the eyes: it covers neither him nor the picture
    }

    void End() { hangs = false; pilot.chase.walkDistance = wasFar; pilot.chase.walkHeight = wasHigh; }

    void Update()
    {
        if (Game.Paused) return; float dt = Time.deltaTime;
        if (roofGone > 0f && (roofGone -= dt) <= 0f && roof) Destroy(roof);
        if (hangs && !pilot.player.Plays(play)) { End(); if (dome) dome.gameObject.SetActive(false); if (seat) seat.gameObject.SetActive(false); }                // something else came between: the menu, the hospital
        if (gone <= 0f || hangs) return;
        if (lands) { lands = false; if (who && pilot.player.Now == PlayerOnFoot.State.Walking) who.Do(PersonAction.Land, 0.08f); }
        gone -= dt; float k = 1f - Mathf.Clamp01(gone / Sinks); lean = Mathf.MoveTowards(lean, 84f, (20f + 90f * k) * dt); float empty = Mathf.SmoothStep(0f, 1f, k * 1.5f - 0.2f), away = Mathf.SmoothStep(0f, 1f, (k - 0.8f) * 5f);
        dome.rotation = Quaternion.LookRotation(off) * Quaternion.Euler(lean, 0f, 0f); dome.localScale = new Vector3(Mathf.Lerp(1f, 0.8f, empty), 1f, Mathf.Lerp(1f, 0.05f, empty)) * (1f - away);
        dome.position += off * (1.5f * (1f - k) * dt) + Vector3.down * (0.42f * dt);
        if (gone <= 0f) dome.gameObject.SetActive(false);
    }

    void OnDestroy() { if (roof) Destroy(roof); if (seat) Destroy(seat.gameObject); if (dome) Destroy(dome.gameObject); }

    // ------------------------------------------------------------------ shapes
    void Make() => dome = Shape("Parachute", Dome());
    Mesh chair;
    void Seat() { seat = Shape("Seat", chair ? chair : chair = Chair()); seat.gameObject.SetActive(false); }

    Transform Shape(string name, Mesh m)
    {
        var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = cloth; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; return g.transform;
    }

    /// Round, in orange and white, with its lines. The origin is where the lines come together above his shoulders.
    public static Mesh Dome()
    {
        const int Gores = 16, Rings = 7; const float R = 3.7f, High = 2.5f, Edge = 5.2f; var c = new ToolMesh.Clay();
        Color32 orange = new Color32(236, 104, 34, 255), white = new Color32(240, 238, 230, 255);
        for (int side = 0; side < 2; side++) for (int g = 0; g < Gores; g++)
        {
            Color32 k = (g & 1) == 0 ? orange : white; if (side == 1) k = new Color32((byte)(k.r * 0.82f), (byte)(k.g * 0.82f), (byte)(k.b * 0.82f), 255); int first = c.at.Count;
            for (int y = 0; y <= Rings; y++) for (int x = 0; x < 3; x++)
            {
                float b = y / (float)Rings * 96f * Mathf.Deg2Rad, a = (g + x * 0.5f) * Mathf.PI * 2f / Gores, full = x == 1 ? 1.045f : 1f, r = Mathf.Max(0.18f, Mathf.Sin(b) * R) * full, h = Mathf.Cos(b) * High + (x == 1 && y == Rings ? 0.16f : 0f);
                Vector3 n = new Vector3(Mathf.Cos(a) * Mathf.Sin(b) / R, Mathf.Cos(b) / High, Mathf.Sin(a) * Mathf.Sin(b) / R).normalized; n = (n + new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * ((x - 1) * 0.3f)).normalized;
                c.at.Add(new Vector3(Mathf.Cos(a) * r, Edge + h, Mathf.Sin(a) * r)); c.up.Add(side == 0 ? n : (n * 0.5f + Vector3.up * 0.6f).normalized);        // light comes through the cloth
                c.colour.Add(k);
                if (y == Rings || x == 2) continue;
                int i = first + y * 3 + x, u = i + 3; if (side == 0) { c.tris.Add(i); c.tris.Add(i + 1); c.tris.Add(u); c.tris.Add(i + 1); c.tris.Add(u + 1); c.tris.Add(u); } else { c.tris.Add(i); c.tris.Add(u); c.tris.Add(i + 1); c.tris.Add(i + 1); c.tris.Add(u); c.tris.Add(u + 1); }
            }
        }
        Color32 line = new Color32(226, 224, 214, 255); float low = Edge + Mathf.Cos(96f * Mathf.Deg2Rad) * High, wide = Mathf.Sin(96f * Mathf.Deg2Rad) * R;
        for (int g = 0; g < Gores; g++) { float a = g * Mathf.PI * 2f / Gores; c.Bar(new[] { new Vector3(Mathf.Cos(a) < 0f ? -0.2f : 0.2f, 0f, 0f), new Vector3(Mathf.Cos(a) * wide, low, Mathf.Sin(a) * wide) }, new[] { 0.012f, 0.012f }, 3, line, false); }
        var m = c.Make("Parachute"); m.hideFlags = HideFlags.DontSave; return m;
    }

    /// The seat: the hips of who sits in it are the origin.
    public static Mesh Chair()
    {
        Color32 dark = new Color32(52, 54, 58, 255), green = new Color32(84, 92, 70, 255), steel = new Color32(150, 153, 158, 255), yellow = new Color32(236, 190, 30, 255); var c = new ToolMesh.Clay(); var q = Quaternion.Euler(-12f, 0f, 0f);
        c.Box(new Vector3(0f, -0.17f, 0.14f), Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.24f, 0.07f, 0.26f), green); c.Box(new Vector3(0f, -0.34f, 0.10f), Quaternion.identity, new Vector3(0.25f, 0.11f, 0.22f), dark);
        c.Box(new Vector3(0f, 0.30f, -0.22f), q, new Vector3(0.23f, 0.42f, 0.05f), green); c.Box(new Vector3(0f, 0.34f, -0.33f), q, new Vector3(0.27f, 0.60f, 0.06f), dark); c.Box(new Vector3(0f, 0.86f, -0.33f), q, new Vector3(0.17f, 0.15f, 0.07f), dark);
        for (int s = -1; s <= 1; s += 2) { c.Box(new Vector3(0.27f * s, -0.14f, 0.08f), Quaternion.identity, new Vector3(0.025f, 0.13f, 0.25f), dark); c.Bar(new Vector3(0.20f * s, -0.42f, -0.28f), new Vector3(0.20f * s, 0.92f, -0.56f), 0.035f, 0.035f, 8, steel); }
        c.Bar(new[] { new Vector3(-0.07f, -0.12f, 0.40f), new Vector3(-0.06f, 0.0f, 0.42f), new Vector3(0.06f, 0.0f, 0.42f), new Vector3(0.07f, -0.12f, 0.40f) }, new[] { 0.014f, 0.014f, 0.014f, 0.014f }, 6, yellow);                           // the handle he pulled
        var m = c.Make("EjectSeat"); m.hideFlags = HideFlags.DontSave; return m;
    }
}
