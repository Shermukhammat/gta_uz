using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Builds the whole city from the plan in Core/CityPlan.cs. Batch methods (Tools/unity.ps1 -Method ...):
///   CityBuilder.BuildAll     everything: roads, blocks, meshes, scene, light, radar picture
///   CityBuilder.BuildRoads   only Data/City/Roads.asset
public static partial class CityBuilder
{
    public const string DataDir = "Assets/Data/City";
    public const string WorldDir = "Assets/World";
    public const string ScenePath = "Assets/Scenes/City.unity";

    static StreetGraph graph;
    static RoadNetwork net;
    static NetworkBuilder netBuilder;

    [MenuItem("City/Roads only")]
    public static void BuildRoads()
    {
        MakeNetwork();
        SaveNetwork();
        Share();
    }

    static void MakeNetwork()
    {
        graph = StreetGraph.Build();
        Debug.Log("[City] " + graph.Report().Trim());
        Directory.CreateDirectory(DataDir);
        net = AssetDatabase.LoadAssetAtPath<RoadNetwork>(DataDir + "/Roads.asset");
        if (!net) { net = ScriptableObject.CreateInstance<RoadNetwork>(); AssetDatabase.CreateAsset(net, DataDir + "/Roads.asset"); }
        netBuilder = new NetworkBuilder(graph, net);
        netBuilder.Build();
        NetworkExtras.Spawn(graph, net);
        NetworkExtras.Places(net, HomeSite.Find(graph));
        NetworkExtras.KerbParking(graph, net, new List<RoadNetwork.ParkingSpot>(), null);
    }

    static void SaveNetwork()
    {
        var bad = NetworkCheck.Run(net);
        foreach (var b in bad) Debug.LogError("[City] road check: " + b);
        EditorUtility.SetDirty(net);
        AssetDatabase.SaveAssets();
        Debug.Log($"[City] Roads.asset: {net.lanes.Length} lanes, {net.junctions.Length} junctions, {net.walk.Length} walk nodes, {net.crosswalks.Length} crossings, {net.parking.Length} parking places, {net.pois.Length} places, {bad.Count} problems");
    }

    /// Copy for the traffic task.
    static void Share()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../share"));
        Directory.CreateDirectory(dir);
        foreach (string ext in new[] { "", ".meta" }) File.Copy(DataDir + "/Roads.asset" + ext, Path.Combine(dir, "Roads.asset" + ext), true);
    }
}
