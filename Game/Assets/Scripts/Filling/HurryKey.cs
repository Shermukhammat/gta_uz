using System;
using UnityEngine;

/// The button "TEZROQ" of a scene one only watches: the rest of it happens in the dark.
public class HurryKey
{
    GameObject canvas;

    public void Show(Transform owner, bool on, Action pressed)
    {
        if (!canvas)
        {
            if (!on) return;
            var c = Ui.RootCanvas("FillCanvas", 11); canvas = c.gameObject; canvas.transform.SetParent(owner, false);
            Ui.Slant(c.transform, "TEZROQ", Ui.BottomRight, new Vector2(-70f, 100f), new Vector2(340f, 108f), pressed, false, "next", 48);
        }
        if (canvas.activeSelf != on) canvas.SetActive(on);
    }
}
