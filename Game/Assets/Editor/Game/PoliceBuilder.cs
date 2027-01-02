using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes the officer and the light bar of the police cars and puts PoliceForce into the scene. An invented city guard
/// ("Posbonlar"): plain navy clothes and a cap, no badges, signs or names of a real police.
public static class PoliceBuilder
{
    const string Dir = "Assets/People/Police", OfficerPath = Dir + "/officer.prefab", BarPath = Dir + "/lightbar.prefab";

    public static void Add(Transform parent)
    {
        Directory.CreateDirectory(Dir);
        var go = new GameObject("PoliceForce"); go.transform.SetParent(parent, false);
        var f = go.AddComponent<PoliceForce>();
        CarSpec Car(string id) { var s = AssetDatabase.LoadAssetAtPath<CarSpec>($"Assets/Data/Cars/{id}.asset"); return s && s.prefab ? s : null; }
        f.carSpec = Car("malibu2") ?? Car("nexia2");
        f.custodyInside = Kit("malibu2_back"); f.custodyDoor = Kit("malibu2_door"); f.cuffs = Plain("cuffs", "Universal Render Pipeline/Simple Lit", new Color(0.62f, 0.64f, 0.67f));
        f.pistol = AssetDatabase.LoadAssetAtPath<WeaponSpec>("Assets/Data/Weapons/pistol.asset");
        f.smg = AssetDatabase.LoadAssetAtPath<WeaponSpec>("Assets/Data/Weapons/smg.asset");
        f.siren = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Sfx/siren_wail.wav");
        f.officer = Officer(); f.lightBar = Bar(); f.patrols = true;
        if (!f.custodyInside || !f.custodyDoor || !f.carSpec || !f.pistol || !f.siren) Debug.LogError($"[Police] missing: car {f.carSpec}, pistol {f.pistol}, siren {f.siren}");
    }

    /// A mesh of Blender/cars/police.py.
    static Mesh Kit(string name)
    {
        var m = new Mesh { name = name }; KitMeshFile.Fill(m, KitMeshFile.Read($"{Dir}/{name}.bytes")[0]); return Saved(m, $"{Dir}/{name}.asset");
    }

    static T Saved<T>(T made, string path) where T : Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!old) { AssetDatabase.CreateAsset(made, path); return made; }
        EditorUtility.CopySerialized(made, old); EditorUtility.SetDirty(old); Object.DestroyImmediate(made);
        return old;
    }

    static GameObject Officer()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/Prefabs/m_office.prefab");
        var go = Object.Instantiate(model); go.name = "officer";
        var p = go.GetComponent<Person>();
        if (p.capsule) Object.DestroyImmediate(p.capsule);
        p.looks = new Material[2];
        for (int i = 0; i < 2; i++)
        {
            var m = new Material(model.GetComponent<Person>().looks[i]) { name = "officer_" + i };
            m.SetVector("_Tint0", new Vector4(0.030f, 0.058f, 0.150f, 1f)); m.SetVector("_Tint1", new Vector4(0.012f, 0.018f, 0.040f, 1f)); m.SetVector("_Tint2", new Vector4(0.02f, 0.016f, 0.012f, 1f));
            p.looks[i] = Saved(m, $"{Dir}/officer_{i}.mat");
        }
        for (int r = 0; r < p.renderers.Length; r++) p.renderers[r].sharedMaterial = p.looks[r == 0 ? 0 : 1];

        var cap = new GameObject("Cap"); cap.transform.SetParent(p.head, false);
        cap.transform.localPosition = new Vector3(0f, 0.135f, 0.012f) * p.scale; cap.transform.localScale = Vector3.one * p.scale; cap.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
        cap.AddComponent<MeshFilter>().sharedMesh = Saved(Cap(), Dir + "/cap.asset");
        var cloth = new Material(p.looks[0].shader) { name = "cap" };
        cloth.SetVector("_Tint0", new Vector4(0.030f, 0.058f, 0.150f, 1f)); cloth.SetVector("_Tint1", new Vector4(0.55f, 0.58f, 0.62f, 1f)); cloth.SetVector("_Tint2", new Vector4(0.008f, 0.008f, 0.010f, 1f)); cloth.SetFloat("_Cull", 0f);
        cap.AddComponent<MeshRenderer>().sharedMaterial = Saved(cloth, Dir + "/cap.mat");

        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Ped;
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.78f; cc.radius = 0.26f; cc.center = new Vector3(0f, 0.92f, 0f); cc.stepOffset = 0.34f; cc.slopeLimit = 47f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
        go.AddComponent<Officer>().person = p;
        go.SetActive(false);                                    // PoliceForce wakes him up
        var saved = PrefabUtility.SaveAsPrefabAsset(go, OfficerPath);
        Object.DestroyImmediate(go);
        return saved;
    }

    /// A peaked cap around the origin (forehead height): band, wide flat top, visor. Mask colours: r = cloth, g = band, b = visor.
    static Mesh Cap()
    {
        const int n = 20;
        var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
        void Ring(float y, float rx, float rz, float tilt, Color col) { for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; v.Add(new Vector3(Mathf.Sin(a) * rx, y + Mathf.Cos(a) * tilt, Mathf.Cos(a) * rz)); c.Add(col); } }
        void Join(int a, int b) { for (int i = 0; i < n; i++) t.AddRange(new[] { a + i, b + i, a + i + 1, a + i + 1, b + i, b + i + 1 }); }
        Color cloth = new Color(1, 0, 0, 1), band = new Color(0, 1, 0, 1), visor = new Color(0, 0, 1, 1);
        int w = n + 1;
        Ring(0f, 0.092f, 0.112f, 0f, band); Ring(0.030f, 0.094f, 0.114f, 0f, band); Join(w, 0);
        Ring(0.030f, 0.095f, 0.115f, 0f, cloth); Ring(0.072f, 0.128f, 0.146f, 0.012f, cloth); Ring(0.084f, 0.120f, 0.138f, 0.012f, cloth); Ring(0.088f, 0.004f, 0.004f, 0f, cloth);
        Join(w * 3, w * 2); Join(w * 4, w * 3); Join(w * 5, w * 4);
        int s = v.Count;                                        // visor over the forehead
        for (int i = 0; i <= 10; i++)
        {
            float a = Mathf.Lerp(-62f, 62f, i / 10f) * Mathf.Deg2Rad, far = 0.052f * Mathf.Cos(a * 1.4f);
            var inner = new Vector3(Mathf.Sin(a) * 0.092f, 0.004f, Mathf.Cos(a) * 0.112f);
            v.Add(inner); c.Add(visor); v.Add(inner + new Vector3(Mathf.Sin(a) * far, -0.022f * far / 0.052f, Mathf.Cos(a) * far)); c.Add(visor);
            if (i < 10) t.AddRange(new[] { s + i * 2, s + i * 2 + 1, s + i * 2 + 2, s + i * 2 + 2, s + i * 2 + 1, s + i * 2 + 3 });
        }
        var m = new Mesh { name = "cap" };
        m.SetVertices(v); m.SetColors(c); m.SetUVs(0, v.Select(_ => Vector2.zero).ToList()); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Material Plain(string name, string shader, Color colour, Texture2D tex = null)
    {
        var m = new Material(Shader.Find(shader)) { name = name };
        m.SetColor("_BaseColor", colour); if (tex) m.SetTexture("_BaseMap", tex);
        return Saved(m, $"{Dir}/{name}.mat");
    }

    public static Texture2D Picture(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter t && t.maxTextureSize != 1024) { t.maxTextureSize = 1024; t.wrapMode = TextureWrapMode.Clamp; t.mipmapEnabled = true; t.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static GameObject Bar()
    {
        const string lit = "Universal Render Pipeline/Simple Lit", glow = "Universal Render Pipeline/Unlit";
        var go = new GameObject("LightBar"); var bar = go.AddComponent<LightBar>();
        GameObject Box(string n, Vector3 at, Vector3 size, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(b.GetComponent<Collider>());
            b.name = n; b.transform.SetParent(go.transform, false); b.transform.localPosition = at; b.transform.localScale = size;
            var r = b.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return b;
        }
        Box("Foot", new Vector3(0f, 0.02f, 0f), new Vector3(1.06f, 0.05f, 0.24f), Plain("bar_foot", lit, new Color(0.03f, 0.03f, 0.035f)));
        Box("RedOff", new Vector3(-0.35f, 0.085f, 0f), new Vector3(0.34f, 0.09f, 0.21f), Plain("bar_red_off", lit, new Color(0.30f, 0.02f, 0.02f)));
        Box("BlueOff", new Vector3(0.35f, 0.085f, 0f), new Vector3(0.34f, 0.09f, 0.21f), Plain("bar_blue_off", lit, new Color(0.02f, 0.05f, 0.32f)));
        bar.red = Box("Red", new Vector3(-0.35f, 0.086f, 0f), new Vector3(0.36f, 0.105f, 0.225f), Plain("bar_red", glow, new Color(3.2f, 0.12f, 0.08f)));
        bar.blue = Box("Blue", new Vector3(0.35f, 0.086f, 0f), new Vector3(0.36f, 0.105f, 0.225f), Plain("bar_blue", glow, new Color(0.12f, 0.35f, 3.6f)));
        Box("Sign", new Vector3(0f, 0.09f, 0f), new Vector3(0.34f, 0.095f, 0.10f), Plain("bar_sign", lit, new Color(0.85f, 0.87f, 0.9f)));
        var text = Plain("bar_text", lit, Color.white, Picture(Dir + "/patrul.png"));
        foreach (float yaw in new[] { 0f, 180f })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Text"; q.transform.SetParent(go.transform, false); q.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            q.transform.localPosition = q.transform.localRotation * new Vector3(0f, 0.09f, -0.0515f); q.transform.localScale = new Vector3(0.32f, 0.08f, 1f);
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = text; r.shadowCastingMode = ShadowCastingMode.Off;
        }
        bar.red.SetActive(false); bar.blue.SetActive(false);
        var saved = PrefabUtility.SaveAsPrefabAsset(go, BarPath);
        Object.DestroyImmediate(go);
        return saved;
    }
}
