using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Turns some of the city's shops into gun shops, car showrooms and a police post and hangs a sign over their doors. The hospital
/// exists already, it only gets its own type. Can run again and again; run it after the city was made new.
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
        EditorUtility.SetDirty(roads);
    }

    public static void Signs(RoadNetwork roads, Transform parent)
    {
        Physics.SyncTransforms();
        foreach (var p in roads.pois.Where(p => p.type == PoiType.GunShop || p.type == PoiType.CarDealer || p.type == PoiType.Police))
        {
            string id = p.type == PoiType.GunShop ? "sign_guns" : p.type == PoiType.CarDealer ? "sign_dealer" : "sign_police", path = $"Assets/World/Signs/{id}";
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
