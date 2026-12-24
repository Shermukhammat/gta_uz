using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Pictures of all people and all movements, to check models, skinning and colours without starting the game:
///   Tools/unity.ps1 -Method PeopleSheet.Run      -> .work/life/shots/people_*.png
public static class PeopleSheet
{
    const string Out = "../shots";
    static Camera cam;

    [MenuItem("UZ/Life/9. Pictures of the people")]
    public static void Run()
    {
        Directory.CreateDirectory(Out);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        QualitySettings.SetQualityLevel(0, true);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.86f); sun.intensity = 1.7f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(44f, 150f, 0f);
        RenderSettings.sun = sun; RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.55f, 0.54f, 0.5f); RenderSettings.ambientGroundColor = new Color(0.36f, 0.33f, 0.29f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 8f;
        var fm = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")); fm.SetColor("_BaseColor", new Color(0.46f, 0.45f, 0.43f)); floor.GetComponent<Renderer>().sharedMaterial = fm;
        cam = new GameObject("Cam").AddComponent<Camera>(); cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.66f, 0.74f, 0.82f); cam.nearClipPlane = 0.1f;

        var people = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/People/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
        var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/People/Animations" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).ToDictionary(c => c.name);
        var made = new List<GameObject>();
        void Clear() { foreach (var g in made) Object.DestroyImmediate(g); made.Clear(); }
        GameObject Put(GameObject prefab, Vector3 at, float yaw, string clip, float t, int look, int lod)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab); made.Add(g);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var p = g.GetComponent<Person>(); p.SetLook(look); p.lod.ForceLOD(lod);
            clips[clip].SampleAnimation(p.animator.gameObject, Mathf.Repeat(t, clips[clip].length));
            return g;
        }
        // Line-up, front and back
        float w = (people.Count - 1) * 0.72f;
        for (int i = 0; i < people.Count; i++) Put(people[i], new Vector3(i * 0.72f - w * 0.5f, 0f, 0f), 180f + 12f * (i % 3 - 1), i % 3 == 0 ? "Idle" : i % 3 == 1 ? "WaitBus" : "LookAround", i * 0.7f, i, 0);
        Shoot("people_front", new Vector3(0f, 1.35f, -9.4f), new Vector3(0f, 0.92f, 0f), 23f, 2400, 640);
        foreach (var g in made) g.transform.rotation *= Quaternion.Euler(0f, 180f, 0f);
        Shoot("people_back", new Vector3(0f, 1.35f, -9.4f), new Vector3(0f, 0.92f, 0f), 23f, 2400, 640);
        foreach (var g in made) { g.transform.rotation *= Quaternion.Euler(0f, 180f, 0f); g.GetComponent<Person>().lod.ForceLOD(1); }
        Shoot("people_lod1", new Vector3(0f, 1.35f, -9.4f), new Vector3(0f, 0.92f, 0f), 23f, 2400, 640);
        foreach (var g in made) g.GetComponent<Person>().lod.ForceLOD(2);
        Shoot("people_lod2", new Vector3(0f, 1.35f, -9.4f), new Vector3(0f, 0.92f, 0f), 23f, 2400, 640);
        Clear();
        // Walking, step by step
        int n = 12; string[] who = { "bolta", "aziza", "player", "f_atlas", "m_elder", "f_office", "f_young", "m_suit" };
        foreach (var name in who)
        {
            var prefab = people.FirstOrDefault(p => p.name == name);
            if (!prefab) continue;
            var ov = prefab.GetComponent<Person>().animator.runtimeAnimatorController;
            string walk = ov.name.EndsWith("Old") ? "WalkOld" : ov.name.EndsWith("F") ? "WalkF" : "Walk";
            for (int i = 0; i < n; i++) Put(prefab, new Vector3((i - (n - 1) * 0.5f) * 0.85f, 0f, 0f), 90f, i < 7 ? walk : "Run", clips[i < 7 ? walk : "Run"].length * (i < 7 ? i / 7f : (i - 7) / 5f), 0, 0);
            Shoot("walk_" + name, new Vector3(0f, 1.2f, -9.4f), new Vector3(0f, 0.92f, 0f), 23f, 2400, 640);
            Clear();
        }
        // Every clip at four moments
        var hero = people.FirstOrDefault(p => p.name == "bolta") ?? people.FirstOrDefault(p => p.name == "player") ?? people[0];
        var names = clips.Keys.OrderBy(s => s).ToList();
        for (int page = 0; page * 5 < names.Count; page++)
        {
            for (int i = 0; i < 5 && page * 5 + i < names.Count; i++)
                for (int k = 0; k < 4; k++) { var c = clips[names[page * 5 + i]]; Put(hero, new Vector3((i * 4 + k - 9.5f) * 0.78f, 0f, 0f), 130f, c.name, c.length * (k + 0.02f) / 3.08f, 0, 0); }
            Shoot("clips_" + page, new Vector3(0f, 1.5f, -12.5f), new Vector3(0f, 0.85f, 0f), 23f, 2600, 480);
            Clear();
        }
        // Faces
        for (int i = 0; i < people.Count; i++) Put(people[i], new Vector3((i % 8 - 3.5f) * 0.52f, i < 8 ? 0f : 0f, i < 8 ? 0f : -40f), 200f, "Idle", 0f, i, 0);
        for (int row = 0; row < 2; row++) Shoot("faces_" + row, new Vector3(0f, 1.62f, -4.4f - row * 40f), new Vector3(0f, 1.5f, -row * 40f), 14f, 2400, 560);
        Clear();
        Debug.Log("[Life] pictures in " + Path.GetFullPath(Out));
    }

    static void Shoot(string name, Vector3 from, Vector3 to, float fov, int w, int h)
    {
        cam.transform.position = from; cam.transform.LookAt(to); cam.fieldOfView = fov;
        ShotTool.Capture(cam, w, h, $"{Out}/{name}.png");
    }
}
