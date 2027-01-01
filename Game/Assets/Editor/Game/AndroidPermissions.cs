#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

/// What the app may ask Android for: the music files, for the radio of the cars and the phone of the hero. Written into the app's manifest at
/// every build. Without the last line Android would ask at the first start already, and nobody would know why.
public class AndroidPermissions : IPostGenerateGradleAndroidProject
{
    const string Ask = "<uses-permission android:name=\"android.permission.READ_MEDIA_AUDIO\" />\n  <uses-permission android:name=\"android.permission.READ_EXTERNAL_STORAGE\" android:maxSdkVersion=\"32\" />\n  ";
    const string Later = "\n    <meta-data android:name=\"unityplayer.SkipPermissionsDialog\" android:value=\"true\" />";

    public int callbackOrder => 50;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string file = Path.Combine(path, "src/main/AndroidManifest.xml");
        File.WriteAllText(file, With(File.ReadAllText(file)));
    }

    public static string With(string manifest)
    {
        if (manifest.Contains("READ_MEDIA_AUDIO")) return manifest;
        int at = manifest.IndexOf("<application", System.StringComparison.Ordinal), end = manifest.IndexOf('>', at);
        if (manifest[end - 1] == '/') return manifest.Insert(at, Ask);                      // an empty <application/>
        return manifest.Insert(end + 1, Later).Insert(at, Ask);
    }
}
#endif
