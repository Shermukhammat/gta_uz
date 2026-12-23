#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Films a short scene in play mode and saves the pictures side by side on one sheet, to judge movement without a screen:
///   Tools/unity.ps1 -Method LifeFilmMenu.Run -NoQuit -Extra '-film,enter'       enter | eyes | evict | city | walk | menu
///   optional: ,-hero,1  ,-out,C:/.../shots
[DefaultExecutionOrder(1000)]
public class LifeFilm : MonoBehaviour
{
    public static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Arg("-film") == null || !Application.isBatchMode) return;
        var f = new GameObject("LifeFilm").AddComponent<LifeFilm>();
        DontDestroyOnLoad(f.gameObject);
        Time.captureDeltaTime = 1f / 30f;
    }

    string folder; int hero;
    Camera side;
    Texture2D sheet; int columns, rows, w, h, at; float every, wait; bool own; string file;
    Func<(Vector3 from, Vector3 to, float fov)> view;
    PlayerOnFoot Player => PlayerOnFoot.Instance;

    IEnumerator Start()
    {
        folder = Arg("-out") ?? Path.GetFullPath("../shots"); Directory.CreateDirectory(folder);
        int.TryParse(Arg("-hero") ?? "0", out hero);
        yield return null; yield return null;
        side = new GameObject("FilmCamera").AddComponent<Camera>(); side.enabled = false; side.nearClipPlane = 0.1f; side.farClipPlane = 500f;
        side.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
        if (Camera.main) { side.clearFlags = Camera.main.clearFlags; side.backgroundColor = Camera.main.backgroundColor; }
        string what = Arg("-film");
        switch (what)
        {
            case "eyes": yield return Eyes(); break;
            case "evict": yield return Evict(); break;
            case "city": yield return City(); break;
            case "walk": yield return Walk(); break;
            case "menu": yield return Menu(); break;
            default: yield return Enter(); break;
        }
        Debug.Log("[Life] film done: " + what);
        UnityEditor.EditorApplication.Exit(0);
    }

    // ======================================================================== the scenes
    static readonly Vector3 Stage = new Vector3(400f, 0f, 400f);

    ICar StageCar(float yaw)
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.layer = Layers.Ground; floor.transform.position = Stage - Vector3.up * 0.5f; floor.transform.localScale = new Vector3(80f, 1f, 80f);
        floor.AddComponent<Surface>().type = SurfaceType.Asphalt; floor.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Road").GetComponent<Renderer>().sharedMaterial;
        var spec = FindAnyObjectByType<LifeTestStart>().realCars[0];
        var car = Instantiate(spec.prefab).GetComponent<ICar>();
        car.Teleport(Stage + Vector3.up * 0.02f, Quaternion.Euler(0f, yaw, 0f)); car.Rig.SetPaint(spec.paints[0]);
        return car;
    }

    static IEnumerator For(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

    static void Press() => GameInput.Touch.enterExit = true;

    IEnumerator Enter()
    {
        if (TrafficManager.Instance) TrafficManager.Instance.count = 0;
        var car = StageCar(0f); Player.SetHero(hero);
        yield return For(1f);
        Player.BeginOnFoot(Stage + new Vector3(-1.7f, 0.02f, -3.3f), 0f);
        yield return For(0.6f);
        Press();
        Begin("enter_" + hero, 7, 3, 400, 300, 0.2f, () => (Stage + new Vector3(-4.9f, 1.75f, 2.4f), Stage + new Vector3(-1.05f, 0.78f, -0.7f), 40f));
        yield return Done();
        Debug.Log($"[Life] {Player.Now}, door {car.Rig.DoorOpen:F2}");
        yield return For(0.8f);
        Press();
        Begin("leave_" + hero, 7, 2, 400, 300, 0.2f, () => (Stage + new Vector3(-4.6f, 1.75f, -3.6f), Stage + new Vector3(-1f, 0.78f, -0.2f), 36f));
        yield return Done();
        Debug.Log($"[Life] {Player.Now}, door {car.Rig.DoorOpen:F2}");
    }

    IEnumerator Eyes()
    {
        if (TrafficManager.Instance) TrafficManager.Instance.count = 0;
        var car = StageCar(0f); Player.SetHero(hero);
        var cam = Player.chaseCamera; cam.SetView(CameraView.Driver);
        yield return For(1f);
        Player.BeginOnFoot(Stage + new Vector3(-1.8f, 0.02f, -3.4f), 0f);
        yield return For(0.2f);
        if (!cam.WalkInHead) cam.NextView();
        Begin("eyes_" + hero, 6, 4, 420, 260, 0.27f, null);
        yield return For(0.5f);
        cam.Orbit(new Vector2(0f, -Screen.height * 0.2f));               // looks down at himself
        yield return For(0.6f);
        cam.Orbit(new Vector2(0f, Screen.height * 0.2f));
        Press();
        yield return For(3.2f);
        GameInput.Scripted = () => { GameInput.Touch.throttle = 0.7f; GameInput.Touch.steer = Mathf.Sin(Time.time * 1.6f); };
        yield return Done();
        GameInput.Scripted = null; GameInput.Touch.Release();
    }

    /// The player takes a car from the traffic.
    IEnumerator Evict()
    {
        Player.SetHero(hero);
        yield return For(4f);
        TrafficCar car = null;
        for (float t = 0f; car == null && t < 60f; t += Time.deltaTime)
        {
            foreach (var c in TrafficManager.Instance.Cars) if (c.use == TrafficCar.Use.Lane && c.agent.v < 0.05f && c.agent.why == HoldReason.Light && c.Length < 6f && CarDoorway.DoorCanOpen(c.car)) car = c;
            yield return null;
        }
        if (car == null) { Debug.Log("[Life] nobody waits"); yield break; }
        var r = car.go.transform;
        Player.BeginOnFoot(r.TransformPoint(new Vector3(-1.5f, 0.1f, -3.6f)), r.eulerAngles.y);
        yield return For(0.5f);
        Press();
        Begin("evict_" + hero, 7, 4, 400, 300, 0.2f, () => (r.TransformPoint(new Vector3(-5.2f, 2.0f, 1.9f)), r.TransformPoint(new Vector3(-1.2f, 0.75f, -0.8f)), 44f));
        yield return Done();
        Debug.Log($"[Life] {Player.Now}");
    }

    /// People of the city use doors: films the next scene that comes up.
    IEnumerator City()
    {
        var doors = DoorLife.Instance; doors.every = 2f; doors.nearest = 5f; doors.farthest = 60f;
        int films = 0; string last = "";
        for (float t = 0f; t < 240f && films < 2; t += Time.deltaTime)
        {
            // Look around, so that something can happen in view.
            var p = Player.transform.position; Camera.main.transform.SetPositionAndRotation(p + Vector3.up * 3f, Quaternion.Euler(10f, Mathf.Floor(t / 6f) * 90f, 0f));
            if (doors.NowPlaying(out var car, out string kind, out string stage) && kind != last && ((kind == "Arrive" && stage == "Resting") || (kind == "Depart" && stage == "Walking")))
            {
                last = kind; films++;
                var r = car.transform; Vector3 a = r.position; Quaternion q = r.rotation; bool arrive = kind == "Arrive";
                if (!arrive) for (float s = 0f; s < 30f && doors.NowPlaying(out var c2, out _, out string st2) && c2 == car && st2 == "Walking"; s += Time.deltaTime) yield return null;
                Begin("city_" + kind.ToLowerInvariant(), 7, 4, 400, 300, arrive ? 0.24f : 0.3f, () => (a + q * new Vector3(-4.6f, 1.9f, arrive ? -4.6f : 4.4f), a + q * new Vector3(-0.7f, 0.7f, -0.3f), 44f));
                yield return Done();
            }
            yield return null;
        }
        Begin("junction", 2, 1, 1200, 640, 3f, () => (new Vector3(-14f, 5.5f, 8f), new Vector3(-30f, 0f, 25f), 58f));
        yield return Done();
        Debug.Log($"[Life] city: arrived {doors.Arrived}, departed {doors.Departed}, films {films}");
    }

    /// The hero walks, runs, turns and jumps, seen by the game camera.
    IEnumerator Walk()
    {
        Player.SetHero(hero);
        yield return For(1.5f);
        GameInput.Scripted = () => GameInput.Touch.move = new Vector2(0f, 0.5f);
        Begin("walk3p_" + hero, 5, 4, 520, 300, 0.4f, null);
        yield return For(2f);
        GameInput.Scripted = () => GameInput.Touch.move = new Vector2(0.4f, 1f);
        yield return For(2f);
        GameInput.Scripted = () => { GameInput.Touch.move = new Vector2(0f, 1f); GameInput.Touch.run = true; };
        yield return For(1.6f);
        GameInput.Touch.jump = true;
        yield return Done();
        GameInput.Scripted = null; GameInput.Touch.Release();
    }

    /// Both heroes as the start menu shows them.
    IEnumerator Menu()
    {
        if (TrafficManager.Instance) TrafficManager.Instance.count = 0;
        var car = StageCar(35f);
        for (int i = 0; i < 2; i++)
        {
            Player.Pose(Stage + new Vector3(-2.3f, 0f, 1.6f), 200f); Player.SetHero(i);
            yield return For(1.2f);
            Begin("menu_" + i, 2, 1, 900, 640, 1.5f, () => (Stage + new Vector3(-3.5f, 1.45f, -2.6f), Stage + new Vector3(-1.4f, 0.95f, 1.4f), 40f));
            yield return Done();
        }
        Debug.Log($"[Life] pose: {Player.Now}, car {car.Spec.id}");
    }

    // ======================================================================== the sheet
    /// from = null: the game camera.
    void Begin(string name, int columns, int rows, int w, int h, float every, Func<(Vector3, Vector3, float)> view)
    {
        this.columns = columns; this.rows = rows; this.w = w; this.h = h; this.every = every; this.view = view; own = view != null; at = 0; wait = 0f; file = name;
        sheet = new Texture2D(columns * w, rows * h, TextureFormat.RGB24, false);
    }

    IEnumerator Done() { while (sheet) yield return null; }

    void LateUpdate()
    {
        if (!sheet) return;
        wait -= Time.deltaTime;
        if (wait > 0f) return;
        wait += every;
        var cam = own ? side : Camera.main;
        if (own) { var v = view(); side.transform.position = v.from; side.transform.LookAt(v.to); side.fieldOfView = v.fov; }
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
        cam.aspect = (float)w / h;
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        RenderPipeline.SubmitRenderRequest(cam, req);
        var old = RenderTexture.active; RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0, 0, w, h), at % columns * w, (rows - 1 - at / columns) * h);
        RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
        if (!own) cam.ResetAspect();
        if (++at < columns * rows) return;
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(folder, file + ".png"), sheet.EncodeToPNG());
        Destroy(sheet); sheet = null;
        Debug.Log("[Life] sheet " + file);
    }
}
#endif
