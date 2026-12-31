using System.Collections.Generic;
using UnityEngine;

/// Parts of cars that lie on the road after a crash. They stay there: only when there are too many, the oldest one that nobody
/// sees goes. Everything comes from pools, so a crash makes no garbage once a few parts have fallen. One object, made when first needed.
public class CarDebris : MonoBehaviour
{
    const float Seen = 115f, Safe = 60f;                 // m: farther parts are not drawn, nearer ones are never taken away

    static CarDebris instance;
    readonly List<CarDebrisPiece> lying = new List<CarDebrisPiece>(48);       // the oldest first
    readonly Stack<CarDebrisPiece> bodies = new Stack<CarDebrisPiece>();
    readonly Stack<PieceLook> looks = new Stack<PieceLook>();
    float wait;

    /// How many parts may lie around.
    public static int Most => Quality.Tier == QualityTier.Low ? 16 : Quality.Tier == QualityTier.Medium ? 30 : 48;
    public static int Count => instance ? instance.lying.Count : 0;
    public static IReadOnlyList<CarDebrisPiece> All => instance ? instance.lying : none;
    static readonly List<CarDebrisPiece> none = new List<CarDebrisPiece>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => instance = null;

    static CarDebris Get()
    {
        if (instance) return instance;
        instance = new GameObject("CarDebris") { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave }.AddComponent<CarDebris>();
        // Parts touch the ground, buildings and cars. People, wheels and each other they do not.
        for (int l = 0; l < 32; l++)
            Physics.IgnoreLayerCollision(Layers.Debris, l, !(l == 0 || l == Layers.Ground || l == Layers.Building || l == Layers.Prop || l == Layers.Car));
        return instance;
    }

    /// Something to draw a loose part with.
    public static PieceLook Look() { var d = Get(); return d.looks.Count > 0 ? Use(d.looks.Pop()) : new PieceLook(); }
    static PieceLook Use(PieceLook l) { l.go.SetActive(true); return l; }

    public static void Back(PieceLook look)
    {
        if (look == null || !look.go) return;
        look.Rest();
        if (!instance) { if (Application.isPlaying) Destroy(look.go); else DestroyImmediate(look.go); return; }
        look.t.SetParent(instance.transform, false); look.go.SetActive(false);
        instance.looks.Push(look);
    }

    /// A part leaves its car and flies on. It keeps the place it had, speed and spin are in world space.
    public static CarDebrisPiece Throw(PieceLook look, float mass, Vector3 speed, Vector3 spin, CarController from)
    {
        var d = Get();
        CarDebrisPiece b = null;
        while (d.bodies.Count > 0 && !b) b = d.bodies.Pop();
        if (!b) b = CarDebrisPiece.Make();
        d.lying.Add(b);
        b.Begin(look, mass, speed, spin, from);
        d.Limit();
        return b;
    }

    /// Everything off the road: a new game, a rest at home.
    public static void Sweep() { if (instance) while (instance.lying.Count > 0) instance.Take(instance.lying.Count - 1); }

    void Take(int i)
    {
        var b = lying[i]; lying.RemoveAt(i);
        if (!b) return;
        Back(b.End()); b.transform.SetParent(transform, false); bodies.Push(b);
    }

    void Limit()
    {
        int most = Most;
        for (int i = 0; i < lying.Count - 1 && lying.Count > most;)
        {
            if (lying[i] && InTheWay(lying[i].transform.position)) i++;
            else Take(i);
        }
        while (lying.Count > most * 3 / 2) Take(0);
    }

    /// Near enough, or in the picture: may not vanish.
    static bool InTheWay(Vector3 at)
    {
        if (!Game.Focus) return false;
        if ((at - Game.Focus.position).sqrMagnitude < Safe * Safe) return true;
        var c = Camera.main;
        if (!c) return false;
        Vector3 v = c.WorldToViewportPoint(at);
        return v.z > 0f && v.z < Seen && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    void Update()
    {
        wait -= Time.deltaTime;
        if (wait > 0f) return;
        wait = 0.4f;
        Vector3 eye = Game.Focus ? Game.Focus.position : transform.position;
        for (int i = lying.Count - 1; i >= 0; i--)
        {
            var b = lying[i];
            if (!b || b.transform.position.y < -40f) { Take(i); continue; }                    // fell out of the world
            b.See((b.transform.position - eye).sqrMagnitude < Seen * Seen);
        }
        Limit();
    }
}
