#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Plays a scene without a window, presses buttons on a timeline and saves pictures (editor only, never in builds):
///   Tools/unity.ps1 -Method PlayCaptureMenu.Run -NoQuit -Extra '-capture','C:\...\play.json'
/// play.json: { "scene":"Assets/Scenes/City.unity", "out":"C:/.../shots", "width":1600, "height":720, "ui":true, "seconds":12, "step":0.0333,
///   "keys":[ { "t":0, "throttle":1 }, { "t":4, "throttle":1, "steer":-1 }, { "t":9, "press":"enterExit" } ],
///   "shots":[1,3,5] }
/// "wav":true also records the sound into play.wav.
/// Each key sets all held inputs until the next key. "press" is one of enterExit jump camera lights reset pause.
/// Also logs [PLAY] lines: time, mode, position, speed, gear, rpm.
public class PlayCapture : MonoBehaviour
{
    [Serializable] public class Key { public float t; public float throttle, brake, steer; public bool analog, handbrake, horn, run; public float moveX, moveY; public string press = ""; }
    [Serializable] public class Job { public string scene = ""; public string @out = "Shots"; public int width = 1600, height = 720; public bool ui = true, wav = false; public float seconds = 10f; public float step = 1f / 30f; public Key[] keys = new Key[0]; public float[] shots = new float[0]; }

    Job job;
    float t, nextLog;
    int nextKey, nextShot;
    Key now = new Key();
    List<float> sound;

    public static string JobFile()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-capture");
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        string f = JobFile();
        if (f == null || !Application.isBatchMode) return;
        var c = new GameObject("PlayCapture").AddComponent<PlayCapture>();
        DontDestroyOnLoad(c.gameObject);
        c.job = JsonUtility.FromJson<Job>(File.ReadAllText(f));
        Directory.CreateDirectory(c.job.@out);
        Time.captureDeltaTime = c.job.step;
        GameInput.Scripted = c.Feed;
        if (c.job.wav) { AudioRenderer.Start(); c.sound = new List<float>(48000 * 2 * (int)(c.job.seconds + 1f)); }
    }

    /// Sound for exactly one captured frame.
    void Listen()
    {
        int n = AudioRenderer.GetSampleCountForCaptureFrame() * (AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
        if (n <= 0) return;
        using (var b = new NativeArray<float>(n, Allocator.Temp)) if (AudioRenderer.Render(b)) for (int i = 0; i < n; i++) sound.Add(b[i]);
    }

    void SaveWav()
    {
        AudioRenderer.Stop();
        int rate = AudioSettings.outputSampleRate; short ch = (short)(AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
        using (var w = new BinaryWriter(File.Create(Path.Combine(job.@out, "play.wav"))))
        {
            int bytes = sound.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write(ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float f in sound) w.Write((short)(Mathf.Clamp(f, -1f, 1f) * 32767f));
        }
    }

    void Feed()
    {
        while (nextKey < job.keys.Length && job.keys[nextKey].t <= t)
        {
            now = job.keys[nextKey++];
            switch (now.press)
            {
                case "enterExit": GameInput.Touch.enterExit = true; break;
                case "jump": GameInput.Touch.jump = true; break;
                case "camera": GameInput.Touch.camera = true; break;
                case "lights": GameInput.Touch.lights = true; break;
                case "reset": GameInput.Touch.reset = true; break;
                case "pause": GameInput.Touch.pause = true; break;
            }
        }
        GameInput.Touch.throttle = now.throttle; GameInput.Touch.brake = now.brake;
        GameInput.Touch.steer = now.steer; GameInput.Touch.steerAnalog = now.analog;
        GameInput.Touch.handbrake = now.handbrake; GameInput.Touch.horn = now.horn;
        GameInput.Touch.run = now.run; GameInput.Touch.move = new Vector2(now.moveX, now.moveY);
    }

    void LateUpdate()
    {
        t += Time.unscaledDeltaTime > 0.5f ? job.step : Time.deltaTime > 0f ? Time.deltaTime : job.step;
        if (sound != null) Listen();
        if (t >= nextLog)
        {
            nextLog = t + 0.5f;
            var c = Game.PlayerCar;
            Vector3 p = Game.Focus ? Game.Focus.position : Vector3.zero;
            Debug.Log($"[PLAY] t={t:F1} mode={Game.Mode} pos=({p.x:F1},{p.y:F2},{p.z:F1})" + (c != null ? $" kmh={c.SpeedKmh:F0} gear={c.Gear} rpm={c.Rpm:F0}" : ""));
        }
        if (nextShot < job.shots.Length && t >= job.shots[nextShot]) StartCoroutine(Shoot(nextShot++));
        if (t >= job.seconds && sound != null) { SaveWav(); sound = null; }
        if (t >= job.seconds) { Debug.Log("[PLAY] done"); UnityEditor.EditorApplication.Exit(0); }
    }

    IEnumerator Shoot(int i)
    {
        yield return null;
        var cam = Camera.main;
        if (!cam) { Debug.LogWarning("[PLAY] no main camera"); yield break; }
        var changed = new List<Canvas>();
        if (job.ui)
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.05f; changed.Add(c); }
        var rt = new RenderTexture(job.width, job.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;                 // canvas scalers read the size from here
        yield return null;
        Canvas.ForceUpdateCanvases();
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(job.width, job.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, job.width, job.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(job.@out, $"play_{i:00}_{job.shots[i]:F1}s.png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        foreach (var c in changed) if (c) c.renderMode = RenderMode.ScreenSpaceOverlay;
        Destroy(tex); rt.Release(); Destroy(rt);
    }
}
#endif
