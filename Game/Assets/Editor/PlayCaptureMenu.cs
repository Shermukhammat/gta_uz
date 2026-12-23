using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Starts play mode for PlayCapture from the command line.
public static class PlayCaptureMenu
{
    public static void Run()
    {
        var job = JsonUtility.FromJson<PlayCapture.Job>(File.ReadAllText(PlayCapture.JobFile()));
        EditorSceneManager.OpenScene(job.scene, OpenSceneMode.Single);
        QualitySettings.SetQualityLevel(0, true);      // Mobile, like the phone
        EditorApplication.EnterPlaymode();
    }
}
