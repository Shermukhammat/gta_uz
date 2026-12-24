using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes all people from Blender/people/export/people.bin and Assets/People/Textures:
/// meshes with three LODs and 2 bone weights, animation clips, one small animator, materials and prefabs.
/// The skeleton is the same for everybody, so every clip fits everybody. Run after exporting from Python.
public static class PeopleBuilder
{
    const string Source = "../Blender/people/export/people.bin";
    const string Root = "Assets/People";

    class Kind
    {
        public string id, walk; public float scale, height, share, pace; public bool female, child;
        public List<Vector4[]> looks = new List<Vector4[]>(); public Vector3[] joints; public Vector3 eye; public Mesh[] lods;
    }

    [MenuItem("UZ/Life/0. Build people (models, clips, prefabs)")]
    public static void BuildAll()
    {
        foreach (var d in new[] { "Meshes", "Animations", "Materials", "Prefabs" }) Directory.CreateDirectory($"{Root}/{d}");
        AssetDatabase.Refresh();
        using var r = new BinaryReader(File.OpenRead(Source));
        if (new string(r.ReadChars(4)) != "UZP2") throw new IOException("not a people file: " + Source);
        int n = r.ReadInt32();
        var bones = new string[n]; var parents = new int[n];
        for (int i = 0; i < n; i++) { bones[i] = Text(r); parents[i] = r.ReadInt32(); }
        var paths = new string[n];
        for (int i = 0; i < n; i++) paths[i] = parents[i] < 0 ? bones[i] : paths[parents[i]] + "/" + bones[i];

        var kinds = new List<Kind>();
        AssetDatabase.StartAssetEditing();
        try
        {
            int people = r.ReadInt32();
            for (int i = 0; i < people; i++) kinds.Add(ReadKind(r, n));
        }
        finally { AssetDatabase.StopAssetEditing(); }
        foreach (var k in kinds) for (int l = 0; l < k.lods.Length; l++) k.lods[l] = AssetDatabase.LoadAssetAtPath<Mesh>($"{Root}/Meshes/{k.id}_lod{l}.asset");
        var clips = new Dictionary<string, AnimationClip>(); var speeds = new Dictionary<string, float>();
        int count = r.ReadInt32();
        for (int i = 0; i < count; i++) { var c = ReadClip(r, paths, out float v); clips[c.name] = c; speeds[c.name] = v; }
        AssetDatabase.SaveAssets();

        var walk = Controller("Person", clips, "Walk"); var controllers = new Dictionary<string, RuntimeAnimatorController> { ["Walk"] = walk };
        foreach (var w in new[] { "WalkF", "WalkOld" })
        {
            string path = $"{Root}/Animations/Person{w.Substring(4)}.overrideController";
            AssetDatabase.DeleteAsset(path);
            var o = new AnimatorOverrideController(walk) { name = "Person" + w.Substring(4) };
            o["Walk"] = clips[w];
            if (w == "WalkF") o["Idle"] = clips["IdleF"];
            AssetDatabase.CreateAsset(o, path); controllers[w] = o;
        }
        kinds.RemoveAll(k => k.child);                                                  // people can be shot at in this game: only grown-ups
        foreach (var k in kinds) Prefab(k, bones, parents, controllers[k.walk], clips, speeds);
        AssetDatabase.SaveAssets();
        LifePrefabs.BuildAll();
        Debug.Log($"[Life] {kinds.Count} people, triangles {string.Join(", ", kinds.Select(k => k.id + " " + string.Join("/", k.lods.Select(m => m.triangles.Length / 3))))}");
    }

    static string Text(BinaryReader r) => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
    static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    static Kind ReadKind(BinaryReader r, int bones)
    {
        var k = new Kind { id = Text(r), scale = r.ReadSingle(), height = r.ReadSingle(), share = r.ReadSingle(), pace = r.ReadSingle(), female = r.ReadByte() > 0, child = r.ReadByte() > 0 };
        k.walk = Text(r);
        int looks = r.ReadInt32();
        // The atlas holds light grey cloth; the tint turns that grey into the wanted colour.
        float[] grey = { 205f / 255f, 195f / 255f, 165f / 255f };
        for (int i = 0; i < looks; i++)
        {
            var t = new Vector4[3];
            for (int j = 0; j < 3; j++)
            {
                Color c = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).linear;
                float g = Mathf.GammaToLinearSpace(grey[j]);
                t[j] = new Vector4(c.r / g, c.g / g, c.b / g, 1f);
            }
            k.looks.Add(t);
        }
        k.joints = new Vector3[bones];
        for (int i = 0; i < bones; i++) k.joints[i] = V3(r);
        k.eye = V3(r);
        k.lods = new Mesh[r.ReadInt32()];
        for (int l = 0; l < k.lods.Length; l++)
        {
            int n = r.ReadInt32(), ni = r.ReadInt32(), headPart = r.ReadInt32();          // the last headPart indices are head and hair
            var v = new Vector3[n]; var nm = new Vector3[n]; var uv = new Vector2[n]; var c = new Color32[n]; var tri = new int[ni];
            for (int i = 0; i < n; i++) v[i] = V3(r);
            for (int i = 0; i < n; i++) nm[i] = V3(r);
            for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) c[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            var ids = r.ReadBytes(n * 2); var w = new float[n];
            for (int i = 0; i < n; i++) w[i] = r.ReadSingle();
            for (int i = 0; i < ni; i++) tri[i] = r.ReadUInt16();
            var m = new Mesh { name = $"{k.id}_lod{l}" };
            m.SetVertices(v); m.SetNormals(nm); m.SetUVs(0, uv); m.SetColors(c);
            if (headPart > 0) { m.subMeshCount = 2; m.SetTriangles(tri.Take(ni - headPart).ToArray(), 0); m.SetTriangles(tri.Skip(ni - headPart).ToArray(), 1); }
            else m.SetTriangles(tri, 0);
            using var per = new NativeArray<byte>(Enumerable.Repeat((byte)2, n).ToArray(), Allocator.Temp);
            using var weights = new NativeArray<BoneWeight1>(Enumerable.Range(0, n * 2).Select(i => new BoneWeight1 { boneIndex = ids[i], weight = i % 2 == 0 ? w[i / 2] : 1f - w[i / 2] }).ToArray(), Allocator.Temp);
            m.SetBoneWeights(per, weights);
            m.bindposes = k.joints.Select(j => Matrix4x4.Translate(-j)).ToArray();
            m.RecalculateBounds();
            m.Optimize();
            Save(m, $"{Root}/Meshes/{m.name}.asset");
            k.lods[l] = m;
        }
        return k;
    }

    /// Keeps the GUID of an existing asset, so prefabs stay linked.
    static void Save(Object o, string path)
    {
        var old = AssetDatabase.LoadMainAssetAtPath(path);
        if (old && old.GetType() == o.GetType()) { string name = o.name; EditorUtility.CopySerialized(o, old); old.name = name; EditorUtility.SetDirty(old); }
        else AssetDatabase.CreateAsset(o, path);
    }

    static AnimationClip ReadClip(BinaryReader r, string[] paths, out float speed)
    {
        string name = Text(r); bool loop = r.ReadByte() > 0; speed = r.ReadSingle();
        int n = r.ReadInt32(), b = paths.Length;
        var q = new float[n, b, 4]; var p = new float[n, 3];
        for (int t = 0; t < n; t++) for (int i = 0; i < b; i++) for (int c = 0; c < 4; c++) q[t, i, c] = r.ReadSingle();
        for (int t = 0; t < n; t++) for (int c = 0; c < 3; c++) p[t, c] = r.ReadSingle();
        var clip = new AnimationClip { name = name, frameRate = 30f };
        int step = n > 75 ? 3 : n > 45 ? 2 : 1;                                          // slow clips need fewer keys
        var bind = new List<EditorCurveBinding>(); var curves = new List<AnimationCurve>();
        for (int i = 0; i < b; i++)
        {
            // same half of the sphere all the way
            for (int t = 1; t < n; t++)
            {
                float d = 0f; for (int c = 0; c < 4; c++) d += q[t, i, c] * q[t - 1, i, c];
                if (d < 0f) for (int c = 0; c < 4; c++) q[t, i, c] = -q[t, i, c];
            }
            for (int c = 0; c < 4; c++)
            {
                int ii = i, cc = c;
                bind.Add(EditorCurveBinding.FloatCurve(paths[i], typeof(Transform), "m_LocalRotation." + "xyzw"[c]));
                curves.Add(Curve(t => q[t, ii, cc], n, step, loop, 0.0006f));
            }
        }
        for (int c = 0; c < 3; c++)
        {
            int cc = c;
            bind.Add(EditorCurveBinding.FloatCurve(paths[0], typeof(Transform), "m_LocalPosition." + "xyz"[c]));
            curves.Add(Curve(t => p[t, cc], n, step, loop, 0.0008f));
        }
        AnimationUtility.SetEditorCurves(clip, bind.ToArray(), curves.ToArray());
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = loop; s.loopBlend = false; s.stopTime = (loop ? n : n - 1) / 30f;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        string path = $"{Root}/Animations/{name}.anim";
        Save(clip, path);
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }

    static AnimationCurve Curve(System.Func<int, float> f, int n, int step, bool loop, float flat)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        for (int t = 0; t < n; t++) { lo = Mathf.Min(lo, f(t)); hi = Mathf.Max(hi, f(t)); }
        if (hi - lo < flat) return new AnimationCurve(new Keyframe(0f, (lo + hi) * 0.5f, 0f, 0f));
        float At(int t) => f(loop ? ((t % n) + n) % n : Mathf.Clamp(t, 0, n - 1));
        int end = loop ? n : n - 1;
        var times = new List<int>();
        for (int t = 0; t < end; t += step) times.Add(t);
        if (end - times[times.Count - 1] < Mathf.Max(1, step / 2) && times.Count > 1) times.RemoveAt(times.Count - 1);
        times.Add(end);
        var keys = new Keyframe[times.Count];
        for (int i = 0; i < keys.Length; i++)
        {
            int t = times[i];
            float slope = loop || (t > 0 && t < end) ? (At(t + 1) - At(t - 1)) * 15f : t == 0 ? (At(1) - At(0)) * 30f : (At(end) - At(end - 1)) * 30f;
            keys[i] = new Keyframe(t / 30f, At(t), slope, slope);
        }
        return new AnimationCurve(keys);
    }

    static AnimatorController Controller(string name, Dictionary<string, AnimationClip> clips, string walk)
    {
        string path = $"{Root}/Animations/{name}.controller";
        AssetDatabase.DeleteAsset(path);
        var c = AnimatorController.CreateAnimatorControllerAtPath(path);
        c.AddParameter(new AnimatorControllerParameter { name = "Run", type = AnimatorControllerParameterType.Float });
        c.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        var m = c.layers[0].stateMachine;
        foreach (var a in System.Enum.GetNames(typeof(PersonAction)))
        {
            var s = m.AddState(a);
            s.writeDefaultValues = false;
            if (a != "Move") { s.motion = clips[a]; if (a == "Idle") m.defaultState = s; continue; }
            var tree = new BlendTree { name = "Move", blendParameter = "Run", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, c);
            tree.AddChild(clips[walk], 0f); tree.AddChild(clips["Run"], 1f);
            s.motion = tree; s.speedParameterActive = true; s.speedParameter = "Rate";
        }
        EditorUtility.SetDirty(c);
        return c;
    }

    static Material Mat(Kind k, int look, bool cutout, Texture2D tex)
    {
        string path = $"{Root}/Materials/{k.id}_{look}{(cutout ? "" : "_far")}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("UZ/Person")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("UZ/Person");
        m.SetTexture("_BaseMap", tex);
        for (int i = 0; i < 3; i++) m.SetVector("_Tint" + i, k.looks[look][i]);
        m.SetFloat("_Cutout", cutout ? 1f : 0f); m.SetFloat("_Cull", 0f);
        if (cutout) m.EnableKeyword("_CUTOUT"); else m.DisableKeyword("_CUTOUT");
        m.enableInstancing = false;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material HeadShadow()
    {
        string path = $"{Root}/Materials/HeadShadow.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("UZ/PersonShadow")); AssetDatabase.CreateAsset(m, path); }
        return m;
    }

    static Texture2D Atlas(string id)
    {
        string path = $"{Root}/Textures/{id}.png";
        if (AssetImporter.GetAtPath(path) is TextureImporter t)
        {
            var a = new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 };
            var now = t.GetPlatformTextureSettings("Android");
            if (!now.overridden || now.format != a.format || t.anisoLevel != 2 || t.alphaIsTransparency)
            {
                t.maxTextureSize = 1024; t.mipmapEnabled = true; t.sRGBTexture = true; t.isReadable = false; t.anisoLevel = 2; t.alphaIsTransparency = false; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.42f; t.wrapMode = TextureWrapMode.Clamp;
                t.SetPlatformTextureSettings(a); t.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Prefab(Kind k, string[] bones, int[] parents, RuntimeAnimatorController controller, Dictionary<string, AnimationClip> clips, Dictionary<string, float> speeds)
    {
        var tex = Atlas(k.id);
        var root = new GameObject(k.id) { layer = Layers.Ped };
        var model = new GameObject("Model") { layer = Layers.Ped }.transform; model.SetParent(root.transform, false); model.localScale = Vector3.one * k.scale;
        var t = new Transform[bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            t[i] = new GameObject(bones[i]) { layer = Layers.Ped }.transform;
            t[i].SetParent(parents[i] < 0 ? model : t[parents[i]], false);
            t[i].localPosition = parents[i] < 0 ? k.joints[i] : k.joints[i] - k.joints[parents[i]];
        }
        var p = root.AddComponent<Person>();
        p.looks = new Material[k.looks.Count * 2];
        for (int i = 0; i < k.looks.Count; i++) { p.looks[i * 2] = Mat(k, i, true, tex); p.looks[i * 2 + 1] = Mat(k, i, false, tex); }
        p.renderers = new Renderer[k.lods.Length];
        var lods = new LOD[k.lods.Length];
        float[] until = { 0.125f, 0.040f, 0.0145f };                                    // about 13 m, 40 m, 110 m at normal quality
        for (int i = 0; i < k.lods.Length; i++)
        {
            var g = new GameObject("LOD" + i) { layer = Layers.Ped }; g.transform.SetParent(model, false);
            var s = g.AddComponent<SkinnedMeshRenderer>();
            s.sharedMesh = k.lods[i]; s.bones = t; s.rootBone = model; s.quality = SkinQuality.Bone2;
            s.localBounds = new Bounds(new Vector3(0f, 0.85f, 0f), new Vector3(1.9f, 2.1f, 2.6f));
            s.sharedMaterial = p.looks[i == 0 ? 0 : 1];
            if (k.lods[i].subMeshCount > 1) { p.headHidden = HeadShadow(); s.sharedMaterials = new[] { p.looks[0], p.looks[0] }; }
            s.shadowCastingMode = i < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off; s.receiveShadows = i < 2;
            s.updateWhenOffscreen = false; s.skinnedMotionVectors = false; s.reflectionProbeUsage = ReflectionProbeUsage.Off; s.lightProbeUsage = LightProbeUsage.BlendProbes;
            p.renderers[i] = s; lods[i] = new LOD(until[i], new Renderer[] { s });
        }
        p.lod = root.AddComponent<LODGroup>(); p.lod.SetLODs(lods); p.lod.localReferencePoint = new Vector3(0f, k.height * 0.5f, 0f); p.lod.size = k.height;
        var an = model.gameObject.AddComponent<Animator>();
        an.runtimeAnimatorController = controller; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms; an.updateMode = AnimatorUpdateMode.Normal;
        p.animator = an;
        p.capsule = root.AddComponent<CapsuleCollider>(); p.capsule.height = k.height; p.capsule.radius = 0.24f * Mathf.Lerp(0.8f, 1f, k.scale); p.capsule.center = new Vector3(0f, k.height * 0.5f, 0f); p.capsule.enabled = false;
        int B(string name) => System.Array.IndexOf(bones, name);
        p.head = t[B("Head")]; p.eye = k.eye * k.scale; p.height = k.height;
        p.armL = new[] { t[B("UpperArmL")], t[B("ForeArmL")], t[B("HandL")] }; p.armR = new[] { t[B("UpperArmR")], t[B("ForeArmR")], t[B("HandR")] };
        p.share = k.share; p.scale = k.scale; p.pace = k.pace; p.female = k.female; p.child = k.child;
        p.walkSpeed = speeds[k.walk]; p.walkCycle = clips[k.walk].length; p.runSpeed = speeds["Run"]; p.runCycle = clips["Run"].length;
        PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{k.id}.prefab");
        Object.DestroyImmediate(root);
    }
}
