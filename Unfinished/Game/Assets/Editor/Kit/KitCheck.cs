using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

/// Checks for the phone, without a phone: the kit shaders must compile for Vulkan and OpenGL ES 3, and the texture memory is added up.
///   Tools/unity.ps1 -Method KitCheck.Run
public static class KitCheck
{
    static readonly string[] Shaders = { "UZ/KitBuilding", "UZ/KitFoliage", "UZ/SignalLamp" };
    static readonly string[][] Keywords =
    {
        new string[0], new[] { "_MAIN_LIGHT_SHADOWS" }, new[] { "_MAIN_LIGHT_SHADOWS", "_SHADOWS_SOFT", "FOG_LINEAR" },
        new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "FOG_EXP2", "INSTANCING_ON" }
    };

    [MenuItem("UZ Drive/Kit/Check for the phone")]
    public static void Run()
    {
        foreach (var name in Shaders)
        {
            var sub = ShaderUtil.GetShaderData(Shader.Find(name)).GetSubshader(0);
            int good = 0, bad = 0;
            for (int p = 0; p < sub.PassCount; p++)
                foreach (var api in new[] { ShaderCompilerPlatform.Vulkan, ShaderCompilerPlatform.GLES3x })
                    foreach (var keys in Keywords)
                        foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                        {
                            var r = sub.GetPass(p).CompileVariant(stage, keys, api, BuildTarget.Android);
                            if (r.Success) { good++; continue; }
                            bad++;
                            Debug.LogError($"[KitCheck] {name} pass {p} {api} {stage} {string.Join(" ", keys)}: {string.Join(" | ", r.Messages.Select(m => m.message))}");
                        }
            Debug.Log($"[KitCheck] {name}: {good} phone variants compile, {bad} fail");
        }

        var size = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil")?.GetMethod("GetStorageMemorySizeLong", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        long sum = 0;
        foreach (var file in Directory.GetFiles($"{KitAssets.Root}/Textures", "*.png"))
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(file.Replace('\\', '/'));
            long b = size != null && t ? (long)size.Invoke(null, new object[] { t }) : 0;
            sum += b;
            if (t) Debug.Log($"[KitCheck] {t.name} {t.width} x {t.height} {t.format} {b / 1048576f:0.0} MB");
        }
        Debug.Log($"[KitCheck] textures together {sum / 1048576f:0.0} MB for {EditorUserBuildSettings.activeBuildTarget}");
    }
}
