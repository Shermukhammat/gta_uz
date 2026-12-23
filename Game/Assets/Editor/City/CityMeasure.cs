using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Starts the measuring run of CityProbe from the command line.
public static class CityMeasure
{
    public static void Run()
    {
        EditorSceneManager.OpenScene(CityProbe.SceneOf(CityProbe.JobFile()), OpenSceneMode.Single);
        QualitySettings.SetQualityLevel(0, true);
        EditorApplication.EnterPlaymode();
    }
}
