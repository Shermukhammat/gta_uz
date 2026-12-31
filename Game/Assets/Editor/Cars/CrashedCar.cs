using System;
using System.Collections.Generic;
using UnityEngine;

/// A car after a crash, without a running game: for the pictures (CarShots, "hits"). The hits go to CarDamage as in the game,
/// then what hangs swings and what fell comes to rest on the road.
public static class CrashedCar
{
    /// at, into: place and direction of the push in the space of the car; places outside of it are put on its outline.
    [Serializable] public class Knock { public float[] at, into; public float kmh = 50f; }

    public static CarDamage Crash(CarController car, Knock[] hits, float seconds, bool blow)
    {
        car.Init();
        var d = car.GetComponent<CarDamage>(); if (!d) d = car.gameObject.AddComponent<CarDamage>();
        d.Init();
        var old = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script;
        var held = new List<Rigidbody>();
        foreach (var rb in UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (!rb.isKinematic) { rb.isKinematic = true; held.Add(rb); }
        Physics.SyncTransforms();
        var box = car.Rig.bounds; float mass = car.Body.mass;
        if (hits != null)
            foreach (var k in hits)
            {
                Vector3 at = box.ClosestPoint(new Vector3(k.at[0], k.at[1], k.at[2])), into = new Vector3(k.into[0], k.into[1], k.into[2]).normalized; float v = k.kmh / 3.6f;
                d.Hit(new CarImpact { point = car.transform.TransformPoint(at), normal = car.transform.TransformDirection(into), impulse = mass * v * 1.05f, speed = v });
            }
        if (blow && d.Pieces) d.Pieces.Blow();
        for (float t = 0f; t < seconds; t += 0.02f)
        {
            if (d.Pieces) d.Pieces.Step(0.02f);
            Airbags.Step(0.02f);
            foreach (var p in CarDebris.All) if (p.Wheel.y > 0f) p.Balance();
            Physics.Simulate(0.02f);
        }
        foreach (var rb in held) if (rb) rb.isKinematic = false;
        Physics.simulationMode = old;
        return d;
    }
}
