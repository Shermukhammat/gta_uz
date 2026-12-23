using UnityEngine;

/// Hands the skin to the interface code before any screen is built, then switches the UI on.
[DefaultExecutionOrder(-900)]
public class UiBoot : MonoBehaviour
{
    public UiSkin skin;
    public GameObject wake;

    void Awake()
    {
        Ui.Skin = skin;
        if (wake) wake.SetActive(true);
    }
}
