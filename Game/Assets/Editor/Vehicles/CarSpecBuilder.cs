using System.IO;
using UnityEditor;
using UnityEngine;

/// Writes the CarSpec assets in Assets/Data/Cars from CarSpecLibrary. Keeps the prefab link of an asset that exists.
///   Tools/unity.ps1 -Method CarSpecBuilder.BuildAll
public static class CarSpecBuilder
{
    public const string Folder = "Assets/Data/Cars";

    [MenuItem("UZ/Cars/Write car specs")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Folder);
        foreach (string id in CarSpecLibrary.Ids)
        {
            string path = $"{Folder}/{id}.asset";
            var s = AssetDatabase.LoadAssetAtPath<CarSpec>(path);
            bool isNew = !s;
            if (isNew) s = ScriptableObject.CreateInstance<CarSpec>();
            CarSpecLibrary.Fill(s, id);
            if (!s.prefab) s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");
            if (isNew) AssetDatabase.CreateAsset(s, path); else EditorUtility.SetDirty(s);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Cars] {CarSpecLibrary.Ids.Length} specs in {Folder}");
    }

    public static CarSpec Load(string id) => AssetDatabase.LoadAssetAtPath<CarSpec>($"{Folder}/{id}.asset");
}
