using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Nozzles, gas connectors and charging plugs in their holders, each with its hose: at the station one is at, in a few draw calls and without a thing in the
/// scene. The one that somebody has in his hand or that sits in a car is left out: FillShow draws it, from the same place and with the same hang of the hose.
[DefaultExecutionOrder(125)]                           // after Fuelling: what he has just taken is no longer here
public class PumpTools : MonoBehaviour
{
    public Material toolMaterial;

    public const int Shapes = 5, Lines = 4;            // shapes as in ToolMesh; resting hoses: 0 petrol, 1 and 2 gas (they are mirrored), 3 charging
    public const int Rings = FillShow.Points;          // of a resting hose
    public const float Pumps = 36f, Posts = 48f;       // m from the hero to the middle of the station: from here on one sees them

    /// A tool at rest. shape and line are the meshes, hangs is the place of its handle.
    public struct Item { public int shape, line; public Vector3 hangs; public Matrix4x4 at, hose; }

    /// Number of tools in the last picture.
    public static int Shown { get; private set; }

    static readonly Mesh[] lines = new Mesh[Lines];
    readonly List<Item> items = new List<Item>(40);
    readonly Matrix4x4[][] tools = new Matrix4x4[Shapes][], hoses = new Matrix4x4[Lines][];
    readonly int[] toolsOf = new int[Shapes], hosesOf = new int[Lines];
    Stations.Station at; Bounds bounds; float next;

    void Awake()
    {
        for (int i = 0; i < Shapes; i++) tools[i] = new Matrix4x4[24];
        for (int i = 0; i < Lines; i++) hoses[i] = new Matrix4x4[24];
        Shown = 0;
    }

    /// The hoses are laid while the city loads: later it would be felt.
    void Start() { for (int i = 0; i < Lines; i++) Line(i); for (int i = 0; i < Shapes; i++) ToolMesh.Of(i); }

    void LateUpdate()
    {
        if (Time.unscaledTime >= next) { next = Time.unscaledTime + 0.5f; Look(); }
        Shown = 0; if (at == null || !toolMaterial || !Hose.Rubber) return;
        for (int i = 0; i < Shapes; i++) toolsOf[i] = 0; for (int i = 0; i < Lines; i++) hosesOf[i] = 0;
        foreach (var x in items)
        {
            if (Fuelling.Out(x.hangs)) continue;
            tools[x.shape][toolsOf[x.shape]++] = x.at; hoses[x.line][hosesOf[x.line]++] = x.hose; Shown++;
        }
        var metal = new RenderParams(toolMaterial) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
        var rubber = new RenderParams(Hose.Rubber) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off };
        for (int i = 0; i < Shapes; i++) if (toolsOf[i] > 0) Graphics.RenderMeshInstanced(metal, ToolMesh.Of(i), 0, tools[i], toolsOf[i]);
        for (int i = 0; i < Lines; i++) if (hosesOf[i] > 0) Graphics.RenderMeshInstanced(rubber, Line(i), 0, hoses[i], hosesOf[i]);
    }

    /// Is he at a station now?
    void Look()
    {
        Stations.Station near = null; float d = float.MaxValue;
        if (Game.Focus) foreach (var s in Stations.All)
        {
            float far = (s.at - Game.Focus.position).sqrMagnitude, most = s.charges ? Posts : Pumps;
            if (far < most * most && far < d) { d = far; near = s; }
        }
        if (near == at) return;
        at = near; items.Clear(); if (at == null) return;
        Rest(at, Game.Roads, items); bounds = new Bounds(at.at, Vector3.zero);
        foreach (var x in items) bounds.Encapsulate(x.hangs); bounds.Expand(3f);
    }

    // ------------------------------------------------------------------ places
    /// Every tool of a station in its holder.
    public static void Rest(Stations.Station s, RoadNetwork roads, List<Item> to)
    {
        if (s.charges)
        {
            foreach (var b in Stations.Bays(s, roads))
            {
                var t = Quaternion.Euler(0f, b.yaw, 0f); var g = FuelPlan.PlugHook; Vector3 at = b.pos + t * g.at;
                to.Add(new Item { shape = 3, line = 3, hangs = at, at = Matrix4x4.TRS(at, t * g.turn, Vector3.one), hose = Matrix4x4.TRS(b.pos, t, Vector3.one) });
            }
            return;
        }
        var q = Quaternion.Euler(0f, s.yaw, 0f);
        for (int pump = 0; pump < 4; pump++) for (float face = -1f; face < 2f; face += 2f)
        {
            for (int k = 0; k < 3; k++) Add(FuelPlan.Hook(pump, face, k), new Vector3(-face, 0f, 0f), k, 0, face < 0f);
            if (s.gas != Fuel.None) Add(FuelPlan.GasHook(pump, face), FuelPlan.GasInto(pump), 4, pump % 2 == 0 == face > 0f ? 1 : 2, pump % 2 == 1);
        }
        void Add(Vector3 hook, Vector3 into, int shape, int line, bool turned)
        {
            var g = FuelPlan.AtHook(hook, into); Vector3 at = s.at + q * g.at, foot = s.at + q * new Vector3(hook.x, 0f, hook.z);
            to.Add(new Item { shape = shape, line = line, hangs = at, at = Matrix4x4.TRS(at, q * g.turn, Vector3.one), hose = Matrix4x4.TRS(foot, turned ? q * Quaternion.Euler(0f, 180f, 0f) : q, Vector3.one) });
        }
    }

    // ------------------------------------------------------------------ hoses
    /// A hose that hangs from its holder. Its space: that of the bay for charging, otherwise the ground below the holder, as on the right face of the near box.
    public static Mesh Line(int k)
    {
        if (lines[k]) return lines[k];
        var r = new Rope(FillShow.Points); FuelPlan.Grip g; Vector3 root, away;
        if (k == 3) { g = FuelPlan.PlugHook; root = FuelPlan.PlugRoot; away = Vector3.left; r.radius = FillShow.Thick(FuelPlan.Kind.Plug); }
        else
        {
            bool gas = k > 0; float face = k == 2 ? -1f : 1f; Vector3 hook = gas ? FuelPlan.GasHook(0, face) : FuelPlan.Hook(0, face, 0), into = gas ? FuelPlan.GasInto(0) : Vector3.left, foot = new Vector3(hook.x, 0f, hook.z);
            g = FuelPlan.AtHook(hook - foot, into); root = FuelPlan.Root(hook, into, face, gas) - foot; away = -into; r.radius = FillShow.Thick(gas ? FuelPlan.Kind.Gas : FuelPlan.Kind.Petrol);
            r.step = FuelPlan.Island(-Stations.PumpX, -foot); r.stepTop = FuelPlan.Kerb;
        }
        Vector3 tail = g.P(FuelPlan.Tail), down = g.turn * FuelPlan.TailOut; r.length = FillShow.Length(Vector3.Distance(root, tail), 1.7f);
        r.Lay(root, away, tail, down); for (int i = 0; i < 400 && !r.Calm; i++) r.Step(root, away, tail, down, 1f / 60f);
        // Many of them are seen at once: half of the rings are enough when most of them are where it bends.
        var skin = new Vector3[FillShow.Fine * FillShow.Round]; var less = new Vector3[Rings * FillShow.Round]; var use = new int[Rings]; FillShow.Draw(r.at, r.radius, skin); Bends(skin, use);
        for (int i = 0; i < Rings; i++) System.Array.Copy(skin, use[i] * FillShow.Round, less, i * FillShow.Round, FillShow.Round);
        var m = new Mesh { name = "Resting hose " + k, vertices = less, triangles = FillShow.Skin(Rings) }; m.RecalculateBounds(); return lines[k] = m;
    }

    /// Which rings of a whole hose are kept: as many per degree of a bend as possible.
    static void Bends(Vector3[] skin, int[] use)
    {
        int n = skin.Length / FillShow.Round; var sum = new float[n]; var mid = new Vector3[n];
        for (int i = 0; i < n; i++) { for (int k = 0; k < FillShow.Round; k++) mid[i] += skin[i * FillShow.Round + k]; mid[i] /= FillShow.Round; }
        for (int i = 1; i < n; i++) sum[i] = sum[i - 1] + (mid[i] - mid[i - 1]).magnitude * 60f + 0.5f * (Turn(i - 1) + Turn(i));
        float Turn(int i) => i < 1 || i > n - 2 ? 0f : Vector3.Angle(mid[i] - mid[i - 1], mid[i + 1] - mid[i]);
        int at = 0; use[0] = 0; use[use.Length - 1] = n - 1;
        for (int i = 1; i < use.Length - 1; i++)
        {
            float want = sum[n - 1] * i / (use.Length - 1); at++;
            while (at < n - use.Length + i && sum[at] < want) at++;
            use[i] = at;
        }
    }
}
