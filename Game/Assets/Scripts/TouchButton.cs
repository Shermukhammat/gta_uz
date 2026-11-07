using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// A hold-to-press on-screen button. Several can be held at once (multitouch),
/// and a finger sliding off does not release it (better for driving).
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public bool IsPressed { get; private set; }
    public bool tintOnPress = true;   // HudStyle turns this off and animates the button itself

    int pointers;
    Image img;
    Color idle;

    void Awake()
    {
        img = GetComponent<Image>();
        if (img) idle = img.color;
    }

    public void OnPointerDown(PointerEventData e) { pointers++; Set(true); }

    public void OnPointerUp(PointerEventData e)
    {
        pointers = Mathf.Max(0, pointers - 1);
        if (pointers == 0) Set(false);
    }

    void OnDisable() { pointers = 0; Set(false); }

    void Set(bool v)
    {
        IsPressed = v;
        if (img && tintOnPress) img.color = v ? new Color(idle.r, idle.g, idle.b, Mathf.Min(1f, idle.a + 0.35f)) : idle;
    }
}
