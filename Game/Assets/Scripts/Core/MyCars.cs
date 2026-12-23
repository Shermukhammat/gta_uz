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
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Changed = null;
}
