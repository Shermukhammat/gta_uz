using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// In traffic a car shows only its simple model with dark windows. When the player takes it, the near one with seats, dashboard
/// and clear windows has to come back and stay, also after the driver has climbed out: without it the view from inside is black.
public class TakenCarTests
{
    [Test]
    public void TheNearModelStays([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        var model = CarFactory.Prefab(id);
        if (!model) Assert.Ignore("no model yet");
        var go = Object.Instantiate(model);
        try
        {
            var car = go.GetComponent<CarController>(); car.Init();
            var lod = car.Rig.lod; int levels = lod.lodCount; var near = lod.GetLODs()[0].renderers.Where(r => r).ToArray();
            TakenCar.Take(car);
            Assert.AreEqual(levels, lod.lodCount, "levels of the model");
            CollectionAssert.AreEqual(near, lod.GetLODs()[0].renderers, "the nearest level");
            Assert.IsEmpty(near.Where(r => !r.enabled).Select(r => r.name), "parts of the near model that are switched off");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void TrafficDrivesWithTheSimpleModel([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        var model = CarFactory.Prefab(id);
        if (!model) Assert.Ignore("no model yet");
        var go = Object.Instantiate(model);
        try
        {
            var car = go.GetComponent<CarController>(); car.Init();
            var lod = car.Rig.lod; int levels = lod.lodCount; var near = lod.GetLODs()[0].renderers.Where(r => r).ToArray();
            var c = new TrafficCar(car, car.Spec);
            c.ShowFullModel(false);
            Assert.AreEqual(levels - 1, lod.lodCount, "levels of the model in traffic");
            Assert.IsNotEmpty(near.Where(r => !r.enabled), "seats and clear windows cost nothing in traffic");
            c.ShowFullModel(true); c.ShowFullModel(false); c.ShowFullModel(true);
            Assert.AreEqual(levels, lod.lodCount); Assert.IsTrue(near.All(r => r.enabled), "all of it is back for the driver");
        }
        finally { Object.DestroyImmediate(go); }
    }
}
