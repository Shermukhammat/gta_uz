using System.Collections.Generic;
using UnityEngine;

/// Nobody wants to look at a car or a head from the inside: a strange car the camera is in, or the hero when a wall pushes the
/// camera into him, is not drawn until the camera is out again. Never the car he drives, climbs into or gets out of, and none at all while he looks through
/// his own eyes: then the car is where he wants to be. Added by ChaseCamera, which keeps out of parked cars by itself (it rises over their roofs).
[DefaultExecutionOrder(215)]                                // after the camera and the poses of the hero
public class CameraClear : MonoBehaviour
{
    const float HeadRoom = 0.5f, Edge = 0.35f, Top = 0.1f;      // ChaseCamera passes over a roof with 0.35 m
    static readonly List<Renderer> found = new List<Renderer>(32);

    ChaseCamera cam;
    ICar car; readonly List<Renderer> carParts = new List<Renderer>(32);
    Person hero; readonly List<Renderer> heroParts = new List<Renderer>(8);

    void OnDisable() { Show(carParts); Show(heroParts); car = null; hero = null; }

    void LateUpdate() => Step();

    /// The car that is not drawn right now, or null.
    public ICar Hidden => car;

    /// Once in every picture. Tests call it themselves.
    public void Step()
    {
        if (!cam) cam = GetComponent<ChaseCamera>();
        if (!cam || !cam.Following) { if (car != null || hero) OnDisable(); return; }
        Vector3 at = transform.position;

        ICar inside = null, his = PlayerOnFoot.Instance ? PlayerOnFoot.Instance.Car : null;
        if (!cam.FirstPerson) foreach (var c in CarRegistry.All)
        {
            if (c == Game.PlayerCar || c == his || !c.Alive() || !c.Rig || (c.transform.position - at).sqrMagnitude > 49f) continue;
            var b = c.Rig.bounds; b.extents += new Vector3(Edge, Top, Edge) * (c == car ? 1.5f : 1f);
            if (b.Contains(c.transform.InverseTransformPoint(at))) { inside = c; break; }
        }
        if (inside != car) { Show(carParts); car = inside; if (car != null) Hide(car.transform, carParts); }

        var who = cam.OnFoot && !cam.FirstPerson && PlayerOnFoot.Instance ? PlayerOnFoot.Instance.person : null;
        float room = hero ? HeadRoom + 0.12f : HeadRoom;
        if (who && (!who.head || (who.head.position + Vector3.up * 0.08f - at).sqrMagnitude > room * room)) who = null;
        if (who != hero) { Show(heroParts); hero = who; if (hero) Hide(hero.transform, heroParts); }
    }

    static void Hide(Transform root, List<Renderer> list)
    {
        root.GetComponentsInChildren(true, found);
        foreach (var r in found) if (!r.forceRenderingOff) { r.forceRenderingOff = true; list.Add(r); }
    }

    static void Show(List<Renderer> list) { foreach (var r in list) if (r) r.forceRenderingOff = false; list.Clear(); }
}
