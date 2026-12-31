using NUnit.Framework;
using UnityEngine;

/// What the repair shop asks and what a buyer pays.
public class CarWorthTests
{
    static readonly CarPart[] Parts = { CarPart.BumperF, CarPart.BumperR, CarPart.Hood, CarPart.Boot, CarPart.DoorL, CarPart.DoorR, CarPart.MirrorL, CarPart.MirrorR, CarPart.WindF, CarPart.WindB, CarPart.WindL, CarPart.WindR, CarPart.WindDR };
    const long Cobalt = 146100000;
    static DamageSheet Whole() => new DamageSheet { stress = new float[Parts.Length], bent = new float[4], dents = new Vector4[0], pushes = new Vector3[0] };
    static DamageSheet Hit(CarPart p, float stress) { var s = Whole(); s.stress[System.Array.IndexOf(Parts, p)] = stress; return s; }
    static DamageSheet Wreck()
    {
        var s = Whole(); s.health = 13f; s.engine = 0f; s.glass = ~0; s.bags = 15; s.wheels = 15; s.fold = 1f; s.dead = Vector4.one; s.crack = Vector4.one;
        for (int i = 0; i < Parts.Length; i++) s.stress[i] = 40f;
        s.dents = new Vector4[6]; s.pushes = new Vector3[6]; for (int i = 0; i < 6; i++) { s.dents[i].w = 0.8f; s.pushes[i] = Vector3.back * 0.4f; }
        return s;
    }

    [Test]
    public void AWholeCarCostsNothing()
    {
        Assert.AreEqual(0, CarWorth.Repair(Cobalt, Whole(), Parts)); Assert.AreEqual(0, CarWorth.Repair(Cobalt, null, Parts)); Assert.AreEqual(0, CarWorth.Repair(Cobalt, new DamageSheet(), Parts));
    }

    [Test]
    public void ABumperCostsAboutAPercentOfTheCar()
    {
        long gone = CarWorth.Repair(Cobalt, Hit(CarPart.BumperF, 20f), Parts), loose = CarWorth.Repair(Cobalt, Hit(CarPart.BumperF, 5f), Parts);
        Assert.That(gone / (double)Cobalt, Is.InRange(0.008, 0.02)); Assert.Less(loose, gone); Assert.Greater(loose, 0);
        Assert.Greater(CarWorth.Repair(508500000, Hit(CarPart.BumperF, 20f), Parts), gone, "a dear car has dear parts");
        Assert.AreEqual(0, gone % 10000, "a round sum");
    }

    [Test]
    public void AScratchCostsTheLeast()
    {
        var s = Whole(); s.health = 98f; s.dents = new[] { new Vector4(0.6f, 0.5f, 2f, 0.4f) }; s.pushes = new[] { new Vector3(0f, 0f, -0.015f) };
        long tico = CarWorth.Repair(15000000, s, Parts);
        Assert.AreEqual(CarWorth.Least, tico); Assert.Less(CarWorth.Repair(Cobalt, s, Parts), 700000);
    }

    [Test]
    public void EveryKindOfDamageCostsSomething()
    {
        long none = CarWorth.Repair(1000000000, Whole(), Parts); Assert.AreEqual(0, none);
        void More(string what, System.Action<DamageSheet> hurt) { var s = Whole(); hurt(s); Assert.Greater(CarWorth.Repair(1000000000, s, Parts), CarWorth.Least, what); }
        foreach (CarPart p in Parts) { var s = Hit(p, 30f); if (p >= CarPart.WindF) s.glass = 1 << (int)p; Assert.Greater(CarWorth.Repair(1000000000, s, Parts), CarWorth.Least, p.ToString()); }
        More("engine", s => s.engine = 50f); More("wheel", s => s.wheels = 1); More("bent wheel", s => s.bent[1] = 6f); More("airbag", s => s.bags = 1); More("curtain", s => s.bags = 4);
        More("lamp", s => s.dead = new Vector4(0f, 1f, 0f, 0f)); More("windscreen", s => s.crack = new Vector4(0f, 1f, 1f, 0.4f)); More("bonnet", s => s.fold = 0.5f); More("driver's window", s => s.glass = 1 << 5); More("body", s => s.health = 60f);
    }

    [Test]
    public void ThePageSaysWhatIsBroken()
    {
        Assert.AreEqual("", CarWorth.Faults(null, Parts)); Assert.AreEqual("", CarWorth.Faults(Whole(), Parts));
        Assert.AreEqual("old bamper", CarWorth.Faults(Hit(CarPart.BumperF, 5f), Parts));
        var s = Hit(CarPart.DoorL, 30f); s.stress[2] = 7f; Assert.AreEqual("kapot, chap eshik", CarWorth.Faults(s, Parts));
        s.wheels = 5; s.glass = 1 << (int)CarPart.WindL | 1 << (int)CarPart.WindR; Assert.AreEqual("g‘ildirak, kapot, chap eshik, yana 1 ta", CarWorth.Faults(s, Parts), "two side windows are one thing");
        s = Whole(); s.health = 80f; s.dents = new[] { new Vector4(0.6f, 0.5f, 2f, 0.4f) }; s.pushes = new[] { new Vector3(0f, 0f, -0.05f) };
        Assert.AreEqual("", CarWorth.Faults(s, Parts), "dents alone have no name");
        s.engine = 20f; s.bags = 1; s.bent[2] = 5f; s.dead = new Vector4(0f, 1f, 0f, 0f); s.crack = new Vector4(0f, 1f, 1f, 0.4f);
        Assert.AreEqual("dvigatel, g‘ildirak, airbag, yana 2 ta", CarWorth.Faults(s, Parts));
    }

    [Test]
    public void AWreckCostsAThirdOfTheCarAtMost()
    {
        double share = CarWorth.Repair(Cobalt, Wreck(), Parts) / (double)Cobalt;
        Assert.That(share, Is.InRange(0.22, 0.36));
    }

    [Test]
    public void AMechanicWhoComesIsDearer()
    {
        long shop = CarWorth.Repair(Cobalt, Hit(CarPart.Hood, 30f), Parts), home = CarWorth.Called(shop);
        Assert.Greater(home, shop); Assert.Less(home, shop * 3 / 2); Assert.AreEqual(0, home % 10000); Assert.AreEqual(0, CarWorth.Called(0));
    }

    [Test]
    public void BuyersPayLessForDamageAndForMissingPapers()
    {
        long good = CarWorth.Value(Cobalt, Whole(), Parts, false), hurt = CarWorth.Value(Cobalt, Hit(CarPart.Hood, 30f), Parts, false), wreck = CarWorth.Value(Cobalt, Wreck(), Parts, false), street = CarWorth.Value(Cobalt, Whole(), Parts, true);
        Assert.Less(good, Cobalt); Assert.Greater(good, Cobalt / 2); Assert.Less(hurt, good); Assert.Less(wreck, hurt); Assert.Greater(wreck, 0);
        Assert.Less(street, good / 2); Assert.Greater(street, 0); Assert.Greater(CarWorth.Value(Cobalt, Wreck(), Parts, true), 0);
        Assert.LessOrEqual(hurt + CarWorth.Repair(Cobalt, Hit(CarPart.Hood, 30f), Parts), good, "repairing before selling never loses by itself more than it costs");
        Assert.AreEqual(0, good % 10000);
    }
}
