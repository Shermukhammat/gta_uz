using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The part of the screen for guns, health and police: fire and aim buttons, the gun with its rounds, crosshair,
/// health under the radar, wanted stars. Everything hides itself when it is not needed.
public class CombatHud : MonoBehaviour
{
    const float FireSize = 208f;

    ChaseCamera view;
    RectTransform gunBox, aimMark, health, healthFill, arrest, arrestFill;
    readonly RectTransform[] ticks = new RectTransform[4];
    readonly Image[] aimPics = new Image[5];
    readonly Image[] cross = new Image[4];
    readonly Image[] stars = new Image[5];
    GameObject fire, aim, reload, kick, starRow;
    Image fireIcon;
    TapButton aimButton;
    Image gunPic, healthPic, hurt;
    Text ammo;
    int shownMag = -1, shownSpare = -1;
    float hurtShown, lastHealth = 100f, starPop;
    Sprite full, empty;

    /// Set by the HUD: the jump button makes room for the fire button.
    public Action<bool> Armed;
    bool armed;

    public static CombatHud Create(Transform info, Transform walk, Transform canvas, ChaseCamera view)
    {
        var h = info.gameObject.AddComponent<CombatHud>();
        h.view = view;
        h.Build(info, walk, canvas);
        return h;
    }

    void Build(Transform info, Transform walk, Transform canvas)
    {
        full = Ui.Skin.Get("wanted"); empty = Ui.Skin.Get("wanted_line");

        // on foot, right hand
        var f = Ui.Round(walk, "fire", Ui.BottomRight, new Vector2(-196, 214), FireSize, null, 0.58f);
        f.sound = null; fire = f.gameObject; fireIcon = f.icon;
        var touch = fire.AddComponent<FireTouch>(); touch.view = view;
        aimButton = Ui.Round(walk, "aim", Ui.BottomRight, new Vector2(-420, 150), 150, () => GameInput.Touch.aim = !GameInput.Touch.aim, 0.62f);
        aim = aimButton.gameObject;
        reload = Ui.Round(walk, "reload", Ui.BottomRight, new Vector2(-398, 318), 118, () => GameInput.Touch.reload = true, 0.62f).gameObject;

        kick = Ui.Round(walk, "kick", Ui.BottomRight, new Vector2(-420, 150), 150, () => GameInput.Touch.kick = true, 0.62f).gameObject;

        gunBox = Ui.Box(walk, "Gun", Ui.TopRight, new Vector2(-168, -84), new Vector2(330, 112), new Vector2(1, 0.5f));
        Ui.Pic(gunBox, "panel", new Color(0.02f, 0.035f, 0.05f, 0.50f), true);
        var tap = gunBox.gameObject.AddComponent<TapButton>();
        tap.Tapped = () => GameInput.Touch.nextWeapon = true;
        gunPic = Ui.Pic(Ui.Box(gunBox, "Icon", Ui.Left, new Vector2(20, 0), new Vector2(180, 78), new Vector2(0, 0.5f)), "gun_none", Ui.White);
        gunPic.preserveAspect = true;
        ammo = Ui.Label(Ui.Box(gunBox, "Ammo", Ui.Right, new Vector2(-22, 0), new Vector2(120, 100), new Vector2(1, 0.5f)), "", 40, Ui.White, TextAnchor.MiddleRight, Ui.Skin.title);

        // crosshair: four ticks that open with the spread, a dot, and four short marks when a bullet hits somebody
        aimMark = Ui.Box(canvas, "Crosshair", Ui.Center, Vector2.zero, new Vector2(10, 10));
        for (int i = 0; i < 4; i++)
        {
            ticks[i] = Ui.Box(aimMark, "Tick", Ui.Center, Vector2.zero, i % 2 == 0 ? new Vector2(4, 20) : new Vector2(20, 4));
            aimPics[i] = Ui.Pic(ticks[i], "white", Ui.White);
            var x = Ui.Box(aimMark, "Hit", Ui.Center, Quaternion.Euler(0, 0, 45 + 90 * i) * new Vector2(0, 26), new Vector2(5, 20));
            x.localRotation = Quaternion.Euler(0, 0, 45 + 90 * i);
            cross[i] = Ui.Pic(x, "white", Color.clear);
        }
        aimPics[4] = Ui.Pic(Ui.Box(aimMark, "Dot", Ui.Center, Vector2.zero, new Vector2(7, 7)), "disc", Ui.White);

        // under the radar
        health = Ui.Box(info, "Health", Ui.TopLeft, new Vector2(172, -340), new Vector2(244, 16));
        Ui.Pic(health, "chip", new Color(0, 0, 0, 0.50f));
        healthFill = Ui.Box(health, "Fill", Ui.Left, new Vector2(3, 0), new Vector2(238, 10), new Vector2(0, 0.5f));
        healthPic = Ui.Pic(healthFill, "white", Color.white);

        // stars in the middle of the upper edge
        var row = Ui.Box(info, "Stars", Ui.Top, new Vector2(0, -52), new Vector2(320, 60)); starRow = row.gameObject;
        for (int i = 0; i < 5; i++) stars[i] = Ui.Pic(Ui.Box(row, "Star", Ui.Center, new Vector2((i - 2) * 62, 0), new Vector2(54, 54)), "wanted_line", Ui.White);
        arrest = Ui.Box(info, "Arrest", Ui.Top, new Vector2(0, -122), new Vector2(420, 60));
        Ui.Pic(arrest, "panel", Ui.GlassDark);
        Ui.Label(Ui.Fill(arrest, "Text", 0, 0, 0, 12), "Qo‘lga tushyapsiz, qoching!", 30, Ui.White);
        arrestFill = Ui.Box(arrest, "Fill", Ui.BottomLeft, new Vector2(20, 8), new Vector2(380, 6), new Vector2(0, 0));
        Ui.Pic(arrestFill, "white", Ui.Red);

        hurt = Ui.Pic(Ui.Fill(canvas, "Hurt"), "vignette", new Color(0.85f, 0.06f, 0.02f, 0f));
        hurt.type = Image.Type.Simple;

        Arsenal.Changed += ShowGun; Wanted.Changed += ShowStars; Health.Changed += ShowHealth; Game.ModeChanged += OnMode;
        ShowGun(); ShowStars(); ShowHealth();
    }

    void OnDestroy() { Arsenal.Changed -= ShowGun; Wanted.Changed -= ShowStars; Health.Changed -= ShowHealth; Game.ModeChanged -= OnMode; }

    void OnMode(PlayerMode m) => GameInput.Touch.aim = GameInput.Touch.fire = false;

    void ShowGun()
    {
        var w = Arsenal.Now;
        gunBox.gameObject.SetActive(Arsenal.Any);
        aim.SetActive(w); kick.SetActive(!w); fireIcon.sprite = Ui.Skin.Get(w ? "fire" : "gun_none"); reload.SetActive(Arsenal.CanReload);
        if (!w) GameInput.Touch.aim = false;
        gunPic.sprite = w && w.icon ? w.icon : Ui.Skin.Get(w ? "gun_" + w.id : "gun_none");
        if (w && (shownMag != Arsenal.Mag || shownSpare != Arsenal.Spare))
        {
            shownMag = Arsenal.Mag; shownSpare = Arsenal.Spare;
            ammo.text = shownMag + "\n<size=30><color=#FFFFFF99>" + shownSpare + "</color></size>";
            ammo.color = shownMag == 0 ? Ui.Red : Ui.White;
        }
        if (!w) { ammo.text = ""; shownMag = -1; }
        if (!armed) { armed = true; Armed?.Invoke(true); }          // fist or gun: the corner always belongs to this button
    }

    void ShowStars()
    {
        int n = Wanted.Stars;
        starRow.SetActive(n > 0);
        for (int i = 0; i < 5; i++) stars[i].sprite = i < n ? full : empty;
        starPop = 1f;
    }

    void ShowHealth()
    {
        float h = Health.Now;
        if (h < lastHealth) hurtShown = Mathf.Clamp01(hurtShown + (lastHealth - h) * 0.02f + 0.15f);
        lastHealth = h;
        healthFill.localScale = new Vector3(Mathf.Clamp01(h / 100f), 1f, 1f);
        healthPic.color = h < 30f ? Ui.Red : Ui.White;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        health.gameObject.SetActive(Health.Now < 99.5f || Wanted.Stars > 0);

        // stars blink while the police search, and jump a little when one is added
        if (Wanted.Stars > 0)
        {
            starPop = Mathf.MoveTowards(starPop, 0f, dt * 3f);
            float a = Wanted.Seen ? 1f : 0.35f + 0.5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            for (int i = 0; i < 5; i++) stars[i].color = i < Wanted.Stars ? new Color(1f, 1f, 1f, a) : new Color(1f, 1f, 1f, 0.35f);
            starRow.transform.localScale = Vector3.one * (1f + 0.25f * starPop);
        }
        bool held = Arrest.Progress > 0.02f;
        if (arrest.gameObject.activeSelf != held) arrest.gameObject.SetActive(held);
        if (held) arrestFill.localScale = new Vector3(Arrest.Progress, 1f, 1f);

        hurtShown = Mathf.MoveTowards(hurtShown, Health.Now < 25f && !Health.Down ? 0.35f : 0f, dt * 0.9f);
        if (Mathf.Abs(hurt.color.a - hurtShown * 0.5f) > 0.002f) { var c = hurt.color; c.a = hurtShown * 0.5f; hurt.color = c; }
        hurt.enabled = hurtShown > 0.003f;

        aimButton.on = GameInput.Touch.aim;
        Crosshair();
    }

    void Crosshair()
    {
        bool on = Sight.On && Game.Mode == PlayerMode.OnFoot && !Game.Paused;
        if (aimMark.gameObject.activeSelf != on) aimMark.gameObject.SetActive(on);
        if (!on) return;
        var cam = Camera.main;
        float half = cam ? Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) : 0.45f;
        float open = 12f + Mathf.Tan(Sight.Spread * Mathf.Deg2Rad) / half * 540f;
        ticks[0].anchoredPosition = new Vector2(0, open); ticks[1].anchoredPosition = new Vector2(open, 0);
        ticks[2].anchoredPosition = new Vector2(0, -open); ticks[3].anchoredPosition = new Vector2(-open, 0);
        var c = Sight.OnTarget ? Ui.Red : Ui.White;
        c.a = Sight.Reloading > 0f ? 0.25f : 0.95f;
        foreach (var p in aimPics) if (p.color != c) p.color = c;
        float hit = Mathf.Clamp01(1f - (Time.time - Sight.HitTime) / 0.22f);
        foreach (var x in cross) x.color = new Color(1f, 1f, 1f, hit);
    }
}

/// The fire button. While it is held the same thumb also turns the view, like in other phone games.
public class FireTouch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    public ChaseCamera view;
    public void OnPointerDown(PointerEventData e) { GameInput.Touch.fire = true; if (view) view.BeginOrbit(); }
    public void OnPointerUp(PointerEventData e) { GameInput.Touch.fire = false; if (view) view.EndOrbit(); }
    public void OnDrag(PointerEventData e) { if (view) view.Orbit(e.delta); }
    void OnDisable() { if (GameInput.Touch.fire && view) view.EndOrbit(); GameInput.Touch.fire = false; }
}
