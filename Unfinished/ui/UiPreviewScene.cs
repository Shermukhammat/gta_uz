using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Builds Assets/Scenes/UiPreview.unity, a small stage to photograph the interface.
public static class UiPreviewScene
{
    public static void Build()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DriveTest.unity");
        foreach (var n in new[] { "TouchUI", "EventSystem" }) { var g = GameObject.Find(n); if (g) Object.DestroyImmediate(g); }
        var car = GameObject.Find("Nexia2");
        Object.DestroyImmediate(car.GetComponent<CarController>());
        car.GetComponent<Rigidbody>().isKinematic = true;
        var cam = Camera.main;
        Object.DestroyImmediate(cam.GetComponent<ChaseCamera>());
        cam.transform.position = new Vector3(-3.2f, 1.5f, 4.9f); cam.transform.LookAt(new Vector3(-1.1f, 0.55f, 0));
        var spec = ScriptableObject.CreateInstance<CarSpec>();
        spec.blurb = "1.6 litr, 109 ot kuchi. Har bir hovlida bor.";
        spec.paints = new[] { new Color(0.86f, 0.87f, 0.86f), new Color(0.03f, 0.03f, 0.035f), new Color(0.45f, 0.47f, 0.50f), new Color(0.02f, 0.05f, 0.16f), new Color(0.22f, 0.01f, 0.02f) };
        AssetDatabase.CreateAsset(spec, "Assets/Scenes/UiPreviewSpec.asset");
        var cat = ScriptableObject.CreateInstance<CarCatalog>(); cat.cars = new[] { spec };
        AssetDatabase.CreateAsset(cat, "Assets/Scenes/UiPreviewCatalog.asset");
        new GameObject("GameRoot").AddComponent<GameRoot>();
        var boot = new GameObject("Boot").AddComponent<UiBoot>();
        boot.skin = AssetDatabase.LoadAssetAtPath<UiSkin>(UiSkinBuilder.SkinPath);
        var ui = new GameObject("UI"); ui.SetActive(false);
        var hud = ui.AddComponent<Hud>(); var menus = ui.AddComponent<Menus>(); menus.catalog = cat;
        boot.wake = ui;
        var p = car.AddComponent<UiPreview>(); p.hud = hud; p.menus = menus; p.spec = spec;
        var audio = new GameObject("Audio").AddComponent<AudioDirector>(); audio.bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankBuilder.BankPath);
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), "Assets/Scenes/UiPreview.unity");
        Debug.Log("[UI] preview scene ready");
    }
}
