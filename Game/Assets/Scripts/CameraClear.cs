using System.Collections.Generic;
using UnityEngine;

/// Nobody wants to look at a car or a head from the inside: a car the camera is in, or the hero when a wall pushes the
/// camera into him, is not drawn until the camera is out again. Added by ChaseCamera.
[DefaultExecutionOrder(215)]                                // after the camera and the poses of the hero
public class CameraClear : MonoBehaviour
{
    const float HeadRoom = 0.5f, Edge = 0.35f;
    static readonly List<Renderer> found = new List<Renderer>(32);

    ChaseCamera cam;
    ICar car; readonly List<Renderer> carParts = new List<Renderer>(32);
    Person hero; readonly List<Renderer> heroParts = new List<Renderer>(8);

    void Awake() => cam = GetComponent<ChaseCamera>();
    void OnDisable() { Show(carParts); Show(heroParts); car = null; hero = null; }

    void LateUpdate()
    {
        if (!cam || !cam.Following) { if (car != null || hero) OnDisable(); return; }
        Vector3 at = transform.position;

        ICar inside = null;
        foreach (var c in CarRegistry.All)
        {
            if (c == Game.PlayerCar || !c.Alive() || !c.Rig || (c.transform.position - at).sqrMagnitude > 49f) continue;
            var b = c.Rig.bounds; b.Expand(c == car ? Edge * 3f : Edge * 2f);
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
