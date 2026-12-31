using NUnit.Framework;
using UnityEngine;

/// What doctors, pharmacy, kiosks and the police station do for the player, and what he pays.
public class TownHelpTests
{
    long before;
    readonly WeaponSpec[] guns = new WeaponSpec[2];

    [SetUp]
    public void Begin()
    {
        before = Wallet.Money;
        guns[0] = ScriptableObject.CreateInstance<WeaponSpec>(); guns[0].id = "test_pistol"; guns[0].price = 900000; guns[0].magazine = 12;
        guns[1] = ScriptableObject.CreateInstance<WeaponSpec>(); guns[1].id = "test_rifle"; guns[1].price = 9000000; guns[1].magazine = 30;
        Arsenal.Load(guns);
        Wanted.Set(0); Health.Restore(); Rich(10000000);
    }

    [TearDown]
    public void End()
    {
        Rich(before); Wanted.Set(0); Health.Restore();
        foreach (var g in guns) { foreach (string k in new[] { "", ".held", ".mag", ".spare" }) PlayerPrefs.DeleteKey("gun." + g.id + k); Object.DestroyImmediate(g); }
        Arsenal.Load(null);
    }

    static void Rich(long som) { Wallet.Pay(Wallet.Money); Wallet.Add(som); }
    static void Be(float health) { Health.Restore(); Health.Hurt(100f - health); }

    [Test]
    public void DoctorsAskForWhatIsMissing()
    {
        Assert.AreEqual(TownHelp.What.Healthy, TownHelp.At(PoiType.Hospital, "Shifoxona"));
        Be(50f);
        var w = TownHelp.At(PoiType.Hospital, "Shifoxona");
        Assert.AreEqual(TownHelp.What.Doctor, w);
        long half = TownHelp.Cost(w); Be(10f); long bad = TownHelp.Cost(w);
        Assert.Greater(bad, half); Assert.Less(bad, TownHelp.Revive, "to come by himself is cheaper than to be carried in");
        Assert.AreEqual(0, half % 10000, "a round sum");
        Assert.IsTrue(TownHelp.Take(w));
        Assert.AreEqual(100f, Health.Now); Assert.AreEqual(10000000 - bad, Wallet.Money);
        Assert.AreEqual(TownHelp.What.Healthy, TownHelp.At(PoiType.Hospital, "Shifoxona"));
    }

    [Test]
    public void DoctorsAndPoliceTakeWhatIsThere()
    {
        Rich(20000); Be(30f);
        Assert.AreEqual(20000, TownHelp.Cost(TownHelp.What.Doctor));
        Assert.IsTrue(TownHelp.Take(TownHelp.What.Doctor)); Assert.AreEqual(0, Wallet.Money); Assert.AreEqual(100f, Health.Now);
        Be(30f); Assert.AreEqual(0, TownHelp.Cost(TownHelp.What.Doctor)); StringAssert.Contains("bepul", TownHelp.Words(TownHelp.What.Doctor));
        Assert.IsTrue(TownHelp.Take(TownHelp.What.Doctor)); Assert.AreEqual(100f, Health.Now);
        Wanted.Set(3); Assert.IsTrue(TownHelp.Take(TownHelp.What.Surrender)); Assert.AreEqual(0, Wanted.Stars);
        Assert.AreEqual(0, TownHelp.Bill(true, 5, 0)); Assert.AreEqual(7000, TownHelp.Bill(false, 0, 7000));
    }

    [Test]
    public void AKioskSellsSomsaToWhoIsHurt()
    {
        Assert.AreEqual(TownHelp.What.None, TownHelp.At(PoiType.Shop, "Kiosk")); Assert.AreEqual(TownHelp.What.None, TownHelp.At(PoiType.Food, "Non"));
        Be(40f);
        Assert.AreEqual(TownHelp.What.Snack, TownHelp.At(PoiType.Shop, "Kiosk")); Assert.AreEqual(TownHelp.What.Snack, TownHelp.At(PoiType.Food, "Non"));
        Assert.AreEqual(TownHelp.What.Medicine, TownHelp.At(PoiType.Shop, "Dorixona")); Assert.AreEqual(TownHelp.What.None, TownHelp.At(PoiType.Shop, "Supermarket"));
        Assert.IsTrue(TownHelp.Take(TownHelp.What.Snack)); float after = Health.Now; Assert.Greater(after, 50f); Assert.Less(after, 80f);
        Rich(100);
        Assert.IsFalse(TownHelp.Take(TownHelp.What.Snack), "no money, no somsa"); Assert.AreEqual(100, Wallet.Money); Assert.AreEqual(after, Health.Now);
        Assert.AreEqual(TownHelp.What.None, TownHelp.At(PoiType.BusStop, "Navoiy bekati"));
    }

    [Test]
    public void WhoComesByHimselfPaysHalfAndKeepsHisGuns([Values(1, 3, 5)] int stars)
    {
        Rich(50000000); Arsenal.Give(guns[0]);
        Assert.AreEqual(TownHelp.What.NoFine, TownHelp.At(PoiType.Police, "Posbonlar"));
        Wanted.Set(stars);
        Assert.AreEqual(TownHelp.What.Surrender, TownHelp.At(PoiType.Police, "Posbonlar"));
        long fine = TownHelp.Bill(true, stars, Wallet.Money);
        Assert.IsTrue(TownHelp.Take(TownHelp.What.Surrender));
        Assert.AreEqual(50000000 - fine / 2, Wallet.Money); Assert.AreEqual(0, Wanted.Stars); Assert.IsTrue(Arsenal.Owns(guns[0]));
    }

    [Test]
    public void TheFineGrowsWithTheStars()
    {
        long last = 0;
        for (int s = 0; s <= 5; s++) { long f = TownHelp.Bill(true, s, long.MaxValue); Assert.Greater(f, last); last = f; }
        Assert.That(last, Is.InRange(5000000L, 12000000L), "a few millions, not a fortune");
        Assert.That(TownHelp.Bill(false, 4, long.MaxValue), Is.InRange(1000000L, 3000000L), "stars do not matter to doctors");
    }

    [Test]
    public void ThePoliceSellTheGunsBack()
    {
        Arsenal.Give(guns[0]); Arsenal.Give(guns[1]);
        Arsenal.Confiscate();
        Assert.IsFalse(Arsenal.Any); Assert.AreEqual(2, Arsenal.Held);
        Assert.AreEqual(TownHelp.What.Guns, TownHelp.At(PoiType.Police, "Posbonlar"));
        Wanted.Set(1); Assert.AreEqual(TownHelp.What.Surrender, TownHelp.At(PoiType.Police, "Posbonlar"), "first the fine"); Wanted.Set(0);
        Assert.AreEqual(9900000 / 3, TownHelp.Cost(TownHelp.What.Guns));
        Rich(1000000);
        Assert.IsFalse(TownHelp.Take(TownHelp.What.Guns)); Assert.AreEqual(2, Arsenal.Held, "they stay until he can pay"); Assert.AreEqual(1000000, Wallet.Money);
        Rich(5000000);
        Assert.IsTrue(TownHelp.Take(TownHelp.What.Guns)); Assert.AreEqual(5000000 - 3300000, Wallet.Money);
        Assert.IsTrue(Arsenal.Owns(guns[0]) && Arsenal.Owns(guns[1])); Assert.AreEqual(0, Arsenal.Held);
        Assert.AreEqual(TownHelp.What.NoFine, TownHelp.At(PoiType.Police, "Posbonlar"));
    }

    [Test]
    public void AGunBoughtAgainIsNotLost()
    {
        Arsenal.Give(guns[0]); Arsenal.Give(guns[1]); Arsenal.Confiscate();
        Arsenal.Give(guns[0]);                                                              // did not want to wait
        Assert.AreEqual(1, Arsenal.Held); Assert.AreEqual(3000000, Arsenal.Ransom);
        Arsenal.Load(guns);                                                                 // the game was closed
        Assert.IsTrue(Arsenal.Owns(guns[0])); Assert.IsFalse(Arsenal.Owns(guns[1])); Assert.AreEqual(1, Arsenal.Held);
    }

    [Test]
    public void EveryDoorSaysWhatItDoes()
    {
        Be(50f); Wanted.Set(2);
        foreach (TownHelp.What w in System.Enum.GetValues(typeof(TownHelp.What)))
        {
            if (w == TownHelp.What.None) { Assert.IsNull(TownHelp.Words(w)); continue; }
            if (w == TownHelp.What.Shop || w == TownHelp.What.Repair || w == TownHelp.What.Whole || w == TownHelp.What.Lot || w == TownHelp.What.Garage) continue;      // ShopDoors has the words for these
            Assert.IsNotEmpty(TownHelp.Words(w), w.ToString()); Assert.IsNotEmpty(TownHelp.Thanks(w), w.ToString());
        }
        Assert.AreEqual("Shifoxona: 1 500 000 so‘m", TownHelp.BillWords(false, 1500000, false));
        Assert.AreEqual("Jarima: 4 000 000 so‘m. Qurollar politsiyada qoldi", TownHelp.BillWords(true, 4000000, true));
        StringAssert.Contains("bepul", TownHelp.BillWords(false, 0, false));
    }

    /// Half of the health comes back soon, the rest takes minutes: a doctor, a somsa or a night at home are quicker.
    [Test]
    public void HalfComesBackByItselfTheRestSlowly()
    {
        float h = 5f, t = 0f;
        while (h < 50f && t < 60f) { h += TownHelp.Recovers(h, 0.1f); t += 0.1f; }
        Assert.Less(t, 7f);
        while (h < 99.9f && t < 600f) { h += TownHelp.Recovers(h, 0.1f); t += 0.1f; }
        Assert.That(t, Is.InRange(60f, 240f));
    }
}
