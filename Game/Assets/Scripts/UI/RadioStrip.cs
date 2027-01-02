using System;
using UnityEngine;
using UnityEngine.UI;

/// The radio of the car on the driving screen: back, play, next and the name of the song, beside the button with the note. It comes out when he
/// touches the button or when another song begins, and goes away by itself. The music is his own: Songs. The whole list is on his phone.
public class RadioStrip : MonoBehaviour
{
    const float Width = 620f, High = 88f, Words = 290f;

    public Action ListPressed;                                   // the name was touched: show the whole list
    TapButton note, play;
    RectTransform strip, bar;
    Canvas canvas; GraphicRaycaster touch; CanvasGroup group;
    Text title, artist;
    float until, shown;                                          // the strip stays until then; 0 hidden, 1 there
    Song last; bool lastOn; int second = -1; Songs.Look look = (Songs.Look)255;

    /// at = middle of the note button, from the top left corner.
    public static RadioStrip Create(Transform parent, Vector2 at, float size)
    {
        var r = Ui.Fill(parent, "Radio").gameObject.AddComponent<RadioStrip>();
        r.note = Ui.Round(r.transform, "music", Ui.TopLeft, at, size, () => r.Press(), 0.5f);
        r.Build(new Vector2(at.x + size * 0.5f + 12f, at.y));
        return r;
    }

    void Build(Vector2 at)
    {
        canvas = Ui.Layer(transform, "Strip", true); touch = canvas.GetComponent<GraphicRaycaster>();       // its own layer: the line that runs does not redraw the whole screen
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        strip = Ui.Box(canvas.transform, "Body", Ui.TopLeft, at, new Vector2(Width, High), new Vector2(0, 0.5f));
        Ui.Pic(strip, "panel", Ui.GlassDark, true);
        Key("skip", 50, 62, 34, Songs.Back).icon.transform.localScale = new Vector3(-1, 1, 1);
        play = Key("play", 124, 76, 42, Songs.Toggle);
        Key("skip", 198, 62, 34, Songs.Next);
        var words = Ui.Box(strip, "Words", Ui.Left, new Vector2(248, 0), new Vector2(Width - 256, High), new Vector2(0, 0.5f)); Ui.Pic(words, "white", Color.clear, true);
        words.gameObject.AddComponent<TapButton>().Tapped = () => { until = 0f; ListPressed?.Invoke(); };
        title = Ui.Label(Ui.Box(words, "Title", Ui.Left, new Vector2(0, 17), new Vector2(Words, 40), new Vector2(0, 0.5f)), "", 33, Ui.White, TextAnchor.MiddleLeft, null, false);
        artist = Ui.Label(Ui.Box(words, "Artist", Ui.Left, new Vector2(0, -15), new Vector2(Words, 34), new Vector2(0, 0.5f)), "", 26, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text, false);
        Ui.Icon(Ui.Box(words, "Spot", Ui.Right, new Vector2(-36, 0), Vector2.zero), "play", Vector2.zero, 24, new Color(1, 1, 1, 0.45f));
        var line = Ui.Box(strip, "Line", Ui.Bottom, new Vector2(0, 7), new Vector2(Width - 40, 3)); Ui.Pic(line, "white", new Color(1, 1, 1, 0.16f));
        bar = Ui.Box(line, "Done", Ui.Left, Vector2.zero, new Vector2(Width - 40, 3), new Vector2(0, 0.5f)); Ui.Pic(bar, "white", Ui.Accent);
        Hide();
    }

    TapButton Key(string icon, float x, float size, float pic, Action act)
    {
        var rt = Ui.Box(strip, icon, Ui.Left, new Vector2(x, 2), new Vector2(size, High - 8));
        Ui.Pic(rt, "white", Color.clear, true);
        var b = rt.gameObject.AddComponent<TapButton>(); b.icon = Ui.Icon(rt, icon, Vector2.zero, pic, Ui.White); b.sound = null;
        b.Tapped = () => { Stay(7f); act(); };
        return b;
    }

    /// The button with the note: switches the radio on; when it plays, the strip comes out or goes away.
    void Press()
    {
        if (Game.PlayerCar.Alive() && !Game.PlayerCar.Ignition) { Toast.Say("Avval mashinani yoqing"); return; }      // no radio without the key
        if (!Songs.On) { Stay(7f); Songs.Toggle(); }
        else if (until > Time.unscaledTime) until = 0f;
        else Stay(7f);
    }

    void Stay(float seconds) => until = Mathf.Max(until, Time.unscaledTime + seconds);

    void OnDisable() { until = 0f; shown = 0f; Hide(); last = null; look = (Songs.Look)255; }

    void Hide() { if (!canvas) return; group.alpha = 0f; canvas.enabled = touch.enabled = false; }

    void Update()
    {
        bool on = Songs.On; var now = Songs.Now;
        if (now != last || on != lastOn || Songs.State != look)
        {
            if (on && now != last && last != null) Stay(4f);     // another song: say its name
            last = now; lastOn = on; look = Songs.State; second = -1;
            note.on = on; play.icon.sprite = Ui.Skin.Get(on ? "pause" : "play");
            string what = look == Songs.Look.Refused ? "Ruxsat berilmagan" : look == Songs.Look.Empty ? "Qo‘shiq topilmadi" : look == Songs.Look.Ready ? null : look == Songs.Look.Closed ? "Musiqa" : look == Songs.Look.Asking ? "Ruxsat kutilmoqda…" : "Qo‘shiqlar izlanmoqda…";
            Ui.Fit(title, what ?? now.title, Words);
            Ui.Fit(artist, what == null ? now.artist == "" ? "Noma’lum ijrochi" : now.artist : look == Songs.Look.Refused || look == Songs.Look.Empty ? "Batafsil: shu yerga bosing" : "Telefoningizdagi musiqa", Words);
        }
        float want = until > Time.unscaledTime ? 1f : 0f;
        if (shown != want)
        {
            shown = Mathf.MoveTowards(shown, want, Time.unscaledDeltaTime * 6f);
            group.alpha = shown; group.blocksRaycasts = want > 0f;
            bool any = shown > 0f; if (canvas.enabled != any) canvas.enabled = touch.enabled = any;
        }
        if (shown <= 0f) return;
        int s = (int)(Songs.Position * 2f); if (s == second) return;
        second = s; bar.localScale = new Vector3(now != null && now.seconds > 1f ? Mathf.Clamp01(Songs.Position / now.seconds) : 0f, 1f, 1f);
    }
}
