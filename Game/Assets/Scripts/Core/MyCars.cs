using System;
using UnityEngine;

/// Which car types the player has bought. A bought car can be taken from the menu again and again.
/// Cars from the street are not bought: they are only kept when they stand in the garage (HomeGarage).
public static class MyCars
{
    public static event Action Changed;
    public static bool Has(CarSpec s) => s && (s.price <= 0 || PlayerPrefs.GetInt("own." + s.id, 0) == 1);
    public static void Give(CarSpec s) { PlayerPrefs.SetInt("own." + s.id, 1); PlayerPrefs.Save(); Changed?.Invoke(); }
    /// false = not enough money.
    public static bool Buy(CarSpec s)
    {
        if (Has(s)) return true;
        if (!Wallet.Pay(s.price)) return false;
        Give(s);
        return true;
    }

    /// Number plate of the player's own car of this type. A car that is not bought yet already shows the number it will get.
    public static string Plate(CarSpec s)
    {
        string n = PlayerPrefs.GetString("plate." + s.id, "");
        if (!Plates.Valid(n)) SetPlate(s, n = Plates.New());
        return n;
    }
    public static void SetPlate(CarSpec s, string number) { PlayerPrefs.SetString("plate." + s.id, number); PlayerPrefs.Save(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Changed = null;
}
