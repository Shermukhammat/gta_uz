using NUnit.Framework;
using UnityEngine;

/// Which car the button for doors, bonnet and boot is about.
public class CarDoorsTests
{
    static DriveBench Bench() { var b = new DriveBench("nexia2"); b.Place(Vector3.zero); CarRegistry.Add(b.car); return b; }
    static Vector3 Beside(DriveBench b, float away) => b.car.transform.TransformPoint(new Vector3(-b.spec.size.x * 0.5f - away, 0f, 0.4f));

    [Test] public void OnlyHisOwnCarOrTheOneHeDroveLast()
    {
        using (var b = Bench())
        {
            Assert.IsNull(CarDoors.Beside(Beside(b, 1f), null, 2.4f), "somebody else's car");
            Assert.AreSame(b.car, CarDoors.Beside(Beside(b, 1f), b.car, 2.4f), "he got out of it a moment ago");
            CarPapers.Of(b.car).mine = true; Assert.AreSame(b.car, CarDoors.Beside(Beside(b, 1f), null, 2.4f), "his own");
            Assert.IsNull(CarDoors.Beside(Beside(b, 3.2f), b.car, 2.4f), "too far to reach it");
            Assert.AreSame(b.car, CarDoors.Beside(b.car.transform.TransformPoint(new Vector3(0f, 0f, b.spec.size.z * 0.5f + 1f)), null, 2.4f), "in front of the bonnet");
            b.car.transform.rotation = Quaternion.Euler(0f, 0f, 170f); Assert.IsNull(CarDoors.Beside(Beside(b, -0.5f), null, 2.4f), "it lies on its roof");
        }
    }

    [Test] public void ACarWithoutPartsHasNothingToOpen()
    {
        using (var b = Bench())
        {
            b.car.Rig.pieces = new CarPiece[0]; Assert.IsFalse(CarDoors.Has(b.car, CarPart.Hood)); Assert.IsFalse(CarDoors.Set(b.car, CarPart.Hood, true)); Assert.IsFalse(CarDoors.Any(b.car)); Assert.AreEqual(0f, CarDoors.HowFar(b.car, CarPart.Boot));
            b.car.Rig.pieces = new[] { new CarPiece { part = CarPart.Boot } }; Assert.IsTrue(CarDoors.Has(b.car, CarPart.Boot)); Assert.IsFalse(CarDoors.Has(b.car, CarPart.DoorR));
            Assert.IsFalse(CarDoors.Has(null, CarPart.Boot)); Assert.IsFalse(CarDoors.Opened(null, CarPart.Boot)); CarDoors.SetAll(null, true);
        }
    }

    [Test] public void TheWordsAreUzbek() { Assert.AreEqual("Kapot", CarDoors.Name(CarPart.Hood)); Assert.AreEqual("Bagaj", CarDoors.Name(CarPart.Boot)); Assert.AreEqual("Eshik", CarDoors.Name(CarPart.DoorR)); }
}
