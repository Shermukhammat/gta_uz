using UnityEngine;
using UnityEngine.UI;

/// The airport, the air base and the player's own hangar on the small map and the big map: the land around the city, the runways, the roads there
/// and a plane as icon.
[RequireComponent(typeof(CanvasRenderer))]
public class PlaneMark : MaskableGraphic
{
    static bool Is(PoiType t) => t == PoiType.Airport || t == PoiType.AirBase || t == PoiType.Hangar;

    /// Draws a plane into this mark if the place is an airfield.
    public static bool On(RectTransform mark, PoiType type, float size)
    {
        if (!Is(type)) return false;
        var g = Ui.Box(mark, "Plane", Ui.Center, Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<PlaneMark>();
        g.raycastTarget = false; g.color = type == PoiType.AirBase ? new Color(0.62f, 0.86f, 0.42f) : type == PoiType.Hangar ? new Color(1f, 0.60f, 0.26f) : new Color(0.45f, 0.78f, 1f);
        return true;
    }

    /// On a map in metres. Everything follows from the gate of the field (see AirfieldBuilder: the place is 20 m inside the gate).
    public static void Fields(RectTransform metres, RoadNetwork roads)
    {
        if (!roads || metres.Find("Land")) return;
        var land = Ui.Box(metres, "Land", Ui.Center, Vector2.zero, new Vector2(14000, 14000)); Fill(land, new Color(0.90f, 0.89f, 0.84f)); land.SetAsFirstSibling();
        int at = 1;
        foreach (var p in roads.pois)
        {
            if (!Is(p.type)) continue;
            var f = Ui.Box(metres, p.name + " field", Ui.Center, new Vector2(p.pos.x, p.pos.z), Vector2.zero);
            f.localRotation = Quaternion.Euler(0f, 0f, -p.yaw); f.SetSiblingIndex(at++);                          // y = towards the city
            void Part(float x, float y, float w, float h, Color c) => Fill(Ui.Box(f, "Part", Ui.Center, new Vector2(x, y), new Vector2(w, h)), c);
            Color stone = new Color(0.78f, 0.78f, 0.77f), dark = new Color(0.42f, 0.44f, 0.47f);
            if (p.type == PoiType.Hangar)                                                                         // HangarBuilder: one runway, the hall before it
            {
                Part(0f, 87f, 14f, 168f, Color.white); Part(0f, -75f, 960f, 190f, new Color(0.80f, 0.85f, 0.72f)); Part(0f, -90f, 96f, 58f, stone); Part(0f, -13f, 80f, 34f, stone);
                Part(0f, -137f, 900f, 30f, dark); Part(0f, -46f, 66f, 32f, new Color(0.95f, 0.62f, 0.36f));
                continue;
            }
            Part(0f, 160f, 14f, 300f, Color.white);
            Part(0f, -150f, 1240f, 340f, new Color(0.80f, 0.85f, 0.72f)); Part(0f, -104f, p.type == PoiType.Airport ? 350f : 270f, 112f, stone);
            Part(0f, -170f, 1082f, 20f, stone); Part(-530f, -205f, 22f, 70f, stone); Part(530f, -205f, 22f, 70f, stone); Part(0f, -205f, 22f, 70f, stone);
            Part(0f, -240f, 1100f, 45f, dark);
        }
    }

    static void Fill(RectTransform on, Color c) { var i = on.gameObject.AddComponent<RawImage>(); i.color = c; i.raycastTarget = false; }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float s = rectTransform.rect.width * 0.5f;
        void Quad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            int n = vh.currentVertCount; var v = UIVertex.simpleVert; v.color = color;
            v.position = new Vector3(ax, ay) * s; vh.AddVert(v); v.position = new Vector3(bx, by) * s; vh.AddVert(v); v.position = new Vector3(cx, cy) * s; vh.AddVert(v); v.position = new Vector3(dx, dy) * s; vh.AddVert(v);
            vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3);
        }
        Quad(-0.12f, -0.85f, -0.12f, 0.65f, 0.12f, 0.65f, 0.12f, -0.85f); Quad(-0.12f, 0.65f, 0f, 1f, 0f, 1f, 0.12f, 0.65f);      // body and nose
        for (int k = -1; k <= 1; k += 2) { Quad(0f, 0.35f, k, -0.25f, k, -0.45f, 0f, -0.12f); Quad(0f, -0.5f, k * 0.42f, -0.82f, k * 0.42f, -0.98f, 0f, -0.82f); }
    }
}
