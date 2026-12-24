#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Films the guns on the shooting range (Assets/Guns/Test/GunRange.unity) with scripted buttons and saves the pictures of
/// each film side by side on one sheet. Many films in one start of Unity:
///   Tools/unity.ps1 -Method GunRange.Film -NoQuit -Extra '-gunfilm,C:\...\films.json'
/// films.json: { "out":"C:/...", "films":[ { "name":"a", "hero":0, "gun":"rifle", "at":[0,0,0], "eyes":false, "from":1, "every":0.1,
///   "columns":6, "rows":2, "w":400, "h":260, "side":[2,1.4,2, 0,1.2,0, 35], "keys":[ { "t":0.5, "aim":true, "fire":true } ] } ] }
/// side = place of an own camera and what it looks at, from the player (x right, z ahead of the start direction), and its
/// angle; leave it out for the game camera. Keys hold until the next one, like in PlayCapture.
[DefaultExecutionOrder(1000)]
public class GunFilm : MonoBehaviour
{
    [Serializable] public class Key { public float t, moveX, moveY; public bool aim, fire, run, jump; public string press = ""; public float[] look; public string gun = ""; }
    [Serializable] public class Film
    {
        public string name = "film", gun = "pistol"; public int hero; public float[] at = { 0f, 0f, 0f }; public bool eyes; public float from = 1f, every = 0.1f;
        public int columns = 6, rows = 2, w = 400, h = 260; public float[] side; public Key[] keys = new Key[0]; public string wall = ""; public int mag = -1;
    }
    [Serializable] public class Job { public string @out = "Shots"; public Film[] films = new Film[0]; }

    public WeaponSpec[] types = new WeaponSpec[0];
    public PlayerOnFoot player;
    Job job; Film film; Key now = new Key();
    float t; int nextKey, shot;
    Camera side; Texture2D sheet;
    Vector3 start; Quaternion turn;

    public static string JobFile() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-gunfilm"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    IEnumerator Start()
    {
        string f = JobFile();
        if (f == null) { Arsenal.Load(types); foreach (var w in types) Arsenal.Give(w); Begin(new Film()); yield break; }
        job = JsonUtility.FromJson<Job>(File.ReadAllText(f));
        Directory.CreateDirectory(job.@out);
        Time.captureDeltaTime = 1f / 30f;
        side = new GameObject("FilmCamera").AddComponent<Camera>(); side.enabled = false; side.nearClipPlane = 0.05f; side.farClipPlane = 900f;
        side.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        GameInput.Scripted = Feed;
        yield return null;
        foreach (var x in job.films)
        {
            Arsenal.Load(types);
            foreach (var w in types) { Arsenal.Give(w); while (Arsenal.AddAmmo(w, 100)) { } }
            Begin(x);
            while (sheet) yield return null;
        }
        Debug.Log("[Guns] films done");
        UnityEditor.EditorApplication.Exit(0);
    }

    void Begin(Film x)
    {
        film = x; t = 0f; nextKey = 0; shot = 0; now = new Key();
        foreach (var w in GameObject.FindGameObjectsWithTag("EditorOnly")) foreach (Transform c in w.transform) c.gameObject.SetActive(c.name == x.wall);
        start = new Vector3(x.at[0], 0f, x.at[1]); turn = Quaternion.Euler(0f, x.at[2], 0f);
        player.SetHero(x.hero);
        player.BeginOnFoot(start, x.at[2]);
        if (player.chaseCamera) { player.chaseCamera.Release(); player.chaseCamera.transform.SetPositionAndRotation(start + turn * new Vector3(0f, 1.7f, -3f), turn); player.chaseCamera.Follow(player.visual, true); player.chaseCamera.SetWalkView(x.eyes); }
        for (int i = 0; i < types.Length; i++) if (types[i].id == x.gun) Arsenal.Select(i);
        if (x.mag >= 0) while (Arsenal.Mag > x.mag) Arsenal.Fire();
        if (job != null) sheet = new Texture2D(x.columns * x.w, x.rows * x.h, TextureFormat.RGB24, false);
    }

    void Feed()
    {
        if (film == null) return;
        while (nextKey < film.keys.Length && film.keys[nextKey].t <= t)
        {
            now = film.keys[nextKey++];
            if (now.press == "reload") GameInput.Touch.reload = true;
            if (now.press == "weapon") GameInput.Touch.nextWeapon = true;
            if (now.press == "camera") GameInput.Touch.camera = true;
            if (now.press == "enterExit") GameInput.Touch.enterExit = true;
            if (now.jump) GameInput.Touch.jump = true;
            for (int i = 0; i < types.Length; i++) if (types[i].id == now.gun) Arsenal.Select(i);
            if (now.look != null && now.look.Length == 2) player.chaseCamera.Turn(now.look[0], -now.look[1]);
        }
        GameInput.Touch.move = new Vector2(now.moveX, now.moveY); GameInput.Touch.run = now.run; GameInput.Touch.aim = now.aim; GameInput.Touch.fire = now.fire;
    }

    void LateUpdate()
    {
        if (!sheet) return;
        t += Time.deltaTime;
        if (t < film.from + shot * film.every) return;
        var cam = Camera.main;
        if (film.side != null && film.side.Length == 7)
        {
            var s = film.side; cam = side; Vector3 at = player.visual.position;
            side.transform.position = at + turn * new Vector3(s[0], s[1], s[2]); side.transform.LookAt(at + turn * new Vector3(s[3], s[4], s[5])); side.fieldOfView = s[6];
        }
        var rt = RenderTexture.GetTemporary(film.w, film.h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
        cam.aspect = (float)film.w / film.h;
        RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
        var old = RenderTexture.active; RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0, 0, film.w, film.h), shot % film.columns * film.w, (film.rows - 1 - shot / film.columns) * film.h);
        RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt);
        if (cam != side) cam.ResetAspect();
        if (++shot < film.columns * film.rows) return;
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(job.@out, film.name + ".jpg"), sheet.EncodeToJPG(90));
        Debug.Log($"[Guns] film {film.name}: {player.Now}, magazine {Arsenal.Mag}, pocket {Arsenal.Spare}");
        Destroy(sheet); sheet = null; GameInput.Touch.Release();
    }
}
#endif
