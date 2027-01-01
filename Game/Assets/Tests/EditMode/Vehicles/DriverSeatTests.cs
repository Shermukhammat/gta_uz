using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// The view from inside a car looks out of the face of whoever drives it. Its head is not drawn there, so a camera beside or behind the face shows an empty collar.
public class DriverSeatTests
{
    [Serializable] class Info { public Vector3 driverSeat, driverEye, boundsMin, boundsMax, wheelHub; }

    static string Folder => Path.Combine(Application.dataPath, "Cars", "Models");
    static IEnumerable<string> Cars() => Directory.GetFiles(Folder, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x);

    /// Where the eyes of our two heroes are while they sit (the clip "Sit"), measured from the hip point of the seat. Tools/pose/pose.py works them out.
    static readonly (string who, Vector3 eyes)[] Heroes = { ("bolta", new Vector3(0f, 0.681f, -0.064f)), ("aziza", new Vector3(0f, 0.654f, -0.096f)) };

    [Test] public void TheCameraIsInFrontOfHisFace([ValueSource(nameof(Cars))] string car)
    {
        var info = JsonUtility.FromJson<Info>(File.ReadAllText(Path.Combine(Folder, car + ".json"))); Vector3 eye = CarRig.EyeFor(info.driverSeat, info.driverEye);
        Assert.Less(Vector3.Distance(eye, info.driverEye), 0.011f, "the number in the file is right, nothing has to be corrected");
        foreach (var (who, eyes) in Heroes)
        {
            Vector3 off = eye - (info.driverSeat + eyes); string say = $"{car}, {who}: {off.x * 100f:F1} cm beside, {off.y * 100f:F1} above, {off.z * 100f:F1} in front of his eyes";
            Assert.Less(Mathf.Abs(off.x), 0.03f, say); Assert.That(off.y, Is.InRange(-0.06f, 0.05f), say); Assert.That(off.z, Is.InRange(0.055f, 0.25f), say);
        }
        Assert.Less(eye.y, info.boundsMax.y - 0.1f, "under the roof"); Assert.Greater(eye.y, info.boundsMax.y * 0.6f);
    }

    [Test] public void AWrongNumberIsCorrected()
    {
        Vector3 seat = new Vector3(-0.33f, 0.64f, 0f), eye = CarRig.EyeFor(seat, new Vector3(-0.25f, 1.1f, -0.12f));
        Assert.Less(Vector3.Distance(eye, new Vector3(-0.33f, 1.25f, 0f)), 0.001f);
        var good = seat + new Vector3(0f, 0.635f, 0.08f); Assert.Less(Vector3.Distance(CarRig.EyeFor(seat, good), good), 0.0001f);
    }
}
