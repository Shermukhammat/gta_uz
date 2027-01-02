using System.Collections.Generic;
using UnityEngine;

/// What the screens of a cockpit show, all of it true: how the jet lies in the air, its speed and height, the city below with the runways and the marked
/// place, engine, fuel, wheels and damage. The signs on the glass before the pilot lie where they belong: the horizon line on the horizon, the small
/// circle where the jet really flies to. The glass is drawn in every picture, the screens twelve times a second, and only for who sits there.
[DefaultExecutionOrder(210)]                                  // after the camera
public class JetScreens : MonoBehaviour
{
    public JetCockpit cockpit;
    public Material ink;

    /// Everything the pages need.
    public struct Facts
    {
        public float speed, height, pitch, bank, heading, load, climb, power, burner, fuel, minutes, litres, wheels, hull, hour, off, top;    // km/h, metres, degrees, m/s, shares
        public bool turnsWheels, burning, slow, stalls, dry, lands, hovers, grounded; public Vector3 at, ahead, sky, goes; public Vector3? mark; public Runway goal;
    }

    const float Every = 1f / 12f;
    readonly ScreenInk panel = new ScreenInk(), glass = new ScreenInk(); Mesh panelMesh, glassMesh; MeshRenderer panelView, glassView; Jet jet; float next; bool drawn;

    static Color32 C(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);
    static readonly Color32 Back = C(7, 11, 15), Cell = C(20, 29, 36), Dim = C(92, 116, 128), White = C(232, 240, 242), Cyan = C(70, 214, 244), Green = C(86, 240, 120), Amber = C(255, 176, 36), Red = C(255, 62, 44), Pink = C(246, 96, 220),
        Sky = C(44, 112, 190), Land = C(122, 84, 46), Street = C(70, 88, 98), Sign = C(96, 255, 128, 235), Hot = C(255, 96, 60, 245);

    void Start() { jet = GetComponentInParent<Jet>(); }

    static MeshRenderer View(Transform under, string name, Material ink, out Mesh m)
    {
        var g = new GameObject(name) { layer = under.gameObject.layer }; g.transform.SetParent(under, false); m = new Mesh { name = name, hideFlags = HideFlags.DontSave, bounds = new Bounds(new Vector3(0f, 0.5f, 5.5f), Vector3.one * 6f) }; m.MarkDynamic();
        g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = ink; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return r;
    }

    void OnDestroy() { if (panelMesh) Destroy(panelMesh); if (glassMesh) Destroy(glassMesh); }

    void LateUpdate()
    {
        var p = JetPilot.Instance; bool on = p && jet && p.Now == jet && !jet.Broken && jet.Flight != null, sits = on && p.Seated;
        if (panelView && panelView.enabled != on) panelView.enabled = on; if (glassView && glassView.enabled != sits) glassView.enabled = sits; if (!on) { drawn = false; return; }
        if (!panelView) { var t = jet.transform; panelView = View(t, "Screens", ink, out panelMesh); glassView = View(t, "Glass signs", ink, out glassMesh); glassView.enabled = sits; }
        if (!sits && drawn) return;                            // from outside the last picture is enough
        var f = Read(jet, p);
        if (sits) { glass.Clear(); foreach (var s in cockpit.plan.screens) if (s.kind == "hud") Glass(glass, s, cockpit.plan.eye, f); glass.Into(glassMesh); }
        if (drawn && Time.time < next && next - Time.time < 1f) return;
        next = Time.time + Every; drawn = true; Panel(panel, cockpit.plan, f); panel.Into(panelMesh);
    }

    static Facts Read(Jet j, JetPilot p)
    {
        var f = j.Flight; var t = j.transform; Vector3 nose = f.Attitude * Vector3.forward;
        return new Facts
        {
            speed = f.Speed * 3.6f, height = Mathf.Max(0f, j.Height), pitch = Mathf.Asin(Mathf.Clamp(nose.y, -1f, 1f)) * Mathf.Rad2Deg, bank = f.bank, heading = Mathf.Repeat(f.heading, 360f), load = f.Load, climb = f.velocity.y, power = f.Power, burner = f.Burner,
            fuel = j.tank.Share, minutes = j.tank.Minutes, litres = j.tank.Litres, wheels = j.gear ? j.gear.K : 0f, turnsWheels = j.WheelsMove, hull = j.Harm.Hull, burning = j.Harm.Burning, slow = f.Slow, stalls = f.Stalling, dry = f.dry, lands = p.Auto != null || p.Sinking, hovers = f.Hover,
            grounded = f.grounded, at = t.position, ahead = t.InverseTransformDirection(Vector3.ProjectOnPlane(nose, Vector3.up).normalized), sky = t.InverseTransformDirection(Vector3.up), goes = f.Speed > 8f ? t.InverseTransformDirection(f.velocity.normalized) : Vector3.forward, mark = Radar.Gps.Active ? Radar.Gps.Target : (Vector3?)null, goal = p.Goal,
            hour = DayClock.Hour, off = f.numbers.liftOff * 3.6f, top = f.numbers.top * 3.6f
        };
    }

    // ------------------------------------------------------------------ the panel
    public static void Panel(ScreenInk k, JetCockpit.Plan plan, in Facts f)
    {
        k.Clear();
        foreach (var s in plan.screens)
        {
            if (s.kind == "hud") continue; k.Page(s.at, s.right, s.up); float w = k.W, h = k.H; k.Box(0f, 0f, w, h, Back);
            switch (s.kind)
            {
                case "fly": if (w > h * 1.15f) { k.Part(s.at, s.right, s.up, 0f, 0f, w * 0.60f, h); Fly(k, f); k.Part(s.at, s.right, s.up, w * 0.61f, 0f, w * 0.39f, h); Engine(k, f); } else Fly(k, f); break;
                case "map": Map(k, f); break;
                case "jet": Engine(k, f); break;
                case "gear": Wheels(k, f); break;
                case "air": Air(k, f); break;
                case "mini": Ball(k, 0f, 0f, w, h, f, 1f); break;
                case "pad": k.Number(Mathf.RoundToInt(f.heading) % 360, 2f, h * 0.16f, h * 0.68f, Green, 0f, 3); Clock(k, f, w - 2f, h * 0.16f, h * 0.68f, Green); break;
                case "wide":
                    float top = h * 0.11f; k.Box(0f, h - top, w, top, Cell); k.Word("GAZ", 6f, h - top * 0.80f, top * 0.58f, Dim); k.Number(Mathf.RoundToInt(f.power * 100f), 46f, h - top * 0.80f, top * 0.58f, f.burner > 0.1f ? Amber : White);
                    k.Word("YOQILGI", 120f, h - top * 0.80f, top * 0.58f, Dim); k.Number(Mathf.RoundToInt(f.litres), 214f, h - top * 0.80f, top * 0.58f, FuelInk(f)); k.Word("YO'L", 318f, h - top * 0.80f, top * 0.58f, Dim); k.Number(Mathf.RoundToInt(f.heading) % 360, 372f, h - top * 0.80f, top * 0.58f, White, 0f, 3); Clock(k, f, w - 6f, h - top * 0.80f, top * 0.58f, White);
                    k.Part(s.at, s.right, s.up, 0f, 0f, 168f, h - top - 1.5f); Fly(k, f); k.Part(s.at, s.right, s.up, 170f, 0f, 188f, h - top - 1.5f); Map(k, f); k.Part(s.at, s.right, s.up, 360f, 0f, w - 360f, h - top - 1.5f); Engine(k, f); break;
            }
        }
    }

    static Color32 FuelInk(in Facts f) => f.fuel > JetTank.Low ? White : f.fuel > JetTank.Last ? Amber : Red;

    static void Clock(ScreenInk k, in Facts f, float right, float b, float high, Color32 c)
    {
        int m = Mathf.FloorToInt(f.hour * 60f) % 1440; k.Number(m % 60, right, b, high, c, 1f, 2); k.Letter(':', right - ScreenInk.Wide(2, high) - high * 0.78f, b, high, c); k.Number(m / 60, right - ScreenInk.Wide(2, high) - high * 0.62f, b, high, c, 1f, 2);
    }

    /// Sky, earth and the line between them, with the steps of ten degrees.
    static void Ball(ScreenInk k, float l, float b, float w, float h, in Facts f, float size)
    {
        k.Clip(l, b, w, h); float cx = l + w * 0.5f, cy = b + h * 0.5f, step = h / 52f * size, r = -f.bank * Mathf.Deg2Rad, ux = Mathf.Sin(r), uy = Mathf.Cos(r), rx = uy, ry = -ux, hx = cx - ux * f.pitch * step, hy = cy - uy * f.pitch * step;
        k.Box(l, b, w, h, Land); k.Half(l, b, w, h, hx, hy, ux, uy, Sky); float far = w + h, thick = Mathf.Max(0.9f, h * 0.008f); k.Line(hx - rx * far, hy - ry * far, hx + rx * far, hy + ry * far, thick * 1.4f, White);
        for (int d = -90; d <= 90; d += 5)
        {
            if (d == 0 || Mathf.Abs(d - f.pitch) > 24f) continue; bool ten = d % 10 == 0; float half = w * (ten ? 0.15f : 0.07f), x = hx + ux * d * step, y = hy + uy * d * step; k.Line(x - rx * half, y - ry * half, x + rx * half, y + ry * half, thick, White);
        }
        k.Line(cx - w * 0.26f, cy, cx - w * 0.10f, cy, thick * 2.6f, Amber); k.Line(cx + w * 0.10f, cy, cx + w * 0.26f, cy, thick * 2.6f, Amber); k.Box(cx - thick * 1.6f, cy - thick * 1.6f, thick * 3.2f, thick * 3.2f, Amber); k.Whole();
    }

    static void Fly(ScreenInk k, in Facts f)
    {
        float w = k.W, h = k.H, big = Mathf.Min(h * 0.105f, w * 0.13f), box = big * 1.5f; Ball(k, 0f, box, w, h - box, f, 1f); float cx = w * 0.5f, cy = box + (h - box) * 0.5f, r = Mathf.Min(w, h - box) * 0.43f;
        k.Ring(cx, cy, r, 1f, White, 12, -60f, 60f); foreach (int a in Steps) { float s = Mathf.Sin(a * Mathf.Deg2Rad), c = Mathf.Cos(a * Mathf.Deg2Rad); k.Line(cx + s * r, cy + c * r, cx + s * (r + h * 0.03f), cy + c * (r + h * 0.03f), 1f, White); }
        float q = Mathf.Clamp(-f.bank, -62f, 62f) * Mathf.Deg2Rad, sx = Mathf.Sin(q), sy = Mathf.Cos(q), e = h * 0.035f; k.Tri(cx + sx * r, cy + sy * r, cx + sx * (r - e) + sy * e * 0.6f, cy + sy * (r - e) - sx * e * 0.6f, cx + sx * (r - e) - sy * e * 0.6f, cy + sy * (r - e) + sx * e * 0.6f, Amber);
        k.Box(0f, 0f, w, box, Back); k.Number(Mathf.RoundToInt(f.speed), w * 0.03f, box * 0.17f, big, f.slow ? Amber : White); k.Number(Mathf.RoundToInt(f.height), w * 0.97f, box * 0.17f, big, White, 1f); k.Box(w * 0.5f - 0.5f, box * 0.15f, 1f, big, Dim);
        k.Box(0f, h - box * 0.72f, w * 0.34f, box * 0.72f, Back); k.Letter('G', w * 0.02f, h - box * 0.60f, big * 0.66f, Dim); k.Tenths(f.load, w * 0.33f, h - box * 0.60f, big * 0.66f, f.load > 6f ? Amber : White, 1f);
        if (f.stalls && Blink) { k.Box(w * 0.16f, cy - big * 2.2f, w * 0.68f, big * 1.4f, Red); k.Word("TEZLIK PAST", cx, cy - big * 1.85f, big * 0.62f, White, 0.5f); }
    }
    static readonly int[] Steps = { -60, -45, -30, -20, -10, 0, 10, 20, 30, 45, 60 };
    static bool Blink => Time.time % 0.6f < 0.36f;

    /// The city from above, the nose upwards: main roads, runways, the marked place.
    static void Map(ScreenInk k, in Facts f)
    {
        float w = k.W, h = k.H, cx = w * 0.5f, cy = h * 0.34f, range = Mathf.Lerp(900f, 2600f, Mathf.InverseLerp(0f, 700f, f.height)), s = h * 0.58f / range, a = f.heading * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a); Vector3 me = f.at;
        void To(float x, float z, out float px, out float py) { x -= me.x; z -= me.z; px = cx + (x * c - z * n) * s; py = cy + (x * n + z * c) * s; }
        float edge = (w + h) / s * 0.62f; int left = 420; var net = Game.Roads; if (net && roadsOf != net) Roads(net);
        if (net) for (int i = 0; i < roads.Count && left > 0; i++)
        {
            Vector4 r = roads[i]; if (Mathf.Abs((r.x + r.z) * 0.5f - me.x) > edge || Mathf.Abs((r.y + r.w) * 0.5f - me.z) > edge) continue; To(r.x, r.y, out float ax, out float ay); To(r.z, r.w, out float bx, out float by); k.Line(ax, ay, bx, by, 1f, Street); left--;
        }
        k.Ring(cx, cy, h * 0.29f, 0.8f, Dim, 24); k.Ring(cx, cy, h * 0.58f, 0.8f, Dim, 32);
        foreach (var r in Runway.All)
        {
            if (!r) continue; To(r.a.x, r.a.z, out float ax, out float ay); To(r.b.x, r.b.z, out float bx, out float by); bool goal = r == f.goal; k.Line(ax, ay, bx, by, Mathf.Max(3f, r.half * 2f * s), goal ? Green : White); k.Line(ax, ay, bx, by, 0.8f, Back);
        }
        if (f.mark.HasValue) { To(f.mark.Value.x, f.mark.Value.z, out float mx, out float my); k.Line(cx, cy, mx, my, 1.2f, Pink); mx = Mathf.Clamp(mx, 7f, w - 7f); my = Mathf.Clamp(my, 7f, h - 7f); k.Tri(mx - 5f, my, mx, my + 6f, mx + 5f, my, Pink); k.Tri(mx - 5f, my, mx + 5f, my, mx, my - 6f, Pink); }
        float u = h * 0.045f; k.Tri(cx, cy + u * 1.5f, cx + u * 0.34f, cy - u, cx - u * 0.34f, cy - u, Cyan); k.Tri(cx, cy + u * 0.5f, cx + u * 1.15f, cy - u * 0.55f, cx - u * 1.15f, cy - u * 0.55f, Cyan);
        float high = Mathf.Max(8f, h * 0.06f), rr = h * 0.52f; k.Letter('N', cx + Mathf.Sin(-a) * rr - high * 0.33f, cy + Mathf.Cos(-a) * rr - high * 0.5f, high, Amber); k.Box(cx - high * 1.5f, h - high * 1.5f, high * 3f, high * 1.5f, Cell); k.Number(Mathf.RoundToInt(f.heading) % 360, cx, h - high * 1.25f, high, White, 0.5f, 3);
        k.Tenths(range / 1000f, 3f, 3f, high * 0.8f, Dim); k.Word("KM", 3f + high * 2.1f, 3f, high * 0.8f, Dim);
    }

    static readonly List<Vector4> roads = new List<Vector4>(); static RoadNetwork roadsOf;
    /// The main roads once as straight pieces.
    static void Roads(RoadNetwork net)
    {
        roadsOf = net; roads.Clear();
        foreach (var l in net.lanes)
        {
            if (l.IsConnector || l.speedKmh < 45f || l.right >= 0 || l.points == null || l.points.Length < 2) continue; Vector3 from = l.points[0], way = Vector3.zero;
            for (int i = 1; i < l.points.Length; i++)
            {
                Vector3 p = l.points[i], d = p - l.points[i - 1]; d.y = 0f; d.Normalize(); if (way == Vector3.zero) way = d; bool last = i == l.points.Length - 1;
                if (last || Vector3.Dot(d, way) < 0.985f) { Vector3 to = last ? p : l.points[i - 1]; if ((to - from).sqrMagnitude > 1f) roads.Add(new Vector4(from.x, from.z, to.x, to.z)); from = to; way = d; }
            }
        }
    }

    /// Engine, fuel, wheels and how whole the jet is.
    static void Engine(ScreenInk k, in Facts f)
    {
        float w = k.W, h = k.H, t = Mathf.Min(h * 0.06f, w * 0.085f), bar = w * 0.13f, low = h * 0.40f, high = h * 0.44f, x = w * 0.08f;
        Bar(k, x, low, bar, high, f.power, f.burner > 0.05f ? Amber : Green); k.Box(x, low + high, bar, high * 0.10f, f.burner > 0.1f && Blink ? Hot : Cell); k.Number(Mathf.RoundToInt(f.power * 100f), x + bar * 0.5f, low - t * 1.5f, t * 1.15f, White, 0.5f); k.Word("GAZ", x + bar * 0.5f, h - t * 1.35f, t * 0.85f, Dim, 0.5f);
        x = w * 0.79f; Color32 c = f.fuel > JetTank.Low ? Cyan : FuelInk(f); Bar(k, x, low, bar, high * 1.10f, f.fuel, c); k.Word("YOQ", x + bar * 0.5f, h - t * 1.35f, t * 0.85f, Dim, 0.5f); k.Number(Mathf.CeilToInt(f.minutes), x + bar * 0.5f, low - t * 1.5f, t * 1.15f, FuelInk(f), 0.5f);
        float cx = w * 0.5f, cy = low + high * 0.52f, s = Mathf.Min(w * 0.27f, high * 0.60f); c = f.burning ? (Blink ? Red : Amber) : f.hull > 0.99f ? Green : f.hull > 0.6f ? Amber : Red;
        k.Line(cx, cy + s, cx + s * 0.13f, cy + s * 0.3f, 1.3f, c); k.Line(cx + s * 0.13f, cy + s * 0.3f, cx + s * 0.85f, cy - s * 0.35f, 1.3f, c); k.Line(cx + s * 0.85f, cy - s * 0.35f, cx + s * 0.16f, cy - s * 0.42f, 1.3f, c); k.Line(cx + s * 0.16f, cy - s * 0.42f, cx + s * 0.45f, cy - s * 0.85f, 1.3f, c); k.Line(cx + s * 0.45f, cy - s * 0.85f, cx, cy - s * 0.78f, 1.3f, c);
        k.Line(cx, cy + s, cx - s * 0.13f, cy + s * 0.3f, 1.3f, c); k.Line(cx - s * 0.13f, cy + s * 0.3f, cx - s * 0.85f, cy - s * 0.35f, 1.3f, c); k.Line(cx - s * 0.85f, cy - s * 0.35f, cx - s * 0.16f, cy - s * 0.42f, 1.3f, c); k.Line(cx - s * 0.16f, cy - s * 0.42f, cx - s * 0.45f, cy - s * 0.85f, 1.3f, c); k.Line(cx - s * 0.45f, cy - s * 0.85f, cx, cy - s * 0.78f, 1.3f, c);
        k.Number(Mathf.RoundToInt(f.litres), w * 0.5f, h * 0.20f, t * 1.15f, FuelInk(f), 0.5f); k.Box(w * 0.05f, h * 0.175f, w * 0.9f, 0.8f, Dim); Legs(k, w * 0.5f, h * 0.085f, Mathf.Min(h * 0.048f, w * 0.06f), w * 0.2f, f);
        if (f.burning && Blink) { k.Box(w * 0.2f, cy - t, w * 0.6f, t * 2f, Red); k.Word("YONG'IN", cx, cy - t * 0.55f, t * 1.05f, White, 0.5f); }
        else if (f.dry && Blink) { k.Box(w * 0.2f, cy - t, w * 0.6f, t * 2f, Red); k.Word("TUGADI", cx, cy - t * 0.55f, t * 1.05f, White, 0.5f); }
    }

    static void Bar(ScreenInk k, float l, float b, float w, float h, float share, Color32 c)
    {
        k.Box(l, b, w, h, Cell); k.Box(l, b, w, h * Mathf.Clamp01(share), c); for (int i = 1; i < 4; i++) k.Box(l, b + h * i * 0.25f - 0.4f, w, 0.8f, Back);
    }

    /// Three wheels: green = they stand, orange = they move, empty = they are in.
    static void Legs(ScreenInk k, float cx, float cy, float r, float apart, in Facts f)
    {
        for (int i = -1; i <= 1; i++) { float y = cy + (i == 0 ? r * 0.5f : -r * 0.5f); if (f.turnsWheels) k.Disc(cx + i * apart, y, r, Blink ? Amber : Cell, 12); else if (f.wheels <= 0f) k.Disc(cx + i * apart, y, r, Green, 12); k.Ring(cx + i * apart, y, r, 1f, f.wheels >= 1f ? Dim : White, 12); }
    }

    static void Wheels(ScreenInk k, in Facts f) { Legs(k, k.W * 0.5f, k.H * 0.5f, k.H * 0.17f, k.W * 0.28f, f); }

    /// Speed and height in large numbers.
    static void Air(ScreenInk k, in Facts f)
    {
        float w = k.W, h = k.H, t = Mathf.Min(h * 0.30f, w * 0.24f); k.Number(Mathf.RoundToInt(f.speed), w * 0.95f, h * 0.60f, t, f.slow ? Amber : White, 1f); k.Number(Mathf.RoundToInt(f.height), w * 0.95f, h * 0.14f, t, Cyan, 1f); k.Box(w * 0.05f, h * 0.5f - 0.5f, w * 0.9f, 1f, Cell);
        k.Letter('V', w * 0.05f, h * 0.60f, t * 0.6f, Dim); k.Letter('H', w * 0.05f, h * 0.14f, t * 0.6f, Dim);
    }

    // ------------------------------------------------------------------ the glass before the pilot
    /// Where a direction (in the space of the plane) crosses the glass, in millimetres of its page.
    public static bool Through(JetCockpit.Screen s, Vector3 eye, Vector3 way, out float x, out float y)
    {
        Vector3 n = Vector3.Cross(s.right, s.up); float d = Vector3.Dot(n, way); x = y = 0f; if (Mathf.Abs(d) < 1e-7f) return false; float k = Vector3.Dot(n, s.at - eye) / d; if (k <= 0f) return false;
        Vector3 p = eye + way * k - s.at; x = Vector3.Dot(p, s.right) / s.right.sqrMagnitude * s.right.magnitude * 1000f; y = Vector3.Dot(p, s.up) / s.up.sqrMagnitude * s.up.magnitude * 1000f; return true;
    }

    public static void Glass(ScreenInk k, JetCockpit.Screen s, Vector3 eye, in Facts f)
    {
        k.Page(s.at, s.right, s.up); float w = k.W, h = k.H, t = Mathf.Min(h * 0.105f, w * 0.082f); bool real = w < 380f; if (real) k.Box(0f, 0f, w, h, C(120, 190, 160, 16));         // the F-35 has no glass: there the signs are in his helmet
        Vector3 sky = f.sky, level = f.ahead.sqrMagnitude > 0.1f ? f.ahead : Vector3.forward, right = Vector3.Cross(sky, level).normalized;
        k.Clip(w * 0.25f, h * 0.06f, w * 0.46f, h * 0.80f);
        for (int d = -80; d <= 80; d += 5)
        {
            if (Mathf.Abs(d - f.pitch) > 16f) continue; float a = d * Mathf.Deg2Rad; Vector3 to = level * Mathf.Cos(a) + sky * Mathf.Sin(a); float wide = d == 0 ? 0.16f : 0.065f; if (!Through(s, eye, to - right * wide, out float ax, out float ay) || !Through(s, eye, to + right * wide, out float bx, out float by)) continue;
            float gap = d == 0 ? 0.36f : 0.28f; k.Line(ax, ay, Mathf.Lerp(ax, bx, gap), Mathf.Lerp(ay, by, gap), 1.3f, Sign); k.Line(bx, by, Mathf.Lerp(bx, ax, gap), Mathf.Lerp(by, ay, gap), 1.3f, Sign); if (d != 0 && d % 10 == 0) k.Number(Mathf.Abs(d), bx + 3f, by - t * 0.3f, t * 0.6f, Sign);
        }
        if (!f.grounded && Through(s, eye, f.goes, out float vx, out float vy)) { vx = Mathf.Clamp(vx, w * 0.24f, w * 0.76f); vy = Mathf.Clamp(vy, h * 0.12f, h * 0.88f); float r = h * 0.035f; k.Ring(vx, vy, r, 1.3f, Sign, 10); k.Line(vx - r * 2.6f, vy, vx - r, vy, 1.3f, Sign); k.Line(vx + r, vy, vx + r * 2.6f, vy, 1.3f, Sign); k.Line(vx, vy + r, vx, vy + r * 2f, 1.3f, Sign); }
        if (Through(s, eye, Vector3.forward, out float nx, out float ny)) { k.Line(nx - t, ny, nx - t * 0.35f, ny - t * 0.35f, 1.3f, Sign); k.Line(nx - t * 0.35f, ny - t * 0.35f, nx, ny, 1.3f, Sign); k.Line(nx, ny, nx + t * 0.35f, ny - t * 0.35f, 1.3f, Sign); k.Line(nx + t * 0.35f, ny - t * 0.35f, nx + t, ny, 1.3f, Sign); }
        k.Whole(); k.Number(Mathf.RoundToInt(f.speed), w * 0.24f, h * 0.50f, t, f.slow ? Hot : Sign, 1f); k.Number(Mathf.RoundToInt(f.height), w * 0.98f, h * 0.50f, t, Sign, 1f); k.Number(Mathf.RoundToInt(f.heading) % 360, w * 0.5f, h * 0.985f - t * 0.8f, t * 0.8f, Sign, 0.5f, 3);
        k.Letter('G', w * 0.02f, h * 0.27f, t * 0.72f, Sign); k.Tenths(f.load, w * 0.24f, h * 0.27f, t * 0.72f, Sign, 1f); k.Number(Mathf.CeilToInt(f.minutes), w * 0.90f, h * 0.27f, t * 0.72f, f.fuel > JetTank.Low ? Sign : Hot, 1f); k.Word("MIN", w * 0.98f, h * 0.27f, t * 0.40f, Sign, 1f);
        if (!Blink) return; string say = f.burning ? "YONG'IN" : f.dry ? "YOQILGI TUGADI" : f.stalls ? "TEZLIK PAST" : null; if (say != null) k.Word(say, w * 0.5f, h * 0.16f, t * 0.85f, Hot, 0.5f);
    }
}
