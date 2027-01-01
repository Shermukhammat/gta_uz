using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The cars of the player: buying, places in the garages, selling, losing, and that all of it is still there after the game was closed.
public class MyCarsTests
{
    static readonly string[] Kinds = { "nexia2", "spark", "cobalt", "zeekr", "tico", "damas" };
    static readonly int[] Prices = { 62900000, 81700000, 146100000, 508500000, 15000000, 78150000 };
    CarCatalog shop; long before;
    readonly Dictionary<string, object> saved = new Dictionary<string, object>();
    CarSpec Kind(string id) => shop.Find(id);

    static IEnumerable<string> TextKeys() { yield return "cars"; yield return "garage"; yield return "car"; foreach (string k in Kinds) yield return "plate." + k; }
    static IEnumerable<string> NumberKeys() { foreach (string k in Kinds) { yield return "own." + k; yield return "paint_" + k; } }

    [SetUp]
    public void Begin()
    {
        saved.Clear(); before = Wallet.Money;
        foreach (string k in TextKeys()) { if (PlayerPrefs.HasKey(k)) saved[k] = PlayerPrefs.GetString(k); PlayerPrefs.DeleteKey(k); }
        foreach (string k in NumberKeys()) { if (PlayerPrefs.HasKey(k)) saved[k] = PlayerPrefs.GetInt(k); PlayerPrefs.DeleteKey(k); }
        shop = ScriptableObject.CreateInstance<CarCatalog>(); shop.cars = new CarSpec[Kinds.Length];
        for (int i = 0; i < Kinds.Length; i++)
        {
            var s = shop.cars[i] = ScriptableObject.CreateInstance<CarSpec>();
            s.id = s.displayName = Kinds[i]; s.price = Prices[i]; s.paints = new[] { Color.white, Color.red, Color.blue };
            s.prefab = new GameObject(Kinds[i]);
        }
        MyCars.Forget(); Rich(2000000000); MyCars.Load(shop);
    }

    [TearDown]
    public void End()
    {
        foreach (var s in shop.cars) { Object.DestroyImmediate(s.prefab); Object.DestroyImmediate(s); }
        Object.DestroyImmediate(shop);
        MyCars.Forget();
        foreach (string k in TextKeys()) PlayerPrefs.DeleteKey(k);
        foreach (string k in NumberKeys()) PlayerPrefs.DeleteKey(k);
        foreach (var p in saved) if (p.Value is int n) PlayerPrefs.SetInt(p.Key, n); else PlayerPrefs.SetString(p.Key, (string)p.Value);
        Rich(before); PlayerPrefs.Save();
    }

    static void Rich(long som) { Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(som, "sinov"); }
    /// The game is closed and started again.
    void Restart() { MyCars.Forget(); MyCars.Load(shop); }

    OwnCar Buy(string id, string plate = null)
    {
        Assert.AreEqual(MyCars.Deal.Done, MyCars.Buy(Kind(id), Color.red, plate ?? Plates.New(), out var o), id);
        return o;
    }

    [Test]
    public void WhoStartsHasOneCarForNothing()
    {
        Assert.AreEqual(1, MyCars.All.Count);
        var o = MyCars.All[0];
        Assert.AreEqual("nexia2", o.car); Assert.IsTrue(o.gift); Assert.AreEqual(0, o.place); Assert.IsTrue(Plates.Valid(o.plate));
        Assert.AreSame(o, MyCars.Now); Assert.AreEqual(3, MyCars.Places); Assert.IsFalse(MyCars.Full);
        Assert.IsTrue(MyCars.Has(Kind("nexia2"))); Assert.IsFalse(MyCars.Has(Kind("spark")));
    }

    [Test]
    public void ABoughtCarStandsInTheGarageAlsoAfterARestart()
    {
        var o = Buy("spark", "01A777AA");
        Assert.AreEqual(2000000000 - 81700000, Wallet.Money);
        Assert.AreEqual(1, o.place); Assert.IsFalse(o.stolen); Assert.IsFalse(o.gift);
        MyCars.Now = o;
        Restart();
        Assert.AreEqual(2, MyCars.All.Count);
        var again = MyCars.All[1];
        Assert.AreEqual("spark", again.car); Assert.AreEqual("01A777AA", again.plate); Assert.AreEqual(1, again.place);
        Assert.AreEqual(Color.red, again.paint); Assert.AreSame(again, MyCars.Now); Assert.AreEqual(o.key, again.key);
    }

    [Test]
    public void WithoutMoneyNothingHappens()
    {
        Rich(81699999);
        Assert.AreEqual(MyCars.Deal.Poor, MyCars.Buy(Kind("spark"), Color.red, Plates.New(), out var o));
        Assert.IsTrue(o == null); Assert.AreEqual(1, MyCars.All.Count); Assert.AreEqual(81699999, Wallet.Money);
    }

    [Test]
    public void AFullGarageTakesNoMoreCars()
    {
        Buy("spark"); Buy("cobalt");
        Assert.IsTrue(MyCars.Full); long money = Wallet.Money;
        Assert.AreEqual(MyCars.Deal.Full, MyCars.Buy(Kind("tico"), Color.red, Plates.New(), out _));
        Assert.AreEqual(money, Wallet.Money, "nothing was paid"); Assert.AreEqual(3, MyCars.All.Count);
        Assert.IsTrue(MyCars.Keep("tico", Plates.New(), Color.red, null, -1) == null, "nor one from the street");

        var lot = Garages.All[1];
        Assert.IsTrue(MyCars.BuyLot(lot)); Assert.AreEqual(money - lot.price, Wallet.Money); Assert.AreEqual(3 + lot.places, MyCars.Places);
        Assert.AreEqual(lot.first, Buy("tico").place);
        Assert.IsTrue(MyCars.BuyLot(lot), "it is his already"); Assert.AreEqual(money - lot.price - 15000000, Wallet.Money, "and is not paid twice");
        Restart();
        Assert.IsTrue(MyCars.Owns(lot)); Assert.AreEqual(4, MyCars.All.Count);
    }

    [Test]
    public void ALotNeedsMoney()
    {
        Rich(Garages.All[1].price - 1);
        Assert.IsFalse(MyCars.BuyLot(Garages.All[1])); Assert.IsFalse(MyCars.Owns(Garages.All[1])); Assert.AreEqual(3, MyCars.Places);
    }

    [Test]
    public void SellingGivesBackLessThanTheCarCost()
    {
        var o = Buy("cobalt", "01A777AA"); long had = Wallet.Money;
        long got = MyCars.Sell(o);
        Assert.AreEqual(had + got, Wallet.Money); Assert.Less(got, 146100000); Assert.Greater(got, 146100000 / 2);
        Assert.AreEqual(1, MyCars.All.Count); Assert.IsFalse(MyCars.Has(Kind("cobalt")));
        Assert.IsFalse(Plates.Taken("01A777AA"), "somebody else may have the number now");
        Restart(); Assert.AreEqual(1, MyCars.All.Count);
        Assert.AreEqual(1, Buy("spark").place, "its place is free");
    }

    [Test]
    public void TheChosenCarIsSoldAndAnotherOneIsChosen()
    {
        var o = Buy("cobalt"); MyCars.Now = o; MyCars.Sell(o);
        Assert.AreEqual("nexia2", MyCars.Now.car);
    }

    [Test]
    public void TheGiftBringsNoMoney()
    {
        long had = Wallet.Money;
        Assert.IsFalse(MyCars.CanSell(MyCars.All[0]), "his only car is this gift");
        Buy("spark"); had = Wallet.Money;
        Assert.IsTrue(MyCars.CanSell(MyCars.All[0]));
        Assert.AreEqual(0, MyCars.Sell(MyCars.All[0])); Assert.AreEqual(had, Wallet.Money);
        Assert.AreEqual(1, MyCars.All.Count); Assert.AreEqual("spark", MyCars.All[0].car);
        MyCars.Sell(MyCars.All[0]);
        Assert.AreEqual(1, MyCars.All.Count, "nobody is left without a car"); Assert.AreEqual("nexia2", MyCars.All[0].car);
    }

    [Test]
    public void ABurntCarIsGoneTheGiftComesBackAsNew()
    {
        var o = Buy("spark"); var gift = MyCars.All[0]; string number = gift.plate;
        gift.damage = new DamageSheet { health = 20f, engine = 5f };
        Assert.IsFalse(MyCars.Burn(o)); Assert.AreEqual(1, MyCars.All.Count);
        Assert.IsTrue(MyCars.Burn(gift)); Assert.AreEqual(1, MyCars.All.Count);
        Assert.IsTrue(MyCars.All[0].damage.Clean); Assert.AreEqual(number, MyCars.All[0].plate); Assert.AreEqual(0, MyCars.All[0].place);
    }

    [Test]
    public void FuelIsStillThereAfterARestart()
    {
        var o = Buy("cobalt"); Assert.AreEqual(1f, Fuels.Level(MyCars.Spec(o), o.fuel), "a new car is full");
        o.fuel.petrol = 31.5f; o.fuel.kit = (int)Fuel.Methane; o.fuel.gas = 4f; o.fuel.onPetrol = true;
        MyCars.Store(); Restart();
        var f = MyCars.All[1].fuel; Assert.AreEqual(31.5f, f.petrol, 1e-4f); Assert.AreEqual((int)Fuel.Methane, f.kit); Assert.AreEqual(4f, f.gas, 1e-4f); Assert.IsTrue(f.onPetrol);
        Assert.AreEqual(0f, MyCars.All[0].fuel.petrol, "the other car is still full");
        MyCars.All[0].fuel.petrol = 50f; MyCars.Burn(MyCars.All[0]); Assert.AreEqual(0f, MyCars.All[0].fuel.petrol, "the new one is full");
        var gas = new FuelSheet { petrol = 20f, kit = (int)Fuel.Propane, gas = 7f };
        var kept = MyCars.Keep("damas", "01B555BB", Color.blue, null, 2, gas); Assert.AreSame(gas, kept.fuel, "a car from the street keeps what is in it");
        Restart(); Assert.AreEqual(20f, MyCars.All[2].fuel.petrol, 1e-4f); Assert.AreEqual((int)Fuel.Propane, MyCars.All[2].fuel.kit);
    }

    [Test]
    public void DamageIsStillThereAfterARestart()
    {
        var o = Buy("zeekr");
        o.damage = new DamageSheet
        {
            health = 61.5f, engine = 72f, pull = -3f, fold = 0.4f, stress = new[] { 0f, 12f, 3.25f }, glass = 1 << 5, bags = 3, wheels = 4, bent = new[] { 0f, 2f, 0f, -7f },
            dead = new Vector4(1f, 0f, 0f, 0f), crack = new Vector4(0.1f, 0.2f, 0.3f, 0.5f),
            dents = new[] { new Vector4(0.7f, 0.5f, 2.1f, 0.6f) }, pushes = new[] { new Vector3(0f, 0f, -0.21f) }
        };
        MyCars.Store(); Restart();
        var d = MyCars.All[1].damage;
        Assert.AreEqual(61.5f, d.health, 1e-4f); Assert.AreEqual(72f, d.engine, 1e-4f); Assert.AreEqual(-3f, d.pull, 1e-4f); Assert.AreEqual(12f, d.stress[1], 1e-4f);
        Assert.AreEqual(1 << 5, d.glass); Assert.AreEqual(3, d.bags); Assert.AreEqual(4, d.wheels); Assert.AreEqual(-7f, d.bent[3], 1e-4f);
        Assert.AreEqual(0.5f, d.crack.w, 1e-4f); Assert.AreEqual(1, d.dents.Length); Assert.AreEqual(-0.21f, d.pushes[0].z, 1e-4f);
        Assert.IsTrue(MyCars.All[0].damage.Clean, "the other car is still whole");
    }

    [Test]
    public void OldSavesMoveOver()
    {
        MyCars.Forget(); PlayerPrefs.DeleteKey("cars");
        PlayerPrefs.SetInt("own.spark", 1); PlayerPrefs.SetInt("own.zeekr", 1); PlayerPrefs.SetString("plate.spark", "01A111AA"); PlayerPrefs.SetInt("paint_spark", 2);
        PlayerPrefs.SetString("plate.nexia2", "01A222AA"); PlayerPrefs.SetString("car", "spark");
        PlayerPrefs.SetString("garage", "{\"slots\":[{\"car\":\"cobalt\",\"plate\":\"01A333AA\",\"paint\":{\"r\":0.5,\"g\":0,\"b\":0,\"a\":1},\"manual\":false},{\"car\":\"spark\",\"plate\":\"01A111AA\",\"paint\":{\"r\":0,\"g\":0,\"b\":1,\"a\":1},\"manual\":false},{\"car\":\"\",\"plate\":\"\"}]}");
        MyCars.Load(shop);
        Assert.AreEqual(4, MyCars.All.Count);
        OwnCar Of(string id) { foreach (var o in MyCars.All) if (o.car == id) return o; return null; }
        Assert.IsTrue(Of("nexia2").gift); Assert.AreEqual("01A222AA", Of("nexia2").plate);
        Assert.AreEqual("01A111AA", Of("spark").plate); Assert.AreEqual(Color.blue, Of("spark").paint); Assert.AreEqual(1, Of("spark").place); Assert.IsFalse(Of("spark").stolen);
        Assert.IsTrue(Of("cobalt").stolen); Assert.AreEqual(0, Of("cobalt").place); Assert.AreEqual(0.5f, Of("cobalt").paint.r, 1e-4f);
        Assert.AreSame(Of("spark"), MyCars.Now);
        var places = new HashSet<int>(); foreach (var o in MyCars.All) if (o.place >= 0) Assert.IsTrue(places.Add(o.place), "two cars in one place");
        Assert.AreEqual(3, places.Count); Assert.IsTrue(MyCars.Full);
        Assert.AreEqual(MyCars.Deal.Full, MyCars.Buy(Kind("tico"), Color.red, Plates.New(), out _));
    }

    [Test]
    public void WhoHasMoreCarsThanPlacesKeepsThemAll()
    {
        MyCars.Forget(); PlayerPrefs.DeleteKey("cars");
        foreach (string k in Kinds) PlayerPrefs.SetInt("own." + k, 1);
        MyCars.Load(shop);
        Assert.AreEqual(6, MyCars.All.Count); Assert.IsTrue(MyCars.Full);
        int waiting = 0; foreach (var o in MyCars.All) if (o.place < 0) waiting++;
        Assert.AreEqual(3, waiting);
        MyCars.Sell(MyCars.At(1));
        waiting = 0; foreach (var o in MyCars.All) if (o.place < 0) waiting++;
        Assert.AreEqual(2, waiting, "one of them got the free place"); Assert.IsFalse(MyCars.At(1) == null); Assert.IsTrue(MyCars.Full);
    }

    [Test]
    public void AStreetCarIsKeptAndHasNoPapers()
    {
        var hurt = new DamageSheet { health = 80f, engine = 90f };
        var o = MyCars.Keep("damas", "01B555BB", Color.blue, hurt, 2);
        Assert.IsTrue(o.stolen); Assert.AreEqual(2, o.place); Assert.AreEqual(80f, o.damage.health, 1e-4f);
        Restart(); Assert.IsTrue(MyCars.All[1].stolen); Assert.AreEqual("01B555BB", MyCars.All[1].plate);
        var bought = Buy("damas");
        Assert.Less(MyCars.Worth(MyCars.All[1]), MyCars.Worth(bought) / 2, "without papers it is only good for parts");
    }

    [Test]
    public void TwoCarsSwapPlaces()
    {
        var a = MyCars.All[0]; var b = Buy("spark");
        MyCars.Park(a, 1);
        Assert.AreEqual(1, a.place); Assert.AreEqual(0, b.place);
        MyCars.Park(a, 2); Assert.AreEqual(2, a.place); Assert.AreEqual(0, b.place);
        Assert.IsTrue(MyCars.At(1) == null); Assert.AreEqual(1, MyCars.FreePlace());
        MyCars.Park(a, 5); Assert.AreEqual(2, a.place, "a place he has not bought");
    }

    [Test]
    public void NumbersStayWithTheirCars()
    {
        var o = Buy("spark", "01A777AA");
        Assert.IsTrue(Plates.Taken("01A777AA")); Plates.Free("01A777AA");
        Assert.IsTrue(Plates.Taken("01A777AA"), "also while the car is not in the world");
        for (int i = 0; i < 300; i++) Assert.AreNotEqual("01A777AA", Plates.New());
        Assert.IsTrue(MyCars.SetPlate(o, "01A888AA")); Assert.IsFalse(Plates.Taken("01A777AA")); Assert.IsTrue(Plates.Taken("01A888AA"));
        Assert.IsFalse(MyCars.SetPlate(MyCars.All[0], "01A888AA"), "this one has it");
        Restart(); Assert.AreEqual("01A888AA", MyCars.All[1].plate); Assert.IsTrue(Plates.Taken("01A888AA"));
    }

    [Test]
    public void ABadSaveGivesAtLeastTheFirstCar([Values("", "{}", "{\"cars\":[]}", "{\"cars\":[{\"car\":\"gone\",\"plate\":\"\"}]}", "rubbish")] string text)
    {
        MyCars.Forget(); PlayerPrefs.SetString("cars", text); MyCars.Load(shop);
        Assert.AreEqual(1, MyCars.All.Count); Assert.AreEqual("nexia2", MyCars.All[0].car); Assert.IsTrue(MyCars.All[0].damage.Clean); Assert.AreEqual(0, MyCars.All[0].place);
        Assert.AreSame(MyCars.All[0], MyCars.Now);
    }

    [Test]
    public void EveryPlaceBelongsToOneLot()
    {
        int n = 0;
        foreach (var l in Garages.All) { Assert.AreEqual(n, l.first, l.name); for (int i = 0; i < l.places; i++) Assert.AreSame(l, Garages.Of(n + i)); n += l.places; Assert.IsTrue(l.places > 0 && (l.price > 0 || l == Garages.All[0])); }
        Assert.AreEqual(n, Garages.Places); Assert.IsTrue(Garages.Of(-1) == null && Garages.Of(n) == null);
    }
}
