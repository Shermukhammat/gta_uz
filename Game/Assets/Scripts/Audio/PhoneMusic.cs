using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Android;

/// The music files of the player's own phone. The work is done by Plugins/Android/PhoneMusic.java: one call for each wish, nothing per frame but
/// the state. Android asks the player for the permission when he opens the music for the first time, never before.
public class PhoneMusic : IMusicBox
{
    const int Most = 3000;
    const string Since13 = "android.permission.READ_MEDIA_AUDIO";

    readonly AndroidJavaClass java = new AndroidJavaClass("com.birgroup.gtauz.PhoneMusic");
    readonly AndroidJavaObject activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
    readonly string permission = new AndroidJavaClass("android.os.Build$VERSION").GetStatic<int>("SDK_INT") >= 33 ? Since13 : Permission.ExternalStorageRead;
    volatile string text;                       // what the other thread has read
    List<Song> found; float loud = -1f, dull = -1f, side;
    MusicState state; float place, seen, next = float.PositiveInfinity;        // looked at four times a second, and only once something has played

    public bool Allowed => Permission.HasUserAuthorizedPermission(permission);

    public void Ask(Action<bool> answer)
    {
        var back = new PermissionCallbacks();
        back.PermissionGranted += _ => answer(true);
        back.PermissionDenied += _ => answer(false);
        back.PermissionRequestDismissed += _ => answer(false);
        Permission.RequestUserPermission(permission, back);
    }

    public void Read()
    {
        found = null; text = null;
        new Thread(() =>
        {
            AndroidJNI.AttachCurrentThread();
            try { text = java.CallStatic<string>("list", activity, Most) ?? ""; } catch (Exception e) { Debug.LogWarning("[Music] " + e.Message); text = ""; }
            finally { AndroidJNI.DetachCurrentThread(); }
        }) { IsBackground = true, Name = "Songs" }.Start();
    }

    public List<Song> Found { get { if (found == null && text != null) { found = Song.Parse(text); text = null; } return found; } }

    public void Play(Song s) { loud = dull = -1f; java.CallStatic("play", activity, s.id); LookAgain(); }
    public void Pause() { java.CallStatic("pause"); LookAgain(); }
    public void Resume() { java.CallStatic("resume"); LookAgain(); }
    public void Stop() { java.CallStatic("stop", activity); LookAgain(); }
    public MusicState State { get { if (Time.unscaledTime >= next) LookAgain(); return state; } }
    public float Position => place + (state == MusicState.Playing ? Time.unscaledTime - seen : 0f);

    void LookAgain()
    {
        seen = Time.unscaledTime; next = seen + 0.25f;
        state = (MusicState)java.CallStatic<int>("state"); place = java.CallStatic<int>("position") * 0.001f;
    }

    public void Sound(float l, float d, float s)
    {
        if (Mathf.Abs(l - loud) < 0.01f && Mathf.Abs(d - dull) < 0.03f && Mathf.Abs(s - side) < 0.04f && !(l == 0f && loud > 0f)) return;
        loud = l; dull = d; side = s; java.CallStatic("sound", l, d, s);
    }

    public void Settings() => java.CallStatic("settings", activity);
}
