using System.Collections.Generic;
using UnityEngine;

/// Cross-section of a street. All widths in metres.
public class StreetClass
{
    public string id;
    public int fwd = 1, back = 1;          // lanes each way
    public float lane = 3.5f;
    public float median;                   // 0 = only paint in the middle
    public float gutter = 0.4f;            // from the last lane to the kerb
    public float parking;                  // parking lane at both kerbs
    public float speed = 60f;
    public float corner = 8f;              // kerb radius at junctions
    public float verge = 1.5f, aryk = 0f, path = 2.2f;   // pavement: green strip, ditch, footpath
    public int rank = 1;                   // importance: decides signals, green time, markings

    public const float Kerb = 0.18f;       // width of the kerb stone
    public float Half => back == 0 ? fwd * lane * 0.5f + gutter : median * 0.5f + Mathf.Max(fwd, back) * lane + gutter + parking;
    public float Walk => Kerb + verge + aryk + path;
    public bool OneWay => back == 0;
}

public class PlanNode { public string id; public Vector2 p; public bool open; public bool noSignal; }

public class PlanEdge
{
    public string a, b, street;
    public StreetClass type;
    public Vector2[] via = new Vector2[0];
    public float[] radius = new float[0];
    public bool arc;                       // part of the round road around Amir Temur square (anticlockwise)
    public bool deck;                      // elevated: the ring road over Amir Temur shoh ko'chasi
    public bool shoulderL, shoulderR;      // no pavement on that side: gravel and a guard rail
    public bool parkL;                     // path of the round park
    public bool noWalk;                    // ramps
}

/// The hand-made street plan. Everything else is generated from it.
/// Origin = Amir Temur square, x east, y (world z) north. Distances are about a third of the real ones.
public static class CityPlan
{
    public static readonly Vector2 Square = Vector2.zero;
    public const float ParkRadius = 70f;
    public const int Seed = 1441;

    // ---- street types -----------------------------------------------------------------------
    public static readonly StreetClass Ring = new StreetClass { id = "ring", fwd = 3, back = 3, lane = 3.6f, median = 5f, gutter = 0.7f, speed = 80f, corner = 13f, verge = 3f, path = 2.4f, rank = 5 };
    public static readonly StreetClass Deck = new StreetClass { id = "deck", fwd = 2, back = 2, lane = 3.6f, median = 2f, gutter = 0.9f, speed = 80f, corner = 1.5f, verge = 0f, path = 0f, rank = 5 };
    public static readonly StreetClass Ave6 = new StreetClass { id = "ave6", fwd = 3, back = 3, median = 5f, gutter = 0.5f, speed = 60f, corner = 12f, verge = 2.5f, aryk = 0.6f, path = 3.2f, rank = 4 };
    public static readonly StreetClass Ave4 = new StreetClass { id = "ave4", fwd = 2, back = 2, median = 5f, gutter = 0.5f, speed = 60f, corner = 11f, verge = 2.3f, aryk = 0.6f, path = 2.8f, rank = 3 };
    public static readonly StreetClass St4 = new StreetClass { id = "st4", fwd = 2, back = 2, median = 0f, gutter = 0.4f, speed = 60f, corner = 10f, verge = 1.9f, aryk = 0.5f, path = 2.4f, rank = 2 };
    public static readonly StreetClass St2 = new StreetClass { id = "st2", fwd = 1, back = 1, median = 0f, gutter = 0.1f, parking = 2.2f, speed = 50f, corner = 8f, verge = 1.4f, path = 2.1f, rank = 1 };
    public static readonly StreetClass Round = new StreetClass { id = "round", fwd = 4, back = 0, gutter = 0.5f, speed = 45f, corner = 11f, verge = 0f, path = 3.4f, rank = 4 };
    public static readonly StreetClass RampIn = new StreetClass { id = "rampin", fwd = 2, back = 0, lane = 3.5f, gutter = 0.5f, speed = 45f, corner = 9f, verge = 0.4f, path = 1.6f, rank = 2 };
    public static readonly StreetClass RampOut = new StreetClass { id = "rampout", fwd = 1, back = 0, lane = 4.2f, gutter = 0.8f, speed = 45f, corner = 9f, verge = 0.4f, path = 1.6f, rank = 2 };
    public static readonly StreetClass Lane = new StreetClass { id = "lane", fwd = 1, back = 1, lane = 2.7f, gutter = 0.15f, speed = 25f, corner = 5f, verge = 0f, path = 0.9f, rank = 0 };

    public class Place { public string name; public PoiType type; public Vector2 p; public float yaw; public string kit; }
    /// Landmarks: name on the map, position, the way the front looks (compass), kit piece.
    public static readonly Place[] places =
    {
        new Place { name = "Amir Temur xiyoboni", type = PoiType.Park, p = V(0, 0), yaw = 180, kit = "temur_statue" },
        new Place { name = "Mehmonxona O‘zbekiston", type = PoiType.Landmark, p = V(140, 8), yaw = 270, kit = "hotel_uzbekistan" },
        new Place { name = "Teleminora", type = PoiType.Landmark, p = V(122, 706), yaw = 180, kit = "tv_tower" },
        new Place { name = "Minor masjidi", type = PoiType.Mosque, p = V(-148, 566), yaw = 90, kit = "minor_mosque" },
        new Place { name = "Mustaqillik maydoni", type = PoiType.Landmark, p = V(-332, 104), yaw = 90, kit = "ezgulik_arch" },
        new Place { name = "Chorsu bozori", type = PoiType.Bazaar, p = V(-822, 352), yaw = 180, kit = "chorsu_dome" },
        new Place { name = "Toshkent sirki", type = PoiType.Landmark, p = V(-612, 222), yaw = 0, kit = "circus" },
        new Place { name = "Tashkent City, Nest One", type = PoiType.Landmark, p = V(-566, -112), yaw = 0, kit = "nest_one" },
        new Place { name = "Oliy Majlis", type = PoiType.Landmark, p = V(-716, -318), yaw = 135, kit = "oliy_majlis" },
        new Place { name = "Navoiy teatri", type = PoiType.Landmark, p = V(-122, -140), yaw = 90, kit = "navoi_theatre" },
        new Place { name = "Temir yo‘l vokzali", type = PoiType.Station, p = V(120, -636), yaw = 0, kit = "station" },
    };

    /// The player's home with the garage: on the east side of Sag'bon street, looking west over the street at Chorsu.
    public const string HomeA = "C2", HomeB = "G1", HomeName = "Uyim";
    public const float HomeNorth = 352f;                                 // world z of its middle
    public const float HomeWidth = 24f, HomeDepth = 17f, HomeLift = 0.10f;

    /// Flat places: x, y, radius that is level, radius where the natural slope is back.
    public static readonly float[][] pads =
    {
        new[] { -706f, 352f, 24f, 110f }, new[] { -822f, 352f, 46f, 130f }, new[] { -332f, 104f, 70f, 210f }, new[] { -612f, 222f, 40f, 130f },
        new[] { 140f, 8f, 55f, 160f }, new[] { -122f, -140f, 50f, 190f }, new[] { 120f, -636f, 62f, 180f }, new[] { -566f, -112f, 45f, 150f },
        new[] { -716f, -318f, 50f, 160f }, new[] { -148f, 566f, 40f, 130f }, new[] { 122f, 706f, 38f, 130f },
    };

    public static readonly List<PlanNode> nodes = new List<PlanNode>();
    public static readonly List<PlanEdge> edges = new List<PlanEdge>();
    public static Vector2[] canalPoints;
    public static float[] canalRadius;

    static Vector2 V(float x, float y) => new Vector2(x, y);
    static PlanNode N(string id, float x, float y) { var n = new PlanNode { id = id, p = V(x, y) }; nodes.Add(n); return n; }
    static PlanEdge E(string a, string b, StreetClass t, string street, params float[] via)     // via = x, y, radius, ...
    {
        var e = new PlanEdge { a = a, b = b, type = t, street = street, via = new Vector2[via.Length / 3], radius = new float[via.Length / 3] };
        for (int i = 0; i < e.via.Length; i++) { e.via[i] = V(via[i * 3], via[i * 3 + 1]); e.radius[i] = via[i * 3 + 2]; }
        edges.Add(e);
        return e;
    }
    static void Q(string id, float azimuth) { var d = Plan2.FromYaw(azimuth) * (ParkRadius + Round.Half); N(id, d.x, d.y); }

    public static void Load()
    {
        nodes.Clear(); edges.Clear();

        // ---- nodes: the round square
        Q("QN", 0f); Q("QE", 57f); Q("QF", 126f); Q("QS", 180f); Q("QW", 264f);
        // Amir Temur avenue
        N("A1", 0, 203); N("A2", 0, 348); N("A3", 0, 560); N("US", 0, 777); N("UN", 0, 824);
        N("A4", 0, -252); N("A5", 0, -446); N("A6", 0, -586); N("RS0", 0, -772);
        // west of the avenue
        N("B1", -236, 208); N("B2", -240, -30); N("B3", -200, -258); N("B4", -178, -452); N("B5", -164, -594);
        N("C1", -502, 240); N("C2", -724, 287); N("L1", -484, 388); N("L2", -470, 606);
        N("G1", -716, 446); N("E1", -712, 624); N("K1", -494, -34); N("K2", -697, -24);
        N("P2", -478, -246); N("N6", -546, -336); N("N1", -655, -446); N("N4", -448, -466); N("N3", -432, -608); N("N2", -642, -628);
        // old town lanes
        N("H1", -800, 633); N("H2", -714, 536); N("H3", -602, 424); N("H4", -592, 616);
        N("M8", -808, 554); N("M9", -612, 522);
        // east
        N("M1", 242, 160); N("M2", 470, 176); N("M3", 702, 166);
        N("O1", 240, 348); N("O2", 468, 344); N("O3", 702, 342);
        N("Y1", 238, 562); N("Y2", 466, 556); N("Y3", 702, 552);
        N("S1", 240, -122); N("S2", 474, -104); N("S3", 705, -98);
        N("T1", 238, -264); N("T2", 476, -270); N("T3", 708, -262);
        N("V1", 240, -446); N("V2", 482, -444); N("V3", 714, -438);
        N("W2", 240, -574); N("W3", 486, -584); N("W4", 720, -578);
        // ring road
        N("RL", -466, 804); N("RW", -256, 803); N("RE", 256, 803); N("RA", 468, 801);
        N("R1", 906, 556); N("R2", 910, 160); N("R3", 908, -256); N("R4", 896, -560);
        N("RS1", -640, -822); N("R5", -906, -474); N("R6", -913, -16); N("R7", -908, 250); N("R8", -903, 642);

        // ---- the round road, anticlockwise, one way
        foreach (var q in new[] { "QE", "QN", "QN", "QW", "QW", "QS", "QS", "QF", "QF", "QE" }) roundPairs.Add(q);
        for (int i = 0; i < roundPairs.Count; i += 2)
        {
            var e = E(roundPairs[i], roundPairs[i + 1], Round, "Amir Temur xiyoboni");
            e.arc = true; e.parkL = true;
        }
        roundPairs.Clear();

        // ---- avenues
        const string AT = "Amir Temur shoh ko‘chasi";
        E("QN", "A1", Ave6, AT); E("A1", "A2", Ave6, AT); E("A2", "A3", Ave6, AT); E("A3", "US", Ave6, AT);
        E("US", "UN", St4, AT).noWalk = true;
        E("QS", "A4", Ave6, AT); E("A4", "A5", Ave6, AT); E("A5", "A6", Ave6, AT); E("A6", "RS0", Ave6, AT);
        const string MU = "Mustaqillik shoh ko‘chasi";
        E("QE", "M1", Ave6, MU, 196, 128, 160); E("M1", "M2", Ave6, MU, 296, 178, 160); E("M2", "M3", Ave6, MU); E("M3", "R2", Ave6, MU);
        const string IK = "Islom Karimov ko‘chasi";
        E("QW", "B2", Ave6, IK); E("B2", "K1", Ave6, IK, -366, -52, 420); E("K1", "K2", Ave6, IK); E("K2", "R6", Ave6, IK);
        const string BU = "Bunyodkor shoh ko‘chasi";
        E("A4", "B3", Ave6, BU); E("B3", "P2", Ave6, BU, -390, -262, 260); E("P2", "N6", Ave6, BU); E("N6", "N1", Ave6, BU); E("N1", "R5", Ave6, BU, -716, -476, 160);
        const string NA = "Navoiy ko‘chasi";
        E("A1", "B1", Ave4, NA); E("B1", "C1", Ave4, NA, -410, 208, 320); E("C1", "C2", Ave4, NA, -628, 293, 220); E("C2", "R7", Ave4, NA, -800, 278, 240);
        const string BO = "Bog‘ishamol ko‘chasi";
        E("A3", "Y1", Ave4, BO); E("Y1", "Y2", Ave4, BO, 350, 566, 500); E("Y2", "Y3", Ave4, BO); E("Y3", "R1", Ave4, BO);

        // ---- four-lane streets
        E("A2", "L1", St4, "Abdulla Qodiriy ko‘chasi", -190, 344, 400, -330, 380, 400);
        E("A2", "O1", St4, "Osiyo ko‘chasi"); E("O1", "O2", St4, "Osiyo ko‘chasi", 360, 356, 500); E("O2", "O3", St4, "Osiyo ko‘chasi");
        E("C1", "L1", St4, "Labzak ko‘chasi"); E("L1", "L2", St4, "Labzak ko‘chasi", -490, 500, 300); E("L2", "RL", St4, "Labzak ko‘chasi");
        E("K1", "C1", St4, "Furqat ko‘chasi", -506, 100, 400); E("K1", "P2", St4, "Botir Zokirov ko‘chasi");
        E("B1", "B2", St4, "Matbuotchilar ko‘chasi"); E("B2", "B3", St4, "Buyuk Turon ko‘chasi", -236, -150, 260);
        E("B3", "B4", St4, "Shota Rustaveli ko‘chasi"); E("B4", "B5", St4, "Shota Rustaveli ko‘chasi");
        E("N4", "B4", St4, "Muqimiy ko‘chasi", -320, -470, 400); E("B4", "A5", St4, "Nukus ko‘chasi"); E("A5", "V1", St4, "Nukus ko‘chasi"); E("V1", "V2", St4, "Nukus ko‘chasi", 360, -456, 400);
        E("N1", "N2", St4, "Chilonzor ko‘chasi", -662, -540, 300); E("N2", "RS1", St4, "Chilonzor ko‘chasi");
        E("N2", "N3", St4, "Qatortol ko‘chasi", -540, -616, 500); E("N3", "B5", St4, "Qatortol ko‘chasi"); E("B5", "A6", St4, "Qatortol ko‘chasi");
        E("A6", "W2", St4, "Turkiston ko‘chasi", 120, -572, 300); E("W2", "W3", St4, "Turkiston ko‘chasi"); E("W3", "W4", St4, "Turkiston ko‘chasi"); E("W4", "R4", St4, "Turkiston ko‘chasi", 800, -580, 300);
        E("M1", "O1", St4, "Shahrisabz ko‘chasi"); E("M1", "S1", St4, "Shahrisabz ko‘chasi", 250, 20, 400); E("S1", "T1", St4, "Mirobod ko‘chasi"); E("T1", "V1", St4, "Mirobod ko‘chasi", 232, -350, 400); E("V1", "W2", St4, "Mirobod ko‘chasi");
        E("QF", "S1", St4, "Movarounnahr ko‘chasi", 106, -77, 90);
        E("A4", "T1", St4, "Taras Shevchenko ko‘chasi"); E("T1", "T2", St4, "Taras Shevchenko ko‘chasi", 350, -254, 400); E("T2", "T3", St4, "Taras Shevchenko ko‘chasi"); E("T3", "R3", St4, "Taras Shevchenko ko‘chasi");
        E("M2", "O2", St4, "Ahmad Donish ko‘chasi"); E("O2", "Y2", St4, "Ahmad Donish ko‘chasi", 476, 440, 300); E("Y2", "RA", St4, "Ahmad Donish ko‘chasi", 458, 690, 400);
        E("M2", "S2", St4, "Oybek ko‘chasi", 464, 40, 400); E("S2", "T2", St4, "Oybek ko‘chasi"); E("T2", "V2", St4, "Oybek ko‘chasi", 486, -360, 400); E("V2", "W3", St4, "Oybek ko‘chasi");

        // ---- two-lane streets
        E("L1", "H3", St2, "Zarqaynar ko‘chasi", -545, 398, 120); E("H3", "G1", St2, "Zarqaynar ko‘chasi", -660, 446, 150);
        E("C2", "G1", St2, "Sag‘bon ko‘chasi", -731, 396, 110); E("G1", "H2", St2, "Sag‘bon ko‘chasi"); E("H2", "E1", St2, "Sag‘bon ko‘chasi");
        E("C2", "K2", St2, "Olmazor ko‘chasi", -716, 180, 260, -690, 60, 260);
        E("K2", "P2", St2, "Tashkent City ko‘chasi", -692, -196, 46, -640, -238, 60);
        E("L2", "H4", St2, "Beruniy ko‘chasi", -540, 604, 200); E("H4", "E1", St2, "Beruniy ko‘chasi"); E("E1", "H1", St2, "Beruniy ko‘chasi"); E("H1", "R8", St2, "Beruniy ko‘chasi");
        E("N6", "N4", St2, "Cho‘ponota ko‘chasi", -478, -404, 120); E("N4", "N3", St2, "Cho‘ponota ko‘chasi");
        E("O1", "Y1", St2, "Yunus Rajabiy ko‘chasi", 246, 450, 300);
        E("O3", "Y3", St2, "Yangi shahar ko‘chasi", 710, 450, 300); E("M3", "O3", St2, "Yangi shahar ko‘chasi");
        E("M3", "S3", St2, "Parkent ko‘chasi", 694, 40, 300); E("S3", "T3", St2, "Parkent ko‘chasi"); E("T3", "V3", St2, "Parkent ko‘chasi", 716, -350, 300); E("V3", "W4", St2, "Parkent ko‘chasi");
        E("S1", "S2", St2, "Afrosiyob ko‘chasi", 350, -106, 300); E("S2", "S3", St2, "Afrosiyob ko‘chasi", 590, -110, 300);
        E("V2", "V3", St2, "Farg‘ona yo‘li ko‘chasi", 600, -432, 300);

        // ---- old town
        E("G1", "M8", Lane, "Ko‘kcha ko‘chasi", -752, 452, 40, -798, 472, 26, -814, 516, 30);
        E("M8", "H1", Lane, "Ko‘kcha ko‘chasi", -796, 596, 40); E("H2", "M8", Lane, "Hazrati Imom ko‘chasi", -760, 540, 30);
        E("H3", "M9", Lane, "Eski Juva ko‘chasi", -604, 470, 40); E("M9", "H4", Lane, "Eski Juva ko‘chasi", -604, 570, 40);
        E("H2", "M9", Lane, "Xadra ko‘chasi", -664, 536, 50);

        // ---- ring road (inner side = left when going anticlockwise)
        const string RG = "Kichik halqa yo‘li";
        PlanEdge R(string a, string b, params float[] via) { var e = E(a, b, Ring, RG, via); e.shoulderR = true; return e; }
        R("R1", "RA", 903, 802, 125); R("RA", "RE");
        var deck = E("RE", "RW", Deck, RG); deck.deck = true; deck.noWalk = true;
        R("RW", "RL"); R("RL", "R8", -896, 802, 115); R("R8", "R7", -918, 450, 500); R("R7", "R6", -906, 110, 500);
        R("R6", "R5", -920, -250, 500); R("R5", "RS1", -902, -822, 125); R("RS1", "RS0", -430, -828, 420, -190, -790, 420);
        R("RS0", "R4", 500, -776, 600, 890, -772, 130); R("R4", "R3", 912, -410, 500); R("R3", "R2", 902, -50, 500); R("R2", "R1", 916, 360, 500);
        // slip roads of the overpass
        E("RW", "US", RampIn, RG, -208, 777, 60).noWalk = true; E("US", "RE", RampOut, RG, 208, 777, 60).noWalk = true;
        E("RE", "UN", RampIn, RG, 208, 829, 60, 60, 826, 200).noWalk = true; E("UN", "RW", RampOut, RG, -60, 826, 200, -208, 829, 60).noWalk = true;

        // ---- Anhor canal, from north to south
        canalPoints = new[] { V(-342, 1130), V(-332, 800), V(-300, 700), V(-236, 600), V(-232, 470), V(-292, 352), V(-392, 262), V(-430, 130), V(-424, -20), V(-392, -160), V(-352, -300), V(-338, -470), V(-326, -610), V(-318, -820), V(-336, -1130) };
        canalRadius = new[] { 0f, 160, 120, 120, 120, 110, 120, 150, 200, 260, 260, 300, 300, 300, 0f };
    }
    static readonly List<string> roundPairs = new List<string>();
}
