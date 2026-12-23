using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Starts play mode for LifeFilm from the command line (see there). Uses the test town with the real cars that exist.
public static class LifeFilmMenu
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/LifeTest.unity", OpenSceneMode.Single);
        var start = Object.FindAnyObjectByType<LifeTestStart>();
        start.realCars.Clear();
        foreach (var guid in AssetDatabase.FindAssets("t:CarSpec", new[] { "Assets/Data/Cars" }))
        {
            var s = AssetDatabase.LoadAssetAtPath<CarSpec>(AssetDatabase.GUIDToAssetPath(guid));
            if (s && s.prefab && s.prefab.GetComponent<CarRig>() && s.prefab.GetComponent<CarRig>().door) start.realCars.Add(s);
        }
        Debug.Log($"[Life] film with {start.realCars.Count} real cars");
        QualitySettings.SetQualityLevel(0, true);
        EditorApplication.EnterPlaymode();
    }
}
