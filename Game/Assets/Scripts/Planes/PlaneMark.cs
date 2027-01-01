using UnityEngine;
using UnityEngine.UI;

/// The airport, the air base and the player's own hangar on the small map and the big map: the land around the city, the runways and the roads there.
public static class PlaneMark
{
    static bool Is(PoiType t) => t == PoiType.Airport || t == PoiType.AirBase || t == PoiType.Hangar;

    /// On a map in metres. Everything follows from the gate of the field (see AirfieldBuilder: the place is 20 m inside the gate).
    public static void Fields(RectTransform metres, RoadNetwork roads)
    {
        if (!roads || metres.Find("Land")) return;
        // the same colours as at the edge of the city's picture (World/radar.png), and the canal goes on where it leaves the picture
        var land = Ui.Box(metres, "Land", Ui.Center, Vector2.zero, new Vector2(14000, 14000)); Fill(land, new Color32(206, 208, 172, 255)); land.SetAsFirstSibling();
        int at = 1;
        foreach (var (from, lean) in new[] { (new Vector2(-339f, 1020f), 1.8f), (new Vector2(-330f, -1020f), 176.7f) })
        {
            var canal = Ui.Box(metres, "Canal", Ui.Center, from, new Vector2(17f, 6000f), new Vector2(0.5f, 0f)); canal.localRotation = Quaternion.Euler(0f, 0f, lean); Fill(canal, new Color32(110, 170, 212, 255)); canal.SetSiblingIndex(at++);
        }
        foreach (var p in roads.pois)
        {
            if (!Is(p.type)) continue;
            var f = Ui.Box(metres, p.name + " field", Ui.Center, new Vector2(p.pos.x, p.pos.z), Vector2.zero);
            f.localRotation = Quaternion.Euler(0f, 0f, -p.yaw); f.SetSiblingIndex(at++);                          // y = towards the city
            void Part(float x, float y, float w, float h, Color c) => Fill(Ui.Box(f, "Part", Ui.Center, new Vector2(x, y), new Vector2(w, h)), c);
            // the road from the gate to the ring road lies partly on the city's picture
            float far = p.type == PoiType.Airport ? 290f : p.type == PoiType.AirBase ? 255f : 168f; var map = metres.Find("Map");
            foreach (var (w, c) in new[] { (17f, new Color32(150, 146, 136, 255)), (13f, new Color32(255, 255, 255, 255)) })
            {
                var road = Ui.Box(metres, "Road", Ui.Center, f.anchoredPosition, new Vector2(w, far), new Vector2(0.5f, 0f)); road.localRotation = f.localRotation; Fill(road, c);
                if (map) road.SetSiblingIndex(map.GetSiblingIndex() + (w < 15f ? 2 : 1));
            }
            Color stone = new Color(0.78f, 0.78f, 0.77f), dark = new Color(0.42f, 0.44f, 0.47f);
            if (p.type == PoiType.Hangar)                                                                         // HangarBuilder: one runway, the hall before it
            {
                Part(0f, -75f, 960f, 190f, new Color(0.80f, 0.85f, 0.72f)); Part(0f, -90f, 96f, 58f, stone); Part(0f, -13f, 80f, 34f, stone);
                Part(0f, -137f, 900f, 30f, dark); Part(0f, -46f, 66f, 32f, new Color(0.95f, 0.62f, 0.36f));
                continue;
            }
            Part(0f, -150f, 1240f, 340f, new Color(0.80f, 0.85f, 0.72f)); Part(0f, -104f, p.type == PoiType.Airport ? 350f : 270f, 112f, stone);
            Part(0f, -170f, 1082f, 20f, stone); Part(-530f, -205f, 22f, 70f, stone); Part(530f, -205f, 22f, 70f, stone); Part(0f, -205f, 22f, 70f, stone);
            Part(0f, -240f, 1100f, 45f, dark);
        }
    }

    static void Fill(RectTransform on, Color c) { var i = on.gameObject.AddComponent<RawImage>(); i.color = c; i.raycastTarget = false; }
}
