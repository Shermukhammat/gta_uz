using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Turns some of the city's shops into gun shops, car showrooms, repair shops and a police post and hangs a sign over their doors. The hospital
/// exists already, it only gets its own type. The car parks one can buy get a point at their row of parking places, gas stations and charging
/// places come from the table Stations, the starts of the street races from the table Races, the thieves' garages from Thieves.Places.
/// Can run again and again; run it after the city was made new.
public static class CityPlaces
{
    static readonly (float x, float z, PoiType type, string name)[] Wanted =
    {
        (-727.1f, 195.3f, PoiType.GunShop, "Ovchi do‘koni"),      // close to the player's home
        (54.4f, 576.8f, PoiType.GunShop, "Ovchi do‘koni"),
        (333.4f, -440.8f, PoiType.GunShop, "Ovchi do‘koni"),
        (201.3f, 360.9f, PoiType.Police, "Posbonlar"),
        (-684.5f, 76.7f, PoiType.CarDealer, "Avtosalon"),         // close to the player's home, parking places in front of the door
        (800.1f, 184.2f, PoiType.CarDealer, "Avtosalon"),
        (231.4f, 514.0f, PoiType.Repair, Repairs),
    };

    const string Repairs = "Ustaxona";
    /// Small shops that had no name yet, each with a parking place in front of the door. yaw = where the door looks.
    static readonly (float x, float z, float yaw)[] Free =
    {
        (-700.0f, 153.4f, -102f),                                 // 200 m from the player's home, on the way to the showroom
        (-512.5f, -383.6f, 45f),
        (324.3f, -99.7f, 172f),
        (651.0f, -113.7f, -6f),
        (657.9f, -445.0f, 3f),
    };

    public static void Prepare(RoadNetwork roads)
    {
        for (int i = 0; i < roads.pois.Length; i++) if (roads.pois[i].type == PoiType.Service && roads.pois[i].name == "Shifoxona") roads.pois[i].type = PoiType.Hospital;
        foreach (var w in Wanted)
        {
            int best = -1; float d = 9f;
            for (int i = 0; i < roads.pois.Length; i++)
            {
                float away = new Vector2(roads.pois[i].pos.x - w.x, roads.pois[i].pos.z - w.z).sqrMagnitude;
                if (away < d) { d = away; best = i; }
            }
            if (best < 0) { Debug.LogError($"[Places] no shop at {w.x}, {w.z} for {w.type}"); continue; }
            roads.pois[best].type = w.type; roads.pois[best].name = w.name;
        }

        var all = roads.pois.Where(p => p.type != PoiType.CarPark && !(p.type == PoiType.Repair && Free.Any(f => new Vector2(p.pos.x - f.x, p.pos.z - f.z).sqrMagnitude < 9f))).ToList();
        foreach (var f in Free) all.Add(new RoadNetwork.Poi { name = Repairs, type = PoiType.Repair, pos = new Vector3(f.x, Height(roads, f.x, f.z), f.z), yaw = f.yaw });
        foreach (var l in Garages.All)
        {
            if (l.price <= 0 || l.hangar) continue;
            var row = Garages.Row(roads, l);
            if (row.Length < l.places) { Debug.LogError($"[Places] {l.name} has {row.Length} of {l.places} parking places"); continue; }
            Vector3 mid = Vector3.zero; foreach (int i in row) mid += roads.parking[i].pos / row.Length;
            float yaw = roads.parking[row[0]].yaw;                                                   // the noses point away from the lane
            all.Add(new RoadNetwork.Poi { name = l.name, type = PoiType.CarPark, pos = mid - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 3.9f, yaw = yaw + 180f });
        }
        // Gas stations and charging places have their own table; the two the city was built with are in it too.
        all.RemoveAll(p => p.type == PoiType.Fuel || p.type == PoiType.Charge);
        foreach (var s in Stations.All) all.Add(new RoadNetwork.Poi { name = s.Title, type = s.charges ? PoiType.Charge : PoiType.Fuel, pos = s.at, yaw = s.yaw });
        all.RemoveAll(p => p.type == PoiType.Race); var starts = Races.Places(roads); all.AddRange(starts);
        if (starts.Count < Races.All.Length) Debug.LogError($"[Places] {starts.Count} of {Races.All.Length} street races have a way through these streets");
        all.RemoveAll(p => p.type == PoiType.Thieves);
        foreach (var y in Thieves.Places) all.Add(new RoadNetwork.Poi { name = Thieves.Name, type = PoiType.Thieves, pos = y.at, yaw = y.yaw });
        roads.pois = all.ToArray();
        foreach (var p in roads.pois) if (p.type == PoiType.Repair && RepairShop.Bay(roads, p) < 0) Debug.LogError($"[Places] no parking place in front of the repair shop at {p.pos}");
        EditorUtility.SetDirty(roads);
    }

    /// The ground beside the nearest parking place: the pavement is a kerb higher.
    static float Height(RoadNetwork roads, float x, float z)
    {
        float best = 1e9f, y = 0f;
        foreach (var k in roads.parking) { float d = new Vector2(k.pos.x - x, k.pos.z - z).sqrMagnitude; if (d < best) { best = d; y = k.pos.y; } }
        return y + 0.15f;
    }

    public static void Signs(RoadNetwork roads, Transform parent)
    {
        Physics.SyncTransforms();
        foreach (var p in roads.pois.Where(p => p.type is PoiType.GunShop or PoiType.CarDealer or PoiType.Police or PoiType.Repair))
        {
            string id = p.type switch { PoiType.GunShop => "sign_guns", PoiType.CarDealer => "sign_dealer", PoiType.Repair => "sign_repair", _ => "sign_police" }, path = $"Assets/World/Signs/{id}";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path + ".mat"); }
            m.SetTexture("_BaseMap", PoliceBuilder.Picture(path + ".png")); m.SetColor("_BaseColor", Color.white * 0.9f); EditorUtility.SetDirty(m);

            // The wall behind the door.
            Quaternion q = Quaternion.Euler(0f, p.yaw, 0f); Vector3 f = q * Vector3.forward, at = p.pos + Vector3.up * 3.15f;
            bool wall = false;
            foreach (float side in new[] { 0f, 180f, 90f, 270f })
            {
                Vector3 to = Quaternion.Euler(0f, p.yaw + side, 0f) * -Vector3.forward;
                if (!Physics.Raycast(at - to * 0.5f, to, out var hit, 6f, Layers.StaticMask, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.3f) continue;
                f = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized; at = hit.point; wall = true; break;
            }
            Debug.Log($"[Places] {p.name} at {p.pos}: sign {(wall ? "on the wall" : "FREE")} at {at}");
            var b = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(b.GetComponent<Collider>());
            b.name = id; b.transform.SetParent(parent, false);
            b.transform.SetPositionAndRotation(at + f * 0.30f + Vector3.up * 1.2f, Quaternion.LookRotation(-f)); b.transform.localScale = new Vector3(5.6f, 1.05f, 1f);
            var r = b.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
