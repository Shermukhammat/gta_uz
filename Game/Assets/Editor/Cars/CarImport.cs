using UnityEditor;
using UnityEngine;

/// Import settings for everything in Assets/Cars/Models: exact normals, no compression on the mesh
/// (it dents glossy paint), ASTC textures, no materials or animation from the FBX.
public class CarImport : AssetPostprocessor
{
    public const string Folder = "Assets/Cars/Models/";
    bool Mine => assetPath.StartsWith(Folder);

    void OnPreprocessModel()
    {
        if (!Mine) return;
        var m = (ModelImporter)assetImporter;
        m.materialImportMode = ModelImporterMaterialImportMode.None;
        m.importAnimation = m.importCameras = m.importLights = m.importVisibility = m.importBlendShapes = m.importConstraints = false;
        m.animationType = ModelImporterAnimationType.None;
        m.bakeAxisConversion = false;           // Blender already writes the car facing +Z
        m.useFileScale = true; m.globalScale = 1f;
        m.importNormals = ModelImporterNormals.Import;
        m.importTangents = ModelImporterTangents.None;
        m.meshCompression = ModelImporterMeshCompression.Off;
        m.isReadable = false; m.weldVertices = true; m.keepQuads = false;
        m.preserveHierarchy = true; m.sortHierarchyByName = false;
        m.generateSecondaryUV = false; m.addCollider = false;
    }

    void OnPreprocessTexture()
    {
        if (!Mine) return;
        var t = (TextureImporter)assetImporter;
        bool mask = assetPath.EndsWith("_mask.png");
        t.textureType = TextureImporterType.Default;
        t.sRGBTexture = !mask;
        t.alphaSource = mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        t.alphaIsTransparency = false;
        t.mipmapEnabled = true; t.streamingMipmaps = true; t.anisoLevel = 4;
        t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
        t.maxTextureSize = 1024;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_5x5, compressionQuality = 100
        });
    }
}
