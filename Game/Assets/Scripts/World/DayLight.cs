using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Lets the day pass: moves the clock while he plays, turns sun and moon, and gives the look of the hour (DayLook) to the light, the sky, the haze,
/// the camera and all shaders (UZLight.hlsl). Colours change a few times a second, the light turns in steps that nobody sees.
/// Without this object, or when it is switched off, the city stands in the one afternoon that it was built for.
[DefaultExecutionOrder(300)]
public class DayLight : MonoBehaviour
{
    public static DayLight Instance { get; private set; }

    public Light sun;
    public Volume look;                     // exposure of the camera
    public Material sky;
    public SunMap map;
    public Camera cam;
    [Tooltip("Glowing heads of the street lamps, runways and gas stations, one mesh")]
    public Renderer lamps;
    [Tooltip("Light of all lamps on the ground, height of the ground; and the nearest lamp of every place, for mirrors")]
    public Texture lampMap, lampNear;
    public Vector4 lampRect;                // of the map: x0, z0, 1 / width, 1 / depth

    const float MenuHour = 18.3f;           // cars for sale never stand in the dark

    /// How the city looks right now. Before the first frame, and without this object: the old afternoon.
    public DayLook Look { get; private set; }
    /// 0 by day to 1 in the night, for everything that has nothing to do with the picture (sounds, people).
    public static float Night => Instance ? Instance.Look.night : 0f;
    public static float Lamps => Instance ? Instance.Look.lamps : 0f;

    Material own; ColorAdjustments grade;
    Vector3 lit; float seen, next; bool jump = true;

    static readonly int MapId = Shader.PropertyToID("_UzLampMap"), NearId = Shader.PropertyToID("_UzLampNear"), RectId = Shader.PropertyToID("_UzLampRect");

    /// The hour that is shown: in the menu a warm evening instead of the night.
    public static float Shown(float hour, bool menu) => menu && (hour < 7f || hour > MenuHour) ? MenuHour : hour;

    void OnEnable()
    {
        Instance = this; jump = true;
        DayClock.Load(); DayClock.Jumped += Jump;
        if (sky) { own = new Material(sky) { name = sky.name + " now", hideFlags = HideFlags.DontSave }; RenderSettings.skybox = own; }
        if (look) look.profile.TryGet(out grade);                       // .profile is a copy of its own
        if (lampMap) Shader.SetGlobalTexture(MapId, lampMap);
        if (lampNear) Shader.SetGlobalTexture(NearId, lampNear);
        Shader.SetGlobalVector(RectId, lampRect);
        Show();
    }

    void OnDisable()
    {
        DayClock.Jumped -= Jump;
        foreach (var v in DayGlobals.Of(Look)) { if (v.one) Shader.SetGlobalFloat(v.id, 0f); else Shader.SetGlobalVector(v.id, Vector4.zero); }
        if (own) { if (RenderSettings.skybox == own) RenderSettings.skybox = sky; Destroy(own); }
        if (lamps) lamps.enabled = false;
        if (Instance == this) Instance = null;
    }

    void Jump() => jump = true;

    void Update()
    {
        if (Game.Mode != PlayerMode.Menu && !Game.Paused) DayClock.Advance(Time.deltaTime);
        Show();
    }

    void Show()
    {
        float hour = Shown(DayClock.Hour, Game.Mode == PlayerMode.Menu);
        if (Mathf.Abs(Mathf.DeltaAngle(hour * 15f, seen * 15f)) > 1.5f) jump = true;           // more than six minutes: a page of the menu, or he slept
        seen = hour;
        if (jump || Time.unscaledTime >= next) { next = Time.unscaledTime + 0.2f; Colours(hour); }
        Turn(hour);
    }

    /// The camera stands where the picture will be taken from.
    void LateUpdate()
    {
        if (map && (jump || sun && sun.enabled)) map.Follow(lit, cam ? cam.transform.position : Vector3.zero, Look.open, jump);
        jump = false;
    }

    // ------------------------------------------------------------------ into the scene

    /// Unity takes its colours as roots.
    static Color Root(Color c) => new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), 1f);

    void Colours(float hour)
    {
        var k = Look = DayLook.At(hour);
        if (sun)
        {
            float strong = Mathf.Max(k.lightColor.r, Mathf.Max(k.lightColor.g, k.lightColor.b)); bool on = strong > 0.002f;
            if (sun.enabled != on) sun.enabled = on;
            if (on) { sun.intensity = strong; sun.color = Root(k.lightColor * (1f / strong)); }
            // The moon is so weak between the lamps that only strong phones draw its sharp shadows. Those of houses and trees are on the map.
            var s = k.sun.y > 0f || Quality.Tier == QualityTier.High ? LightShadows.Soft : LightShadows.None;
            if (sun.shadows != s) sun.shadows = s;
        }
        RenderSettings.ambientSkyColor = Root(k.above); RenderSettings.ambientEquatorColor = Root(k.around); RenderSettings.ambientGroundColor = Root(k.below);
        RenderSettings.fogColor = Root(k.fog); RenderSettings.fogDensity = k.haze;
        if (grade) grade.postExposure.Override(k.exposure);
        if (own) foreach (var v in DayGlobals.Sky(k)) { if (v.one) own.SetFloat(v.id, v.value.x); else own.SetVector(v.id, v.value); }
        foreach (var v in DayGlobals.Of(k)) { if (v.one) Shader.SetGlobalFloat(v.id, v.value.x); else Shader.SetGlobalVector(v.id, v.value); }
        if (lamps && lamps.enabled != k.lamps > 0.01f) lamps.enabled = !lamps.enabled;
    }

    /// The lower the light, the faster its shadows run: each step moves the shadow of a tree by a few centimetres.
    void Turn(float hour)
    {
        Vector3 to = DayLook.Sun(hour);
        if (to.y <= 0f) to = DayLook.Moon(hour);
        if (to.y <= 0.01f) to = Vector3.up;
        float y = Mathf.Max(to.y, 0.05f);
        if (!jump && (to - lit).magnitude * Mathf.Rad2Deg < 0.3f * y * y) return;
        lit = to;
        if (sun) sun.transform.rotation = Quaternion.LookRotation(-to);
    }
}
