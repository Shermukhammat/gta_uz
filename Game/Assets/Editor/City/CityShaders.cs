using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

/// Compiles the shaders of the city for the graphics interfaces of Android phones, so mistakes show up on the laptop:
///   Tools/unity.ps1 -Method CityShaders.Check
public static class CityShaders
{
    public static void Check()
    {
        int bad = 0, done = 0;
        foreach (string name in new[] { "UZ/Ground", "UZ/Sky", "UZ/Water", "UZ/KitBuilding", "UZ/KitFoliage", "UZ/SignalLamp" })
        {
            var shader = Shader.Find(name); if (!shader) { Debug.LogError("[City] no shader " + name); bad++; continue; }
            var data = ShaderUtil.GetShaderData(shader).GetSubshader(0);
            for (int p = 0; p < data.PassCount; p++)
            {
                var pass = data.GetPass(p);
                foreach (var keys in new[] { new string[0], new[] { "_MAIN_LIGHT_SHADOWS", "FOG_EXP2" }, new[] { "_MAIN_LIGHT_SHADOWS", "_SHADOWS_SOFT", "FOG_EXP2", "INSTANCING_ON" } })
                    foreach (var platform in new[] { ShaderCompilerPlatform.Vulkan, ShaderCompilerPlatform.GLES3x })
                        foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                        {
                            var r = pass.CompileVariant(stage, keys, platform, BuildTarget.Android); done++;
                            foreach (var m in r.Messages) if (m.severity == ShaderCompilerMessageSeverity.Error) { Debug.LogError($"[City] {name} / {pass.Name} / {platform} / {stage}: {m.message} (line {m.line})"); bad++; }
                            if (!r.Success && r.Messages.Length == 0) { Debug.LogError($"[City] {name} / {pass.Name} / {platform} / {stage} failed"); bad++; }
                        }
            }
        }
        Debug.Log($"[City] shaders: {done} variants for Android compiled, {bad} problems");
        if (bad > 0) EditorApplication.Exit(1);
    }
}
