using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The player's own hangar: buying it, the jets in it, and that they are still there after the game was closed.
public class MyJetsTests
{
    long before; string cars, jets;

    [SetUp]
    public void Begin()
    {
        before = Wallet.Money;
        cars = PlayerPrefs.HasKey("cars") ? PlayerPrefs.GetString("cars") : null; jets = PlayerPrefs.HasKey("jets") ? PlayerPrefs.GetString("jets") : null;
        PlayerPrefs.DeleteKey("cars"); PlayerPrefs.DeleteKey("jets");
        MyCars.Forget(); MyJets.Forget(); MyJets.Load(); Rich(60000000000);
    }

    [TearDown]
    public void End()
    {
        MyCars.Forget(); MyJets.Forget();
        if (cars == null) PlayerPrefs.DeleteKey("cars"); else PlayerPrefs.SetString("cars", cars);
        if (jets == null) PlayerPrefs.DeleteKey("jets"); else PlayerPrefs.SetString("jets", jets);
        Rich(before); PlayerPrefs.Save();
    }

    static void Rich(long som) { Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(som, "sinov"); }
    static void Restart() { MyJets.Forget(); MyJets.Load(); }
    static void BuyHangar() { Assert.IsTrue(MyCars.BuyLot(Garages.Hangar)); }
    static OwnJet Buy(string id) { Assert.AreEqual(MyJets.Deal.Done, MyJets.Buy(id, out var o), id); return o; }

    [Test]
    public void TheHangarIsAGarageOutsideTheCity()
    {
        var h = Garages.Hangar;
        Assert.AreEqual(10000000000, h.price, "about 10 mlrd, as the player wished"); Assert.AreEqual(6, h.places);
        Assert.AreSame(Garages.All[Garages.All.Length - 1], h, "the last one: cars that are saved already keep the numbers of their places");
        Assert.AreEqual(13, h.first);
        Assert.IsFalse(MyJets.Open); int had = MyCars.Places; long money = Wallet.Money;
        BuyHangar();
        Assert.IsTrue(MyJets.Open); Assert.AreEqual(had + 6, MyCars.Places); Assert.AreEqual(money - h.price, Wallet.Money);
        Rich(h.price - 1); MyCars.Forget();
        Assert.IsFalse(MyCars.BuyLot(h)); Assert.IsFalse(MyJets.Open);
    }

    [Test]
    public void TheHangarComesWithOneJet()
    {
        Assert.IsNull(MyJets.Welcome(), "not his yet");
        BuyHangar();
        var o = MyJets.Welcome();
        Assert.IsNotNull(o); Assert.AreEqual("j10", o.jet); Assert.AreEqual(0, o.place); Assert.AreEqual(1, MyJets.All.Count);
        Assert.IsNull(MyJets.Welcome(), "only once"); Assert.AreEqual(1, MyJets.All.Count);
        Restart(); Assert.IsNull(MyJets.Welcome()); Assert.AreEqual(1, MyJets.All.Count);
        MyJets.Lose(MyJets.All[0]); Restart();
        Assert.IsNull(MyJets.Welcome(), "a lost one does not come back for nothing"); Assert.AreEqual(0, MyJets.All.Count);
    }

    [Test]
    public void EveryJetHasItsPlaceUntilTheHangarIsFull()
    {
        Assert.IsNull(MyJets.Keep("su57"), "he has no hangar");
        BuyHangar();
        for (int i = 0; i < MyJets.Places; i++) { Assert.IsFalse(MyJets.Full); var o = MyJets.Keep(i == 0 ? "su57" : "f22"); Assert.AreEqual(i, o.place); Assert.AreSame(o, MyJets.At(i)); }
        Assert.IsTrue(MyJets.Full); Assert.AreEqual(-1, MyJets.FreePlace());
        Assert.IsNull(MyJets.Keep("f35")); Assert.AreEqual(3, MyJets.All.Count);
        MyJets.Lose(MyJets.At(1));
        Assert.AreEqual(1, MyJets.FreePlace()); Assert.AreEqual(1, MyJets.Keep("f35").place);
    }

    [Test]
    public void AJetCostsMoneyAndNeedsAPlace()
    {
        Assert.AreEqual(MyJets.Deal.Full, MyJets.Buy("f22", out _), "no hangar, no place");
        BuyHangar(); long money = Wallet.Money; long price = MyJets.Of("f22").price;
        var o = Buy("f22");
        Assert.AreEqual(money - price, Wallet.Money); Assert.AreEqual("f22", o.jet); Assert.IsFalse(o.stolen);
        Rich(price - 1);
        Assert.AreEqual(MyJets.Deal.Poor, MyJets.Buy("f22", out var no)); Assert.IsNull(no); Assert.AreEqual(1, MyJets.All.Count); Assert.AreEqual(price - 1, Wallet.Money);
        Rich(60000000000); Buy("f35"); Buy("su57"); money = Wallet.Money;
        Assert.AreEqual(MyJets.Deal.Full, MyJets.Buy("j10", out _)); Assert.AreEqual(money, Wallet.Money);
    }

    [Test]
    public void SellingBringsLessThanItCostAndAStolenOneLittle()
    {
        BuyHangar();
        var bought = Buy("f22"); var stolen = MyJets.Keep("f22"); Assert.IsTrue(stolen.stolen);
        long price = MyJets.Of("f22").price;
        Assert.Less(MyJets.Worth(bought), price); Assert.Greater(MyJets.Worth(bought), price / 3);
        Assert.Less(MyJets.Worth(stolen), MyJets.Worth(bought) / 3); Assert.Greater(MyJets.Worth(stolen), 0);
        long money = Wallet.Money, got = MyJets.Sell(stolen);
        Assert.AreEqual(money + got, Wallet.Money); Assert.AreEqual(1, MyJets.All.Count); Assert.AreEqual(0, MyJets.Sell(stolen), "it is gone"); Assert.AreEqual(money + got, Wallet.Money);
        Restart(); Assert.AreEqual(1, MyJets.All.Count); Assert.IsFalse(MyJets.All[0].stolen);
    }

    [Test]
    public void AfterARestartTheyStandWhereTheyStood()
    {
        BuyHangar(); Buy("su57"); Buy("j10"); MyJets.Keep("f35");
        MyJets.Park(MyJets.At(0), 2);
        Assert.AreEqual("f35", MyJets.At(0).jet, "they change places"); Assert.AreEqual("su57", MyJets.At(2).jet);
        int key = MyJets.At(2).key;
        Restart();
        Assert.AreEqual(3, MyJets.All.Count); Assert.AreEqual("f35", MyJets.At(0).jet); Assert.IsTrue(MyJets.At(0).stolen); Assert.AreEqual("j10", MyJets.At(1).jet); Assert.AreEqual("su57", MyJets.At(2).jet); Assert.AreEqual(key, MyJets.At(2).key);
        MyJets.Lose(MyJets.At(1)); Assert.AreNotEqual(key, Buy("j10").key); Assert.AreEqual(1, MyJets.At(1).place);
    }

    [Test]
    public void ABadSaveIsAnEmptyHangar([Values("", "{}", "rubbish", "{\"jets\":[{\"jet\":\"gone\",\"place\":0}]}")] string text)
    {
        MyJets.Forget(); PlayerPrefs.SetString("jets", text); MyJets.Load();
        Assert.AreEqual(0, MyJets.All.Count);
    }

    [Test]
    public void TwoJetsNeverShareAPlace()
    {
        BuyHangar(); MyJets.Forget();
        PlayerPrefs.SetString("jets", "{\"jets\":[{\"key\":1,\"jet\":\"f22\",\"place\":1},{\"key\":2,\"jet\":\"j10\",\"place\":1},{\"key\":3,\"jet\":\"j10\",\"place\":9},{\"key\":4,\"jet\":\"j10\",\"place\":0}]}");
        MyJets.Load();
        Assert.AreEqual(3, MyJets.All.Count); var used = new HashSet<int>();
        foreach (var o in MyJets.All) { Assert.IsTrue(used.Add(o.place)); Assert.IsTrue(o.place >= 0 && o.place < MyJets.Places); }
        Assert.AreEqual("f22", MyJets.At(1).jet);
    }

    [Test]
    public void EveryChangeIsTold()
    {
        BuyHangar(); int n = 0; System.Action tick = () => n++;
        MyJets.Changed += tick;
        try { var o = Buy("j10"); Assert.AreEqual(1, n); MyJets.Park(o, 1); Assert.AreEqual(2, n); MyJets.Park(o, 1); Assert.AreEqual(2, n); MyJets.Sell(o); Assert.AreEqual(3, n); }
        finally { MyJets.Changed -= tick; }
    }

    [Test]
    public void EveryKindHasANameAndAPrice()
    {
        var ids = new HashSet<string>();
        foreach (var k in MyJets.Kinds) { Assert.IsTrue(ids.Add(k.id)); Assert.IsFalse(string.IsNullOrEmpty(k.name)); Assert.GreaterOrEqual(k.price, 1000000000); }
        Assert.IsNull(MyJets.Of("uzairways"));
    }
}
