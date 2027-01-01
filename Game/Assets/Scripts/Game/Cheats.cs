using UnityEngine;

/// Codes for the test versions of the game: Settings page, "Maxfiy kod". Big or small letters do not matter.
/// For the final game set Open to false: the row and the codes are gone.
public static class Cheats
{
    public const bool Open = true;
    const long Rich = 1000000000;            // 1 milliard so'm each time

    /// true = the code exists.
    public static bool Enter(string code)
    {
        if (!Open) return false;
        switch (code.Trim().ToLowerInvariant())
        {
            case "sardor":
                Wallet.Add(Rich, "Sovg‘a");
                PlayerPrefs.Save();
                Sfx.Play2D("cash");
                Toast.Say("+" + TaxiJob.Som(Rich) + "   Hisobda: " + TaxiJob.Som(Wallet.Money));
                return true;
        }
        Sfx.Play2D("ui_back");
        Toast.Say("Bunday kod yo‘q");
        return false;
    }
}
