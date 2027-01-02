using System;
using UnityEngine;

/// What the town does for the player and what it costs: doctors, pharmacy, kiosks and the police station. ShopDoors shows the buttons, Downfall takes
/// the bill of a bad end. At the hospital and at the police who has less pays what is there, so nobody gets stuck.
public static class TownHelp
{
    /// From Lot on they belong to cars, their price stands in Garages, Chargers and Evacuator: ShopDoors.
    public enum What : byte { None, Shop, Healthy, Doctor, Medicine, Snack, NoFine, Surrender, Guns, Lot, Garage, Workshop, Pump, Plug, Unplug, Charged, Tow, Hangar, Race, Thieves, Jet }

    /// So'm: carried in after he went down; caught by the police, more for every star.
    public const int Revive = 1500000, Fine = 1000000, PerStar = 1500000;
    const int PerPoint = 6000, LeastCare = 50000, Medicine = 90000, Snack = 15000;
    const float MedicineHelps = 50f, SnackHelps = 20f, Whole = 99.5f;

    /// What this place has for the player as he is now. None = the door stays shut.
    public static What At(PoiType type, string name)
    {
        bool hurt = Health.Now < Whole;
        switch (type)
        {
            case PoiType.GunShop: case PoiType.CarDealer: return Wanted.Stars == 0 ? What.Shop : What.None;
            case PoiType.Hospital: return hurt ? What.Doctor : What.Healthy;
            case PoiType.Police: return Wanted.Stars > 0 ? What.Surrender : Arsenal.Held > 0 ? What.Guns : What.NoFine;
            case PoiType.Food: return hurt ? What.Snack : What.None;
            case PoiType.Shop: return !hurt ? What.None : name == "Dorixona" ? What.Medicine : name == "Kiosk" ? What.Snack : What.None;
            default: return What.None;
        }
    }

    public static long Cost(What w)
    {
        switch (w)
        {
            case What.Doctor: return Math.Min(Wallet.Money, Math.Max(LeastCare, (long)Mathf.Ceil((100f - Health.Now) * PerPoint / 10000f - 0.01f) * 10000));
            case What.Medicine: return Medicine;
            case What.Snack: return Snack;
            case What.Surrender: return Math.Min(Wallet.Money, Bill(true, Wanted.Stars, long.MaxValue) / 2);
            case What.Guns: return Arsenal.Ransom;
            default: return 0;
        }
    }

    /// On the button.
    public static string Words(What w)
    {
        switch (w)
        {
            case What.None: return null;
            case What.Doctor: return "Davolanish: " + Price(w);
            case What.Medicine: return "Dori olish: " + Price(w);
            case What.Snack: return "Somsa: " + Price(w);
            case What.Surrender: return "Taslim bo‘lish: " + Price(w);
            case What.Guns: return "Qurollarni qaytarib olish: " + Price(w);
            case What.Healthy: return "Shifoxona";
            case What.NoFine: return "Posbonlar";
            default: return "Do‘kon";
        }
    }

    static string Price(What w) { long c = Cost(w); return c > 0 ? Wallet.Som(c) : "bepul"; }

    /// After it was done.
    public static string Thanks(What w)
    {
        switch (w)
        {
            case What.Doctor: return "Davolandingiz. Sog‘ bo‘ling!";
            case What.Medicine: return "Dori yordam berdi";
            case What.Snack: return "Yoqimli ishtaha!";
            case What.Surrender: return "Jarima to‘landi, siz ozodsiz";
            case What.Guns: return "Qurollaringiz qaytarildi";
            case What.Healthy: return "Siz sog‘lomsiz";
            case What.NoFine: return "Sizda jarima yo‘q";
            default: return "";
        }
    }

    /// false = not enough money, nothing happened.
    public static bool Take(What w)
    {
        if (!Wallet.Pay(Cost(w), w == What.Doctor ? "Shifoxona" : w == What.Medicine ? "Dorixona" : w == What.Snack ? "Somsa" : w == What.Guns ? "Qurollar uchun jarima" : "Jarima")) return false;
        switch (w)
        {
            case What.Doctor: Health.Restore(); break;
            case What.Medicine: Health.Heal(MedicineHelps); break;
            case What.Snack: Health.Heal(SnackHelps); break;
            case What.Surrender: Wanted.Set(0); break;
            case What.Guns: Arsenal.Return(); break;
        }
        return true;
    }

    /// The bill of a bad end.
    public static long Bill(bool caught, int stars, long money) => Math.Min(caught ? Fine + (long)PerStar * stars : Revive, money);

    /// The line under the big word of the end scene.
    public static string BillWords(bool caught, long cost, bool armed)
    {
        if (cost <= 0) return caught ? "Pulingiz yo‘q: ogohlantirib qo‘yib yuborishdi" : "Pulingiz yo‘q: shifokorlar bepul davoladi";
        return (caught ? "Jarima: " : "Shifoxona: ") + Wallet.Som(cost) + (armed ? ". Qurollar politsiyada qoldi" : "");
    }

    /// Health that comes back by itself in dt seconds: soon up to one half, then slowly.
    public static float Recovers(float health, float dt) => (health < 50f ? 9f : 0.5f) * dt;
}
