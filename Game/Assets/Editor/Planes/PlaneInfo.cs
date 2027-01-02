using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// What Planes/Models/<id>.json says about a plane, and what follows from it. Plain code: the tests without Unity (Tools/sim) read it too.
[Serializable]
public class PlaneInfo
{
    public string id = "", title = "", credit = "";
    public bool jet = true, heavy, hovers;             // can be flown; an airliner; can stand in the air on its jets
    public float stand = 2f, nozzle = 0.45f, low, cruise = 125f, top = 205f, turn = 27f, roll = 130f, wide, foldTime = 3.6f, push = 12f, load = 7f, pull = 0.3f, bleed = 7f, ease = 1f;
    public float litres = 6000f, minutes = 16f;        // a full tank, as the real one has it, and how long it lasts here
    public Vector3 port, portOut = Vector3.left;       // where the fuel hose goes in, and which way that side looks (Blender/planes/port.py)
    public Vector3 eye, min, max;
    public Vector3[] nozzles = new Vector3[0];
    public JetGear.Part[] fold = new JetGear.Part[0];
    public JetRoof.Roof roof = new JetRoof.Roof();
    public JetRoof.Ladder ladder = new JetRoof.Ladder();
    public JetLift.Plan lift = new JetLift.Plan();     // what opens when it stands on its jets (<id>_lift.kmesh, Blender/planes/lift.py)

    public JetCockpit.Plan cockpit = new JetCockpit.Plan();        // where he looks from, stick, lever and screens (<id>_cockpit.kmesh, Blender/planes/cockpit.py)

    public JetSurfaces.Part[] moves = new JetSurfaces.Part[0];     // what moves on its wings and its tail (<id>_move.kmesh, Blender/planes/surfaces.py)

    /// Its glass roof opens (<id>_roof.kmesh, Blender/planes/roof.py).
    public bool Opens => roof.angle != 0f;

    public float Length => max.z - min.z;

    /// What the file does not say keeps the value from above.
    public static PlaneInfo Read(string id)
    {
        var i = new PlaneInfo();
        JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(Application.dataPath, "Planes", "Models", id + ".json")), i);
        return i;
    }

    public JetTank Tank() => new JetTank { litres = litres, minutes = minutes };

    public JetNumbers Numbers() => heavy ? JetNumbers.Liner(stand) : new JetNumbers { stand = stand, cruise = cruise, top = top, turn = turn, rollRate = roll, hovers = hovers, push = push, load = load, pull = pull, bleed = bleed, ease = ease };

    /// Metres from the middle down to the belly.
    public float Belly => Mathf.Clamp(-min.y * 0.85f, 0.6f, stand);

    /// The points that must not touch anything: nose, wing tips, top of the tail, middle, and half way out on the wings.
    /// Not its engines: they hang so low that a landing with one wing a little down would end in a fire.
    public Vector3[] Feelers(Vector3[] points)
    {
        Vector3 tip = points.OrderByDescending(p => p.x).First(), tail = points.OrderByDescending(p => p.y).First();
        var f = new[] { new Vector3(0f, 0f, max.z - 0.5f), new Vector3(tip.x - 0.3f, tip.y, tip.z), new Vector3(-tip.x + 0.3f, tip.y, tip.z), new Vector3(tail.x, tail.y - 0.3f, tail.z), Vector3.zero };
        Vector3 half = tip * 0.5f;
        var near = points.Where(p => Mathf.Abs(p.x - half.x) < 0.8f && p.y > tip.y * 0.5f - 1.5f).ToArray();
        if (near.Length > 0) half = new Vector3(half.x, near.Average(p => p.y), near.Average(p => p.z));
        return f.Concat(new[] { half, new Vector3(-half.x, half.y, half.z) }).ToArray();
    }

    /// Boxes for the body, the wings and the three groups of wheels, cut from the corners of its shape and of its wheels.
    public List<Bounds> Boxes(Vector3[] points, Vector3[] wheels)
    {
        var made = new List<Bounds>(); float half = Mathf.Max(0.7f, Length * 0.045f); const int Slices = 6;
        void Box(Vector3[] of, Func<Vector3, bool> which)
        {
            var l = of.Where(which).ToArray(); if (l.Length < 8) return;
            var b = new Bounds(l[0], Vector3.zero); foreach (var q in l) b.Encapsulate(q);
            b.size = Vector3.Max(b.size, Vector3.one * 0.2f); made.Add(b);
        }
        for (int k = 0; k < Slices; k++)
        {
            float a = Mathf.Lerp(min.z, max.z, (float)k / Slices), b = Mathf.Lerp(min.z, max.z, (k + 1f) / Slices);
            Box(points, q => q.z >= a && q.z <= b && Mathf.Abs(q.x) < half && q.y < max.y * 0.45f);
        }
        for (int s = -1; s <= 1; s += 2)
            for (int k = 0; k < 3; k++)
            {
                float a = Mathf.Lerp(half, max.x, k / 3f), b = Mathf.Lerp(half, max.x, (k + 1f) / 3f), to = s;
                Box(points, q => q.x * to >= a && q.x * to <= b && q.y < max.y * 0.45f);
            }
        // Only the lowest part of a leg: the wheels themselves, or an open door would be a wall.
        float tyre = -stand + (heavy ? 1.3f : 0.75f), side = heavy ? 1.5f : 0.9f;
        Box(wheels, q => q.y < tyre && Mathf.Abs(q.x) < side && q.z > 1f);
        Box(wheels, q => q.y < tyre && -q.x > side); Box(wheels, q => q.y < tyre && q.x > side);
        return made;
    }
}
