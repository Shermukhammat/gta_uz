using System.Collections.Generic;
using UnityEngine;

/// How one filling goes: where the tool hangs and where it goes into the car, where the one who does it stands, which way he walks and from where it looks
/// good. Only places and sizes, no scene: everything here can be checked for every car at every pump without playing.
public class FuelPlan
{
    public enum Kind : byte { Petrol, Gas, Plug, Jet }

    /// Somebody stands here and looks this way.
    public struct Place { public Vector3 at; public float yaw; public Place(Vector3 a, float y) { at = a; yaw = y; } }
    /// A tool: where the hand holds it, and its turn. +z goes into the hole, +y is up.
    public struct Grip { public Vector3 at; public Quaternion turn; public Vector3 P(Vector3 p) => at + turn * p; }
    public struct View { public Vector3 at, look; public View(Vector3 a, Vector3 l) { at = a; look = l; } }

    /// What counts of a car. Points in its own space, where the real car has them: left or right, in front or behind (x below 0 = left).
    public struct Shape
    {
        public Vector3 at; public Quaternion turn; public float half, front, back;
        public Vector3 fill, fillOut, plug, plugOut, valve, door;              // fuel cap, charging socket, gas valve under the bonnet, place beside the driver's door
        public bool bonnet;
        public Vector3 W(Vector3 p) => at + turn * p;
        public Vector3 Ahead => turn * Vector3.forward;
        /// A point on the side where it is wanted, for what both sides have.
        public static Vector3 On(Vector3 p, float side) => new Vector3(Mathf.Abs(p.x) * side, p.y, p.z);

        /// A car that stands there. min and max are its sides, edge is the rear edge of the driver's door: behind it he stands when he has got out (CarEntry).
        public static Shape Of(Vector3 at, Quaternion turn, Vector3 min, Vector3 max, Vector3 fill, Vector3 fillOut, Vector3 plug, Vector3 plugOut, Vector3 valve, float edge)
        {
            var s = new Shape { at = at, turn = turn, half = max.x, front = max.z, back = min.z, fill = fill, fillOut = fillOut, plug = plug, plugOut = plugOut, valve = valve, bonnet = valve != Vector3.zero, door = new Vector3(min.x - 0.44f, 0f, edge - 0.22f) };
            s.Guess(max - min); return s;
        }

        /// Cars whose places nobody has looked for get them by rule of thumb.
        void Guess(Vector3 size)
        {
            if (fill == Vector3.zero) { fill = new Vector3(-size.x * 0.455f, Mathf.Min(0.86f, size.y * 0.56f), -0.30f * size.z); fillOut = Vector3.left; }
            if (plug == Vector3.zero) { plug = new Vector3(-size.x * 0.455f, Mathf.Min(0.80f, size.y * 0.54f), 0.27f * size.z); plugOut = Vector3.left; }
        }
    }

    // The tools, in their own space: here the spout goes through the skin of the car and into the holder, and here the hose is fixed.
    public static readonly Vector3 InCar = new Vector3(0f, 0.035f, 0.20f), InHolder = new Vector3(0f, 0.045f, 0.14f), Tail = new Vector3(0f, -0.085f, -0.075f), TailOut = new Vector3(0f, -0.77f, -0.64f);
    public const float Arm = 0.17f;                                            // his right hand is so far beside his middle, m
    public const float Room = 0.27f;                                           // he walks at least so far from things, where there is so much
    public const float Kerb = 0.17f;                                           // height of the pump island
    const float HookY = 1.21f, Hook0 = -0.21f, HookStep = 0.22f, Face = 0.28f, End = 0.45f, KerbX = 0.75f, KerbZ = 4.2f;       // the model fuel_station

    public Kind kind; public bool ok; public string why = "";
    public Shape car;
    public Grip hangs, sits;
    public Place holder, filler, door, looks;           // looks: beside a jet, clear of the hose, while it flows
    public Vector3 lid, lidOut;                // the hole in the skin
    public Vector3 root, rootOut;              // where the hose comes out
    public float hose;                         // m, when it is pulled out
    public bool round;                         // the hole is on the other side of the car: the hose goes round it
    public float end;                          // round which end of the car he carries it: 1 its nose, -1 its tail
    public int pump, hook; public float face;  // which tool: box 0-3 (left island near, far, right island near, far), place on its face, side of the box
    public bool underBonnet;                   // somebody has to open it first
    public Transform plane;                    // a jet is filled, not a car
    public WalkWay.Block kerb; public float kerbTop;      // what the pumps stand on, 0 = nothing
    public float ground;
    public readonly List<WalkWay.Block> blocks = new List<WalkWay.Block>(16);
    public readonly List<View> views = new List<View>(4);

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.normalized; }
    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

    /// In front of a thing, so far from it, so that it is before his right hand. to = the way he looks.
    static Place Before(Vector3 target, Vector3 to, float far, float ground)
    {
        to = Flat(to); Vector3 p = target - to * far - Vector3.Cross(Vector3.up, to) * Arm; p.y = ground; return new Place(p, Yaw(to));
    }

    /// Standing here he turns until the thing is before his right hand.
    static Place Turned(Vector3 at, Vector3 target, float ground)
    {
        Vector3 d = target - at; d.y = 0f; at.y = ground; return new Place(at, Yaw(d) - Mathf.Asin(Mathf.Clamp(Arm / Mathf.Max(0.2f, d.magnitude), 0f, 0.8f)) * Mathf.Rad2Deg);
    }

    static Grip Into(Vector3 hole, Vector3 to, float down, Vector3 point)
    {
        var g = new Grip { turn = Quaternion.LookRotation(Flat(to), Vector3.up) * Quaternion.Euler(down, 0f, 0f) }; g.at = hole - g.turn * point; return g;
    }

    List<WalkWay.Block> near;
    void Body()
    {
        blocks.Add(new WalkWay.Block(car.W(new Vector3(0f, 0f, (car.front + car.back) * 0.5f)), Yaw(car.Ahead), car.half, (car.front - car.back) * 0.5f));
        if (near != null) blocks.AddRange(near);
    }

    void Island(Stations.Station s, Quaternion q)
    {
        foreach (float x in new[] { -Stations.PumpX, Stations.PumpX })
        {
            foreach (float z in new[] { -Stations.PumpApart, Stations.PumpApart }) blocks.Add(new WalkWay.Block(s.at + q * new Vector3(x, 0f, Stations.PumpZ + z), s.yaw, Face, End));
            foreach (float z in new[] { -3.2f, 3.2f }) blocks.Add(new WalkWay.Block(s.at + q * new Vector3(x, 0f, Stations.PumpZ + z), s.yaw, 0.24f, 0.24f));
            foreach (float z in new[] { -4f, 4f }) blocks.Add(new WalkWay.Block(s.at + q * new Vector3(x, 0f, Stations.PumpZ + z), s.yaw, 0.07f, 0.07f));
        }
    }

    /// The kerb one row of pumps stands on, in the space of the station. x = the middle of the row.
    public static WalkWay.Block Island(float x, Vector3 moved) => new WalkWay.Block(new Vector3(x, 0f, Stations.PumpZ) + moved, 0f, KerbX, KerbZ);

    bool No(string word) { why = word; return ok = false; }

    /// Where the gas connectors hang: on the outer ends of the boxes, near to the lane they are for.
    public static Vector3 GasHook(int pump, float face) => new Vector3((pump < 2 ? -1f : 1f) * Stations.PumpX + face * 0.14f, HookY, Stations.PumpZ + (pump % 2 == 0 ? -1f : 1f) * (Stations.PumpApart + End));
    /// The middle of the holder for a kind of petrol (0-2) on a face of a box.
    public static Vector3 Hook(int pump, float face, int kind) => new Vector3((pump < 2 ? -1f : 1f) * Stations.PumpX + face * Face, HookY, Stations.PumpZ + (pump % 2 == 0 ? -1f : 1f) * Stations.PumpApart + face * (Hook0 + HookStep * kind));
    /// How a tool hangs there, in the space of the station.
    public static Grip AtHook(Vector3 hook, Vector3 into) => Into(hook, into, 12f, InHolder);
    public static Vector3 GasInto(int pump) => pump % 2 == 0 ? Vector3.forward : Vector3.back;
    /// Where the hose of a holder comes out of the pump.
    public static Vector3 Root(Vector3 hook, Vector3 into, float face, bool gas) => new Vector3(hook.x, 0.60f, hook.z) - into * 0.015f + (gas ? Vector3.right * (face * 0.06f) : Vector3.forward * (face * 0.05f));

    /// Petrol or diesel: he takes the nozzle on the face of the nearest box that looks at his car and puts it into the fuel cap. When that is on the other
    /// side, he pulls the hose round the car.
    /// others = cars that stand near.
    public static FuelPlan Petrol(Stations.Station s, Shape c, int kind, List<WalkWay.Block> others = null) { var p = new FuelPlan { kind = Kind.Petrol, car = c, hook = Mathf.Clamp(kind, 0, 2), near = others }; p.ok = p.Make(s, false); return p; }
    /// Propane or methane: a worker brings the hose from the end of the box to the valve under the bonnet. Cars without a bonnet have it in the rear quarter.
    public static FuelPlan Gas(Stations.Station s, Shape c, List<WalkWay.Block> others = null) { var p = new FuelPlan { kind = Kind.Gas, car = c, underBonnet = c.bonnet, near = others }; p.ok = p.Make(s, true); return p; }

    bool Make(Stations.Station s, bool gas)
    {
        var q = Quaternion.Euler(0f, s.yaw, 0f); var back = Quaternion.Inverse(q); ground = s.at.y + Stations.Yard;
        Vector3 me = back * (car.at - s.at), ahead = back * car.Ahead;
        float island = me.x < 0f ? -Stations.PumpX : Stations.PumpX; face = me.x < island ? -1f : 1f;
        float facing = ahead.z * face > 0f ? -1f : 1f;                                     // the side of the car that looks at the pumps: -1 its left
        float side = underBonnet ? facing : car.fill.x < 0f ? -1f : 1f; round = side != facing;
        Body(); Island(s, q); door = new Place(car.W(car.door), Yaw(car.Ahead)); door.at.y = ground;
        if (Mathf.Abs(ahead.z) < 0.80f) return No("stands across");
        // the hole
        Vector3 hole, away;
        if (underBonnet) { hole = Shape.On(car.valve, side); away = Vector3.forward; } else { hole = car.fill; away = car.fillOut; }
        lid = car.W(hole); lidOut = car.turn * away;
        Vector3 there = back * (lid - s.at);
        int box = there.z < Stations.PumpZ ? 0 : 1; pump = (island < 0f ? 0 : 2) + box;
        float gap = Mathf.Abs((back * (car.W(Shape.On(car.fill, facing)) - s.at)).x - island) - Face;       // between the car and the box
        if (gap < 0.60f) return No("too close to the pump"); if (gap > 2.2f) return No("too far from the pump");

        // the holder
        Vector3 h = gas ? GasHook(pump, face) : Hook(pump, face, hook), into = gas ? GasInto(pump) : new Vector3(-face, 0f, 0f);
        Grip g = AtHook(h, into); hangs = new Grip { at = s.at + q * g.at, turn = q * g.turn };
        holder = Before(s.at + q * h, q * into, gas ? 0.50f : Mathf.Clamp(gap - 0.24f, 0.34f, 0.54f), ground);
        kerb = new WalkWay.Block(s.at + q * new Vector3(island, 0f, Stations.PumpZ), s.yaw, KerbX, KerbZ); kerbTop = s.at.y + Kerb;
        root = s.at + q * Root(h, into, face, gas); rootOut = Flat(q * -into);

        // the car
        if (underBonnet)
        {
            sits = Into(lid, -car.Ahead, 42f, InCar); Vector3 f = Flat(car.Ahead);
            filler = Before(lid, -car.Ahead, 0f, ground); filler.at += f * (car.front + 0.30f - car.valve.z); filler.at.y = ground;
        }
        else
        {
            // Beside the pumps he stands on the yard, not with half a foot on their kerb, when there is so much room.
            sits = Into(lid, -lidOut, 14f, InCar); filler = Before(lid, -lidOut, round ? 0.50f : Mathf.Clamp(gap + Face - KerbX - 0.08f, 0.40f, 0.54f), ground);
        }
        if (Near(holder.at) < 0.12f || Near(filler.at) < 0.12f) return No("too close to the pump");
        Turns(); float far = Far(sits.P(Tail)); hose = Mathf.Clamp(far * 1.15f + 0.95f, 1.7f, round ? 11f : 4.6f);
        if (far > (round ? 9.2f : 3.6f)) return No("the hose is too short");

        // from where one sees it
        Vector3 f1 = Flat(car.Ahead), o = Flat(car.turn * new Vector3(side, 0f, 0f)), up = Vector3.up * ground, low = new Vector3(1f, 0f, 1f);
        Vector3 L(Vector3 p) => Vector3.Scale(p, low) + up;
        if (underBonnet)
        {
            Vector3 n = L(car.W(new Vector3(0f, 0f, car.front)));
            views.Add(new View(n + f1 * 2.5f - o * 2.1f + Vector3.up * 1.65f, n + Vector3.up * 0.95f)); views.Add(new View(n + f1 * 3.1f + o * 1.1f + Vector3.up * 1.75f, n + Vector3.up * 0.95f));
            views.Add(new View(n + f1 * 1.2f - o * 3.0f + Vector3.up * 1.8f, n + Vector3.up * 0.95f));
        }
        else if (round) Beside(L(lid), o, -f1);
        else
        {
            Vector3 n = L(lid); float w = Mathf.Clamp(gap * 0.5f, 0.3f, 0.7f);
            views.Add(new View(n + o * (w + 0.12f) - f1 * 3.1f + Vector3.up * 1.62f, n + o * 0.30f + Vector3.up * 1.0f)); views.Add(new View(n + o * (w + 0.12f) + f1 * 3.3f + Vector3.up * 1.62f, n + o * 0.30f + Vector3.up * 1.0f));
            views.Add(new View(n - f1 * 3.0f - o * 1.6f + Vector3.up * 2.1f, n + o * 0.2f + Vector3.up * 0.9f));
        }
        Clear(); return Ways();
    }

    /// Views of a place on the side of the car where nothing else stands. on = along the car, to where it is nice to see more of it.
    void Beside(Vector3 n, Vector3 o, Vector3 on)
    {
        views.Add(new View(n + o * 2.7f + on * 1.5f + Vector3.up * 1.62f, n + o * 0.35f + on * 0.5f + Vector3.up * 0.85f)); views.Add(new View(n + o * 2.5f - on * 2.0f + Vector3.up * 1.7f, n + o * 0.35f + on * 0.6f + Vector3.up * 0.85f));
        views.Add(new View(n + o * 1.5f - on * 3.0f + Vector3.up * 2.4f, n + o * 0.3f + on * 0.9f + Vector3.up * 0.7f));
    }

    // ---------------------------------------------------------------- the hose round the car
    const float Skin = 0.05f;                                                  // it stays so far from the sides
    static readonly Vector3[] two = new Vector3[2];

    /// Round which end of the car he walks with the tool.
    void Turns()
    {
        end = 0f; if (!Way(holder.at, filler.at, way)) return;
        foreach (var p in way) { float y = blocks[0].In(p).y; if (Mathf.Abs(y) > blocks[0].half) { end = Mathf.Sign(y); return; } }
    }

    /// The corners of the car round which a hose goes from a to b, on the ground. None when nothing is between them.
    public static int Bends(WalkWay.Block car, float end, Vector3 a, Vector3 b, float ground, Vector3[] into)
    {
        Vector2 p = new Vector2(a.x, a.z), q = new Vector2(b.x, b.z); if (!WalkWay.Cuts(car, p, q, 0f)) return 0;
        Vector2 from = car.In(p), to = car.In(q); if (end == 0f) end = to.y < 0f ? -1f : 1f;
        Vector2 C(float side, float e) => car.Out(new Vector2((side < 0f ? -1f : 1f) * (car.wide + Skin), e * (car.half + Skin)));
        if (WalkWay.Cuts(car, p, C(from.x, end), 0f)) end = -end;
        Vector2 one = C(from.x, end), last = C(to.x, end);
        Vector3 G(Vector2 v) => new Vector3(v.x, ground + 0.02f, v.y);
        if (!WalkWay.Cuts(car, p, last, 0f)) { into[0] = G(last); return 1; }
        into[0] = G(one); if (!WalkWay.Cuts(car, one, q, 0f)) return 1;
        into[1] = G(last); return 2;
    }

    /// Metres of hose from where it comes out to a tool that is held there.
    public float Far(Vector3 tail) => Far(blocks[0], end, root, tail, ground);
    public static float Far(WalkWay.Block car, float end, Vector3 a, Vector3 b, float ground)
    {
        int n = Bends(car, end, a, b, ground, two); if (n == 0) return Vector3.Distance(a, b);
        float sum = 0f; Vector3 p = a; for (int i = 0; i <= n; i++) { Vector3 q = i < n ? two[i] : b; float y = q.y - p.y; q.y = p.y; sum += Mathf.Max((q - p).magnitude, Mathf.Abs(y)); q.y += y; p = q; }
        return Mathf.Max(sum, Vector3.Distance(a, b));
    }

    /// Metres to the nearest thing.
    float Near(Vector3 p) { float least = 99f; foreach (var b in blocks) least = Mathf.Min(least, b.Away(new Vector2(p.x, p.z))); return least; }

    /// Nobody looks out of a pump or a car.
    void Clear() { for (int i = views.Count - 1; i >= 0; i--) if (Near(views[i].at) < 0.06f) views.RemoveAt(i); }

    /// The charging post: he takes the plug out and puts it into the socket, wherever this car has it. The cable lies along or round the car.
    public static FuelPlan Charge(Stations.Bay b, Shape c, bool totem, List<WalkWay.Block> others = null)
    {
        var p = new FuelPlan { kind = Kind.Plug, car = c, ground = b.pos.y, near = others }; p.ok = p.Make(b, totem); return p;
    }

    /// Where the cable comes out of a charging post, in the space of the bay.
    public static readonly Vector3 PlugRoot = new Vector3(Stations.PostX - 0.30f, 1.42f, Stations.PostZ - 0.05f);
    public static Grip PlugHook => Into(new Vector3(Stations.PostX, Stations.PlugHeight, Stations.PostZ - Stations.PlugOut), Vector3.forward, 8f, InHolder);

    bool Make(Stations.Bay b, bool totem)
    {
        var q = Quaternion.Euler(0f, b.yaw, 0f); var back = Quaternion.Inverse(q); Vector3 me = back * (car.at - b.pos), ahead = back * car.Ahead; bool nose = ahead.z > 0f;
        Body(); door = new Place(car.W(car.door), Yaw(car.Ahead)); door.at.y = ground;
        blocks.Add(new WalkWay.Block(b.pos + q * new Vector3(Stations.PostX, 0f, Stations.PostZ), b.yaw, 0.30f, 0.21f));
        if (totem) blocks.Add(new WalkWay.Block(b.pos + q * new Vector3(-0.63f, 0f, 3.35f), b.yaw, 0.62f, 0.18f));
        if (Mathf.Abs(ahead.z) < 0.85f) return No("stands across");
        lid = car.W(car.plug); lidOut = car.turn * car.plugOut;
        Grip g = PlugHook; hangs = new Grip { at = b.pos + q * g.at, turn = q * g.turn };
        sits = Into(lid, -lidOut, 10f, InCar); filler = Before(lid, -lidOut, 0.46f, ground);
        root = b.pos + q * PlugRoot; rootOut = Flat(q * Vector3.left);

        // In front of the post when the car leaves room there, otherwise beside it, on the side he comes from.
        float end = me.z + (nose ? car.front : -car.back) * Mathf.Abs(ahead.z), z = Mathf.Clamp(end + 0.31f, 2.52f, 2.90f), beside = z < 2.535f ? 0.42f : 0.45f; Vector3 hook = b.pos + q * new Vector3(Stations.PostX, Stations.PlugHeight, Stations.PostZ - Stations.PlugOut);
        var tries = new[] { new Vector3(Stations.PostX - Arm, 0f, Stations.PostZ - Stations.PlugOut - 0.52f), new Vector3(Stations.PostX + (nose ? -beside : beside), 0f, z), new Vector3(Stations.PostX + (nose ? beside : -beside), 0f, z) };
        end = nose ? 1f : -1f; float far = Far(sits.P(Tail)); round = Bends(blocks[0], end, root, sits.P(Tail), ground, two) > 0; hose = Mathf.Clamp(far * 1.2f + 1.5f, 3f, 10f);
        Vector3 f1 = Flat(car.Ahead) * (nose ? 1f : -1f), o = Flat(lidOut), n = lid; n.y = ground;
        Beside(n, o, f1); Clear();
        foreach (var t in tries)
        {
            Vector3 at = b.pos + q * t; if (Near(at) < 0.14f) continue;
            holder = Turned(at, hook, ground); if (Ways()) return true;
        }
        return No("no way to the post");
    }

    static readonly List<Vector2> way = new List<Vector2>(8);
    // ---------------------------------------------------------------- a jet
    /// How a tool hangs in a holder whose hole is here. into = the way it is pushed in.
    public static Grip Hang(Vector3 hole, Vector3 into) => Into(hole, into, 12f, InHolder);

    /// From the fuel truck (its holder, the end of its hose and the block it stands on) to the side of a jet. port and out in the space of the jet.
    public static FuelPlan Jet(Vector3 hole, Vector3 into, Vector3 root, WalkWay.Block truck, Transform plane, Vector3 port, Vector3 out_, List<WalkWay.Block> others, float ground)
    {
        var p = new FuelPlan { kind = Kind.Jet, plane = plane, ground = ground, root = root, rootOut = Flat(-into), car = new Shape { at = plane.position, turn = Quaternion.Euler(0f, plane.eulerAngles.y, 0f) } };
        p.blocks.Add(truck); p.blocks.AddRange(others); p.hangs = Hang(hole, into); p.holder = Before(hole, into, 0.46f, ground);
        p.lid = p.car.W(port); p.lidOut = p.car.turn * out_; p.sits = Into(p.lid, -p.lidOut, 8f, InCar); p.filler = Before(p.lid, -p.lidOut, 0.60f, ground); p.hose = JetHose;
        Vector3 aside = p.filler.at + p.car.turn * new Vector3(0f, 0f, -0.8f) + Flat(p.lidOut) * 0.3f, see = p.lid - aside; p.looks = new Place(aside, Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg);
        p.ok = p.Way(p.holder.at, p.filler.at, way) || p.No("no way to the jet"); if (p.ok && p.Far(p.sits.P(Tail)) > JetHose - 1f) p.No("the hose is too short"); return p;
    }
    public const float JetHose = 22f;

    bool Ways() => Way(door.at, holder.at, way) && Way(holder.at, filler.at, way) && Way(filler.at, door.at, way) || No("no way round the car");

    /// The corners he walks round, and the goal. false = there is no free way.
    public bool Way(Vector3 from, Vector3 to, List<Vector2> into) => WalkWay.Find(new Vector2(from.x, from.z), new Vector2(to.x, to.z), blocks, Room, into);
}
