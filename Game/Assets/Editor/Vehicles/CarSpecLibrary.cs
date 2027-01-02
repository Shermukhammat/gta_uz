using UnityEngine;

/// Numbers of all cars, from real data. CarSpecBuilder writes them to Assets/Data/Cars/<id>.asset.
/// Sources (read December 2026):
///   auto-data.net      Nexia 1.5 8V, Nexia 1.6 16V, Spark 1.2, Ravon R2 1.25, Tracker 1.2T, Tico 0.8, Damas 0.8
///   drom.ru, zr.ru     Nexia R3 1.5 (12.2 s, 180 km/h)        favorit-motors.ru  Cobalt 1.5 (11.7 s, 170 km/h)
///   autoentusiastas.com.br  Tracker 1.2T, Cobalt AT6, Onix Plus: gear ratios, Cx, frontal area, 9.4 s
///   kun.uz, spot.uz    Onix 1.2T: 132 hp, AT6, 10.9 s (maker)  auto-data.net  Onix II sedan 1.2T: sizes, 1117 kg, 190 Nm
///   vazbook.ru         VAZ-2104: gear ratios, 17 s, 143 km/h  opelbook.ru  F16 gearbox ratios used in the Nexia
///   chevrolet.uz       Damas: 100 km/h                         mercedes-benz-bus.com  Conecto 12 m: 220 kW, 1200 Nm, sizes
///   auto-data.net, autospot.ru, favorit-motors.ru  Kia K5 2.0: sizes, 150 hp, AT6, 10.6 s, 210 km/h
///   cars-data.com, tesla.com  Model 3 with rear motor: 420 Nm, 6.1 s, 225 km/h, 1701 kg, sizes, one gear 9:1
///   auto-data.net, carnewschina.com  BYD Yuan Up: 130 kW, 290 Nm, 7.9 s, 160 km/h, 1540 kg, sizes
///   auto-data.net, kursiv.media      BYD Chazor (Destroyer 05 DM-i): 132 kW, 316 Nm, 7.9 s, 185 km/h, 1515 kg, sizes. It drives with its motor, the petrol engine feeds it
///   auto-data.net, daryo.uz, arenaev.com  BYD Han with two motors: 380 kW, 700 Nm, 3.9 s, 185 km/h, 2250 kg, sizes
///   auto-data.net, ev-database.org        Zeekr 001 with two motors: 400 kW, 686 Nm, 3.8 s, 200 km/h, 2350 kg, 255/45 R21, sizes
///   auto-data.net, carnewschina.com       Deepal L07: electric 185 kW, 310 Nm, 6.2 s, 170 km/h, 1825 kg, Cd 0.215, 56.1 kWh; with a petrol engine that makes current
///                                         160 kW, 320 Nm, 7.5 s, 175 km/h, 28.4 kWh, 45 l (its weight is not published: 1790 kg is a guess); 245/45 R19, sizes
///   auto-data.net, cars-data.com  Matiz 0.8: 52 hp, 69 Nm, 17 s, 144 km/h, 806 kg, 145/70 R13, 38 l, sizes (gear ratios: the usual set of this gearbox)
///   auto-data.net, carnewschina.com       Deepal S07: electric 190 kW, 320 Nm, 6.7 s, 180 km/h, 1950 kg, 66.8 kWh; with a petrol engine that makes current 175 kW, 320 Nm,
///                                         7.7 s, 180 km/h, 31.7 kWh, 45 l (1895 kg with the smaller battery, so about 1980 kg); 235/55 R19, sizes
///   auto-data.net (1 January 2027)        Li L9: two motors 330 kW, 620 Nm, 5.2 s, 180 km/h (held), 2570 kg, Cd 0.30, 52.3 kWh, 235 km with them, 65 l, 7.6 l; its petrol engine only makes current
///                                         Mercedes G 500 of 2018: V8, 422 hp, 610 Nm, 5.9 s, 210 km/h (held), 2354 kg, Cd 0.54, 75 l, nine gears
///                                         BMW 525i 24V (E34): 192 hp, 250 Nm, 8.6 s, 230 km/h, 1480 kg, 80 l, 9 l, five gears
///                                         BMW X5 xDrive35i (E70, 2010): 306 hp, 400 Nm, 6.8 s, 235 km/h, 2070 kg, Cd 0.33, 85 l, 10.1 l, eight gears
///                                         BMW M5 (F90): V8, 600 hp, 750 Nm, 3.4 s, 250 km/h (held), 1855 kg, 68 l, 10.5 l, eight gears
/// Not published, so chosen by us: centre of gravity, springs, anti-roll bars, brakes, and the gear ratios of Spark, Cobalt,
/// Nexia 3, Tico, Damas and the bus (typical sets for these gearboxes, checked against the real top speed). The sets of the automatic boxes with eight
/// and nine gears and of the E34 are the makers' usual ones, written from memory.
public static class CarSpecLibrary
{
    public static readonly string[] Ids = { "nexia1", "nexia2", "nexia3", "spark", "cobalt", "onix", "tracker", "tico", "matiz", "damas", "vaz2104", "bus", "labo", "lacetti", "gentra", "malibu1", "malibu2", "equinox", "k5", "tesla", "yuanup", "chazor", "han", "zeekr", "l07", "l07h", "s07", "s07h", "l9", "gklass", "e34", "x5", "f90" };

    /// Cars that are driven by a motor: one gear, nothing to change.
    public static readonly string[] Electric = { "tesla", "yuanup", "chazor", "han", "zeekr", "l07", "l07h", "s07", "s07h", "l9" };

    /// Two versions of one car share the model: the second one takes the files of the first.
    public static string ModelOf(string id) => id switch { "l07h" => "l07", "s07h" => "s07", _ => id };

    /// What the real car does. zeroTo = seconds to "sprint" km/h, top = km/h.
    public struct Real { public float sprint, zeroTo, top; public string source; }

    public static Real RealOf(string id)
    {
        switch (id)
        {
            case "nexia1": return new Real { sprint = 100, zeroTo = 12.5f, top = 163, source = "auto-data.net" };
            case "nexia2": return new Real { sprint = 100, zeroTo = 11.0f, top = 185, source = "auto-data.net" };
            case "nexia3": return new Real { sprint = 100, zeroTo = 12.2f, top = 180, source = "zr.ru, drom.ru" };
            case "spark": return new Real { sprint = 100, zeroTo = 12.1f, top = 164, source = "auto-data.net" };
            case "cobalt": return new Real { sprint = 100, zeroTo = 11.7f, top = 170, source = "favorit-motors.ru" };
            case "onix": return new Real { sprint = 100, zeroTo = 10.9f, top = 185, source = "kun.uz, spot.uz (maker); top speed autoentusiastas.com.br for the 1.0T" };
            case "tracker": return new Real { sprint = 100, zeroTo = 9.4f, top = 185, source = "autoentusiastas.com.br" };
            case "tico": return new Real { sprint = 100, zeroTo = 17.0f, top = 143, source = "auto-data.net" };
            case "matiz": return new Real { sprint = 100, zeroTo = 17.0f, top = 144, source = "auto-data.net, cars-data.com, 0.8" };
            case "damas": return new Real { sprint = 100, zeroTo = 24.5f, top = 115, source = "auto-data.net; top speed not published, maker says 100" };
            case "labo": return new Real { sprint = 100, zeroTo = 23.0f, top = 118, source = "same engine as Damas, 90 kg lighter; not published" };
            case "lacetti": return new Real { sprint = 100, zeroTo = 10.7f, top = 187, source = "auto-data.net, 1.6 16V" };
            case "gentra": return new Real { sprint = 100, zeroTo = 12.2f, top = 180, source = "drom.ru, 1.5" };
            case "malibu1": return new Real { sprint = 100, zeroTo = 9.9f, top = 205, source = "auto-data.net, 2.4" };
            case "malibu2": return new Real { sprint = 100, zeroTo = 7.0f, top = 235, source = "auto-data.net, 2.0 turbo" };
            case "equinox": return new Real { sprint = 100, zeroTo = 9.4f, top = 205, source = "auto-data.net, 1.5 turbo" };
            case "k5": return new Real { sprint = 100, zeroTo = 10.6f, top = 210, source = "autospot.ru, favorit-motors.ru, 2.0 with 150 hp" };
            case "tesla": return new Real { sprint = 100, zeroTo = 6.1f, top = 225, source = "cars-data.com, rear motor" };
            case "yuanup": return new Real { sprint = 100, zeroTo = 7.9f, top = 160, source = "auto-data.net, carnewschina.com, 130 kW" };
            case "chazor": return new Real { sprint = 100, zeroTo = 7.9f, top = 185, source = "auto-data.net, 132 kW" };
            case "han": return new Real { sprint = 100, zeroTo = 3.9f, top = 185, source = "daryo.uz, arenaev.com, two motors" };
            case "zeekr": return new Real { sprint = 100, zeroTo = 3.8f, top = 200, source = "auto-data.net, ev-database.org, two motors" };
            case "l07": return new Real { sprint = 100, zeroTo = 6.2f, top = 170, source = "auto-data.net, carnewschina.com, 185 kW" };
            case "l07h": return new Real { sprint = 100, zeroTo = 7.5f, top = 175, source = "auto-data.net, 160 kW, petrol engine only makes current" };
            case "s07": return new Real { sprint = 100, zeroTo = 6.7f, top = 180, source = "auto-data.net, 190 kW" };
            case "s07h": return new Real { sprint = 100, zeroTo = 7.7f, top = 180, source = "auto-data.net, 175 kW, petrol engine only makes current" };
            case "l9": return new Real { sprint = 100, zeroTo = 5.2f, top = 180, source = "auto-data.net, 330 kW, petrol engine only makes current" };
            case "gklass": return new Real { sprint = 100, zeroTo = 5.9f, top = 210, source = "auto-data.net, G 500 of 2018" };
            case "e34": return new Real { sprint = 100, zeroTo = 8.6f, top = 230, source = "auto-data.net, 525i 24V" };
            case "x5": return new Real { sprint = 100, zeroTo = 6.8f, top = 235, source = "auto-data.net, E70 xDrive35i of 2010" };
            case "f90": return new Real { sprint = 100, zeroTo = 3.4f, top = 250, source = "auto-data.net, M5 with 600 hp" };
            case "vaz2104": return new Real { sprint = 100, zeroTo = 17.0f, top = 143, source = "vazbook.ru" };
            default: return new Real { sprint = 60, zeroTo = 19.0f, top = 85, source = "typical 12 m city bus, limiter" };
        }
    }

    /// What the cars were sold with here: nothing in the old ones, two in the simple ones, curtains along the windows in the new ones.
    static int AirbagsOf(string id)
    {
        switch (id)
        {
            case "nexia3": case "spark": case "cobalt": case "gentra": case "lacetti": case "e34": return 2;
            case "onix": case "tracker": case "malibu1": case "malibu2": case "equinox": case "k5": case "tesla": case "yuanup": case "chazor": case "han": case "zeekr": case "l07": case "l07h": case "s07": case "s07h": case "l9": case "gklass": case "x5": case "f90": return 6;
            default: return 0;
        }
    }

    /// The parking brake is a button (Malibu: owner's manual 2013; Equinox: 2021; the others have no lever in any picture of their insides).
    /// Onix, Tracker and everything older have the lever between the seats.
    static bool ButtonBrake(string id) => id is "malibu1" or "malibu2" or "equinox" or "k5" or "tesla" or "yuanup" or "chazor" or "han" or "zeekr" or "l07" or "l07h" or "s07" or "s07h" or "l9" or "gklass" or "x5" or "f90";

    /// Tank (l), use (l for 100 km), battery (kWh), use (kWh for 100 km), and how many of them in the city run on gas.
    /// Sources (read December 2026): auto-data.net Nexia, Damas, Tico, Matiz, Onix, Tracker, Lacetti, Gentra, Malibu 1 and 2, BYD, Zeekr, Deepal; autodata1.com Equinox;
    /// autospot.ru Cobalt, Nexia 3, Spark, use of the K5. Not found, so chosen by us: tanks of the K5, the Labo (as the Damas), the VAZ-2104 and the bus, and how many run on gas.
    static void Drinks(CarSpec s, string id)
    {
        s.grade = "AI-92"; s.battery = 0f; s.draw = 15f; s.gasShare = 0f; s.methaneShare = 0.6f;
        void Petrol(float tank, float thirst, float gas = 0f, float methane = 0.6f, string grade = "AI-92") { s.tank = tank; s.thirst = thirst; s.gasShare = gas; s.methaneShare = methane; s.grade = grade; }
        void Power(float kwh, float draw) { s.battery = kwh; s.draw = draw; }
        switch (id)
        {
            case "nexia1": Petrol(50f, 7.7f, 0.90f); break;
            case "nexia2": Petrol(50f, 7.3f, 0.90f); break;
            case "nexia3": Petrol(45f, 6.8f, 0.75f); break;
            case "spark": Petrol(35f, 6.2f, 0.65f, 0.3f); break;                // small boots: a bottle of propane fits, one of methane hardly
            case "cobalt": Petrol(47f, 7.4f, 0.80f); break;
            case "onix": Petrol(44f, 6.0f, 0.60f, 0.5f, "AI-95"); break;
            case "tracker": Petrol(44f, 6.6f, 0.55f, 0.5f, "AI-95"); break;
            case "tico": Petrol(30f, 6.0f, 0.85f, 0.25f); break;
            case "matiz": Petrol(38f, 6.1f, 0.80f, 0.25f); break;
            case "damas": Petrol(37f, 6.5f, 0.92f, 0.75f); break;
            case "labo": Petrol(37f, 6.4f, 0.92f, 0.75f); break;
            case "vaz2104": Petrol(45f, 8.8f, 0.85f); break;
            case "bus": Petrol(250f, 36f, 0f, 0f, "Dizel"); break;
            case "lacetti": Petrol(60f, 7.1f, 0.80f); break;
            case "gentra": Petrol(60f, 7.0f, 0.80f); break;
            case "malibu1": Petrol(73f, 7.8f, 0.60f); break;
            case "malibu2": Petrol(49f, 7.4f, 0f, 0f, "AI-95"); break;
            case "equinox": Petrol(59f, 8.6f, 0f, 0f, "AI-95"); break;
            case "k5": Petrol(60f, 9.8f); break;
            case "tesla": Petrol(0f, 0f); Power(57.5f, 14.5f); break;
            case "yuanup": Petrol(0f, 0f); Power(45.1f, 14.5f); break;
            case "han": Petrol(0f, 0f); Power(85.4f, 18.5f); break;
            case "zeekr": Petrol(0f, 0f); Power(100f, 19.5f); break;
            case "l07": Petrol(0f, 0f); Power(56.1f, 14f); break;
            case "s07": Petrol(0f, 0f); Power(66.8f, 15.5f); break;
            case "chazor": Petrol(48f, 4.6f); Power(8.3f, 14.5f); break;
            case "l07h": Petrol(45f, 5.0f); Power(28.4f, 15f); break;
            case "s07h": Petrol(45f, 5.6f); Power(31.7f, 17f); break;
            case "l9": Petrol(65f, 7.6f, 0f, 0f, "AI-95"); Power(52.3f, 22.3f); break;
            case "gklass": Petrol(75f, 11.8f, 0f, 0f, "AI-95"); break;
            case "e34": Petrol(80f, 10.5f, 0.70f); break;                       // 9 l in all, more in a town; the old ones mostly got a bottle
            case "x5": Petrol(85f, 12f, 0.55f, 0.2f, "AI-95"); break;            // 10.1 l in all, 13.2 in a town
            case "f90": Petrol(68f, 12.5f, 0f, 0f, "AI-95"); break;                 // 10.5 l in all, 14.5 in a town
            default: Petrol(50f, 7.5f); break;
        }
    }

    /// Smooth curve through (rpm, Nm) points.
    static AnimationCurve Curve(params float[] p)
    {
        int n = p.Length / 2;
        var k = new Keyframe[n];
        for (int i = 0; i < n; i++)
        {
            float before = i > 0 ? (p[i * 2 + 1] - p[i * 2 - 1]) / (p[i * 2] - p[i * 2 - 2]) : 0f;
            float after = i < n - 1 ? (p[i * 2 + 3] - p[i * 2 + 1]) / (p[i * 2 + 2] - p[i * 2]) : before;
            if (i == 0) before = after;
            float t = before * after <= 0f ? 0f : (before + after) * 0.5f;
            k[i] = new Keyframe(p[i * 2], p[i * 2 + 1], t, t);
        }
        return new AnimationCurve(k);
    }

    static Color C(int hex) => new Color((hex >> 16) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);
    static readonly Color White = C(0xE9EAE8), Silver = C(0xA9ADB1), Black = C(0x16171A), Grey = C(0x5B5F64), Blue = C(0x1D2C4A), Wine = C(0x5A1420),
        Beige = C(0xC9BFA5), Green = C(0x2E4A3A), Red = C(0x9C1B1B), Sky = C(0x7FA3BF), BusGreen = C(0x1E8A4C);

    public static void Fill(CarSpec s, string id)
    {
        s.id = id; s.brand = ""; s.playable = true; s.abs = false; s.electric = false; s.efficiency = 0.9f; s.shiftTime = 0.30f; s.limiter = 0f; s.drive = DriveType.FrontWheel; s.airbags = AirbagsOf(id); s.electricBrake = ButtonBrake(id); Drinks(s, id);
        switch (id)
        {
            case "nexia1":
                s.brand = "DEV"; s.displayName = "Legenda 1"; s.blurb = "1.5 8V, 75 ot kuchi. Oddiy va chidamli.";
                s.paints = new[] { White, Silver, Wine, Blue, Beige }; s.trafficShare = 0.14f;
                s.mass = 1045; s.size = new Vector3(1.662f, 1.394f, 4.482f); s.wheelbase = 2.52f; s.trackFront = 1.400f; s.trackRear = 1.406f;
                s.cogHeight = 0.53f; s.frontWeight = 0.61f; s.dragCd = 0.35f; s.frontalArea = 1.93f;
                s.idleRpm = 850; s.redlineRpm = 6000; s.engineInertia = 0.14f; s.engineBrake = 38;
                s.torque = Curve(600, 70, 1200, 98, 2000, 114, 3200, 123, 4400, 112, 5400, 97.5f, 6200, 74, 7000, 30);
                s.gears = new[] { 3.545f, 1.952f, 1.276f, 0.892f, 0.707f }; s.reverseGear = 3.333f; s.finalDrive = 3.72f;
                s.wheelRadius = 0.279f; s.tyreWidth = 0.175f; s.grip = 0.86f;
                s.travel = 0.20f; s.frequencyFront = 1.15f; s.frequencyRear = 1.26f; s.damping = 0.28f; s.antiRollFront = 5500; s.antiRollRear = 2000;
                s.maxSteer = 36; s.brakeForce = 8500; s.brakeFront = 0.72f; s.handbrakeForce = 4600;
                s.engineSound = "i4_old"; s.enginePitch = 1.04f;
                break;
            case "nexia2":
                s.brand = "DEV"; s.displayName = "Legenda 2"; s.blurb = "1.6 16V, 109 ot kuchi. Toshkent ko‘chalarining qiroli.";
                s.paints = new[] { White, Silver, Black, Grey, Blue, Wine }; s.trafficShare = 0.16f;
                s.mass = 1100; s.size = new Vector3(1.662f, 1.393f, 4.516f); s.wheelbase = 2.52f; s.trackFront = 1.400f; s.trackRear = 1.406f;
                s.cogHeight = 0.52f; s.frontWeight = 0.61f; s.dragCd = 0.34f; s.frontalArea = 1.93f;
                s.idleRpm = 830; s.redlineRpm = 6400; s.engineInertia = 0.13f; s.engineBrake = 41;
                s.torque = Curve(600, 76, 1200, 106, 2000, 124, 3000, 138, 4000, 148, 5000, 141, 5800, 131, 6500, 106, 7300, 45);
                s.gears = new[] { 3.545f, 1.952f, 1.276f, 0.892f, 0.707f }; s.reverseGear = 3.333f; s.finalDrive = 3.72f;
                s.wheelRadius = 0.281f; s.tyreWidth = 0.185f; s.grip = 0.90f;
                s.travel = 0.20f; s.frequencyFront = 1.19f; s.frequencyRear = 1.29f; s.damping = 0.30f; s.antiRollFront = 6500; s.antiRollRear = 2500;
                s.maxSteer = 36; s.brakeForce = 9500; s.brakeFront = 0.72f; s.handbrakeForce = 4900;
                s.engineSound = "i4_16v"; s.enginePitch = 1f;
                break;
            case "nexia3":
                s.brand = "TULPOR"; s.displayName = "Legenda 3"; s.blurb = "1.5, 107 ot kuchi. Zamonaviyroq oilaviy sedan.";
                s.paints = new[] { White, Silver, Black, Grey, Blue, Wine }; s.trafficShare = 0.12f;
                s.mass = 1190; s.size = new Vector3(1.690f, 1.505f, 4.330f); s.wheelbase = 2.48f; s.trackFront = 1.450f; s.trackRear = 1.430f;
                s.cogHeight = 0.55f; s.frontWeight = 0.61f; s.dragCd = 0.33f; s.frontalArea = 2.10f;
                s.idleRpm = 800; s.redlineRpm = 6400; s.engineInertia = 0.13f; s.engineBrake = 40;
                s.torque = Curve(600, 74, 1200, 105, 2000, 122, 3000, 136, 3800, 141, 5000, 135, 5800, 129, 6500, 106, 7300, 45);
                s.gears = new[] { 3.545f, 1.952f, 1.276f, 0.892f, 0.707f }; s.reverseGear = 3.333f; s.finalDrive = 3.94f;
                s.wheelRadius = 0.283f; s.tyreWidth = 0.185f; s.grip = 0.90f;
                s.travel = 0.20f; s.frequencyFront = 1.19f; s.frequencyRear = 1.30f; s.damping = 0.31f; s.antiRollFront = 7000; s.antiRollRear = 2500;
                s.maxSteer = 37; s.brakeForce = 10700; s.brakeFront = 0.72f; s.handbrakeForce = 5200; s.abs = true;
                s.engineSound = "i4_new"; s.enginePitch = 1f;
                break;
            case "spark":
                s.brand = "TULPOR"; s.displayName = "Chaqqon"; s.blurb = "1.25, 85 ot kuchi. Kichkina, yengil, shaharga mos.";
                s.paints = new[] { White, Silver, Red, Sky, Black, Grey }; s.trafficShare = 0.16f;
                s.mass = 1015; s.size = new Vector3(1.597f, 1.522f, 3.640f); s.wheelbase = 2.375f; s.trackFront = 1.410f; s.trackRear = 1.417f;
                s.cogHeight = 0.55f; s.frontWeight = 0.62f; s.dragCd = 0.35f; s.frontalArea = 2.05f;
                s.idleRpm = 780; s.redlineRpm = 6700; s.engineInertia = 0.10f; s.engineBrake = 34;
                s.torque = Curve(600, 58, 1200, 84, 2000, 98, 3000, 107, 4200, 113, 5400, 104, 6400, 93, 7000, 74, 7700, 30);
                s.gears = new[] { 3.538f, 1.864f, 1.242f, 0.974f, 0.780f }; s.reverseGear = 3.333f; s.finalDrive = 4.35f;
                s.wheelRadius = 0.277f; s.tyreWidth = 0.155f; s.grip = 0.87f;
                s.travel = 0.19f; s.frequencyFront = 1.22f; s.frequencyRear = 1.33f; s.damping = 0.31f; s.antiRollFront = 5500; s.antiRollRear = 2000;
                s.maxSteer = 38; s.brakeForce = 8900; s.brakeFront = 0.73f; s.handbrakeForce = 4300; s.abs = true;
                s.engineSound = "i4_new"; s.enginePitch = 1.12f;
                break;
            case "cobalt":
                s.brand = "TULPOR"; s.displayName = "Sardor"; s.blurb = "1.5, 106 ot kuchi. Katta yukxona, yumshoq yurish.";
                s.paints = new[] { White, Silver, Black, Grey, Blue, Wine }; s.trafficShare = 0.18f;
                s.mass = 1205; s.size = new Vector3(1.735f, 1.514f, 4.479f); s.wheelbase = 2.620f; s.trackFront = 1.507f; s.trackRear = 1.506f;
                s.cogHeight = 0.56f; s.frontWeight = 0.60f; s.dragCd = 0.33f; s.frontalArea = 2.26f;
                s.idleRpm = 780; s.redlineRpm = 6300; s.engineInertia = 0.13f; s.engineBrake = 40;
                s.torque = Curve(600, 74, 1200, 106, 2000, 124, 3000, 137, 3800, 141, 5000, 136, 5800, 129, 6400, 108, 7200, 45);
                s.gears = new[] { 3.727f, 1.960f, 1.323f, 0.946f, 0.756f }; s.reverseGear = 3.308f; s.finalDrive = 4.18f;
                s.wheelRadius = 0.307f; s.tyreWidth = 0.190f; s.grip = 0.89f;
                s.travel = 0.21f; s.frequencyFront = 1.12f; s.frequencyRear = 1.24f; s.damping = 0.29f; s.antiRollFront = 6500; s.antiRollRear = 2000;
                s.maxSteer = 37; s.brakeForce = 10800; s.brakeFront = 0.72f; s.handbrakeForce = 5300; s.abs = true;
                s.engineSound = "i4_new"; s.enginePitch = 0.97f;
                break;
            case "onix":
                s.brand = "TULPOR"; s.displayName = "Lochin"; s.blurb = "1.2 turbo, 132 ot kuchi, avtomat. Yengil va o‘ynoqi.";
                s.paints = new[] { White, Grey, Black, Silver, Blue, Red }; s.trafficShare = 0.12f;
                s.mass = 1192; s.size = new Vector3(1.730f, 1.471f, 4.474f); s.wheelbase = 2.600f; s.trackFront = 1.506f; s.trackRear = 1.510f;
                s.cogHeight = 0.54f; s.frontWeight = 0.61f; s.dragCd = 0.32f; s.frontalArea = 2.10f; s.efficiency = 0.79f; s.shiftTime = 0.28f;
                s.idleRpm = 750; s.redlineRpm = 6000; s.engineInertia = 0.12f; s.engineBrake = 37;
                s.torque = Curve(600, 85, 1200, 130, 1600, 168, 2000, 190, 3000, 192, 4000, 189, 5000, 178, 5500, 168.5f, 6100, 132, 6900, 50);
                s.gears = new[] { 4.449f, 2.908f, 1.893f, 1.446f, 1.000f, 0.742f }; s.reverseGear = 2.871f; s.finalDrive = 3.14f;
                s.wheelRadius = 0.303f; s.tyreWidth = 0.190f; s.grip = 0.91f;
                s.travel = 0.20f; s.frequencyFront = 1.19f; s.frequencyRear = 1.30f; s.damping = 0.31f; s.antiRollFront = 8000; s.antiRollRear = 3500;
                s.maxSteer = 37; s.brakeForce = 10900; s.brakeFront = 0.72f; s.handbrakeForce = 5200; s.abs = true;
                s.engineSound = "i3_turbo"; s.enginePitch = 1f;
                break;
            case "tracker":
                s.brand = "TULPOR"; s.displayName = "Burgut"; s.blurb = "1.2 turbo, 133 ot kuchi. Baland va tez krossover.";
                s.paints = new[] { White, Black, Grey, Silver, Red, Blue }; s.trafficShare = 0.10f;
                s.mass = 1346; s.size = new Vector3(1.791f, 1.626f, 4.270f); s.wheelbase = 2.570f; s.trackFront = 1.545f; s.trackRear = 1.550f;
                s.cogHeight = 0.62f; s.frontWeight = 0.61f; s.dragCd = 0.352f; s.frontalArea = 2.33f; s.efficiency = 0.92f; s.shiftTime = 0.20f;
                s.idleRpm = 750; s.redlineRpm = 6000; s.engineInertia = 0.13f; s.engineBrake = 38;
                s.torque = Curve(600, 88, 1200, 135, 1600, 176, 2000, 198, 3000, 202, 4000, 197, 5000, 183, 5500, 170, 6100, 134, 6900, 50);
                s.gears = new[] { 4.449f, 2.908f, 1.893f, 1.446f, 1.000f, 0.742f }; s.reverseGear = 2.871f; s.finalDrive = 3.14f;
                s.wheelRadius = 0.326f; s.tyreWidth = 0.215f; s.grip = 0.92f;
                s.travel = 0.22f; s.frequencyFront = 1.17f; s.frequencyRear = 1.28f; s.damping = 0.32f; s.antiRollFront = 8000; s.antiRollRear = 3500;
                s.maxSteer = 36; s.brakeForce = 12600; s.brakeFront = 0.71f; s.handbrakeForce = 5900; s.abs = true;
                s.engineSound = "i3_turbo"; s.enginePitch = 0.95f;
                break;
            case "tico":
                s.brand = "DEV"; s.displayName = "Chumoli"; s.blurb = "0.8, 41 ot kuchi. 640 kilo, hamma joyga sig‘adi.";
                s.paints = new[] { White, Red, Sky, Green, Beige, Silver }; s.trafficShare = 0.08f;
                s.mass = 715; s.size = new Vector3(1.400f, 1.395f, 3.340f); s.wheelbase = 2.335f; s.trackFront = 1.220f; s.trackRear = 1.200f;
                s.cogHeight = 0.52f; s.frontWeight = 0.61f; s.dragCd = 0.36f; s.frontalArea = 1.68f;
                s.idleRpm = 900; s.redlineRpm = 6300; s.engineInertia = 0.075f; s.engineBrake = 21;
                s.torque = Curve(600, 36, 1200, 49, 2000, 57, 3000, 60, 4000, 58.5f, 5000, 55, 5500, 52, 6400, 41, 7000, 20);
                s.gears = new[] { 3.818f, 2.210f, 1.423f, 1.029f, 0.837f }; s.reverseGear = 3.583f; s.finalDrive = 4.35f;
                s.wheelRadius = 0.253f; s.tyreWidth = 0.135f; s.grip = 0.83f;
                s.travel = 0.18f; s.frequencyFront = 1.30f; s.frequencyRear = 1.44f; s.damping = 0.27f; s.antiRollFront = 4500; s.antiRollRear = 1500;
                s.maxSteer = 37; s.brakeForce = 5700; s.brakeFront = 0.73f; s.handbrakeForce = 2900;
                s.engineSound = "i3_small"; s.enginePitch = 1.05f;
                break;
            case "matiz":
                s.brand = "DEV"; s.displayName = "Kapalak"; s.blurb = "0.8, 52 ot kuchi. Shaharning eng kichik va eng epchil mashinasi.";
                s.paints = new[] { White, Silver, Red, Blue, Green, Beige }; s.trafficShare = 0.14f;
                s.mass = 880; s.size = new Vector3(1.495f, 1.485f, 3.495f); s.wheelbase = 2.340f; s.trackFront = 1.315f; s.trackRear = 1.280f;
                s.cogHeight = 0.55f; s.frontWeight = 0.61f; s.dragCd = 0.36f; s.frontalArea = 1.86f;
                s.idleRpm = 880; s.redlineRpm = 6400; s.engineInertia = 0.080f; s.engineBrake = 23;
                s.torque = Curve(600, 40, 1200, 54, 2000, 61, 3000, 66, 4600, 69, 5400, 65, 5900, 62, 6500, 50, 7100, 22);
                s.gears = new[] { 3.818f, 2.210f, 1.423f, 1.029f, 0.837f }; s.reverseGear = 3.583f; s.finalDrive = 4.44f;
                s.wheelRadius = 0.268f; s.tyreWidth = 0.145f; s.grip = 0.84f;
                s.travel = 0.18f; s.frequencyFront = 1.27f; s.frequencyRear = 1.40f; s.damping = 0.28f; s.antiRollFront = 5200; s.antiRollRear = 1800;
                s.maxSteer = 38; s.brakeForce = 7200; s.brakeFront = 0.73f; s.handbrakeForce = 3600;
                s.engineSound = "i3_small"; s.enginePitch = 1f;
                break;
            case "damas":
                s.brand = "DEV"; s.displayName = "Karvon"; s.blurb = "0.8, 38 ot kuchi, orqa yuritma. Bozorning ishchi oti."; s.efficiency = 0.92f;
                s.paints = new[] { White, White, Silver, Sky, Beige }; s.trafficShare = 0.14f; s.drive = DriveType.RearWheel;
                s.mass = 895; s.size = new Vector3(1.400f, 1.920f, 3.485f); s.wheelbase = 1.840f; s.trackFront = 1.210f; s.trackRear = 1.200f;
                s.cogHeight = 0.66f; s.frontWeight = 0.52f; s.dragCd = 0.43f; s.frontalArea = 2.25f;
                s.idleRpm = 900; s.redlineRpm = 6000; s.engineInertia = 0.075f; s.engineBrake = 21;
                s.torque = Curve(600, 38, 1200, 53, 2000, 61, 3000, 64, 4000, 60, 5000, 53.5f, 5600, 46, 6200, 36, 6800, 16);
                s.gears = new[] { 3.428f, 2.109f, 1.379f, 1.000f, 0.795f }; s.reverseGear = 3.600f; s.finalDrive = 5.125f;
                s.wheelRadius = 0.270f; s.tyreWidth = 0.155f; s.grip = 0.76f;
                s.travel = 0.19f; s.frequencyFront = 1.40f; s.frequencyRear = 1.57f; s.damping = 0.29f; s.antiRollFront = 10000; s.antiRollRear = 0;
                s.maxSteer = 38; s.brakeForce = 6400; s.brakeFront = 0.66f; s.handbrakeForce = 3700;
                s.engineSound = "i3_small"; s.enginePitch = 0.95f;
                break;
            case "vaz2104":
                s.displayName = "To‘rtlik"; s.blurb = "1.5, 71 ot kuchi, orqa yuritma. Eski do‘st.";
                s.paints = new[] { White, Beige, Green, Red, Sky, Blue }; s.trafficShare = 0.06f; s.drive = DriveType.RearWheel;
                s.mass = 1130; s.size = new Vector3(1.620f, 1.443f, 4.115f); s.wheelbase = 2.424f; s.trackFront = 1.365f; s.trackRear = 1.321f;
                s.cogHeight = 0.56f; s.frontWeight = 0.52f; s.dragCd = 0.50f; s.frontalArea = 1.90f; s.shiftTime = 0.36f;
                s.idleRpm = 850; s.redlineRpm = 6000; s.engineInertia = 0.17f; s.engineBrake = 38;
                s.torque = Curve(600, 60, 1200, 82, 2000, 96, 3400, 104, 4400, 99, 5600, 89.5f, 6100, 74, 6800, 32);
                s.gears = new[] { 3.670f, 2.100f, 1.360f, 1.000f, 0.820f }; s.reverseGear = 3.530f; s.finalDrive = 4.10f;
                s.wheelRadius = 0.282f; s.tyreWidth = 0.175f; s.grip = 0.84f;
                s.travel = 0.22f; s.frequencyFront = 1.12f; s.frequencyRear = 1.26f; s.damping = 0.25f; s.antiRollFront = 9500; s.antiRollRear = 0;
                s.maxSteer = 36; s.brakeForce = 8800; s.brakeFront = 0.67f; s.handbrakeForce = 5200;
                s.engineSound = "i4_old"; s.enginePitch = 0.98f;
                break;
            case "labo":
                s.brand = "DEV"; s.displayName = "Mehnatkash"; s.blurb = "0.8, 38 ot kuchi, orqa yuritma. Yukni ko‘p ko‘tarib, kam gapiradi."; s.efficiency = 0.92f;
                s.paints = new[] { White, White, Silver, Sky, Blue }; s.trafficShare = 0.07f; s.drive = DriveType.RearWheel;
                s.mass = 830; s.size = new Vector3(1.400f, 1.790f, 3.495f); s.wheelbase = 1.840f; s.trackFront = 1.210f; s.trackRear = 1.200f;
                s.cogHeight = 0.62f; s.frontWeight = 0.55f; s.dragCd = 0.44f; s.frontalArea = 2.10f;
                s.idleRpm = 900; s.redlineRpm = 6000; s.engineInertia = 0.075f; s.engineBrake = 21;
                s.torque = Curve(600, 38, 1200, 53, 2000, 61, 3000, 64, 4000, 60, 5000, 53.5f, 5600, 46, 6200, 36, 6800, 16);
                s.gears = new[] { 3.428f, 2.109f, 1.379f, 1.000f, 0.795f }; s.reverseGear = 3.600f; s.finalDrive = 5.125f;
                s.wheelRadius = 0.270f; s.tyreWidth = 0.155f; s.grip = 0.75f;
                s.travel = 0.19f; s.frequencyFront = 1.40f; s.frequencyRear = 1.67f; s.damping = 0.29f; s.antiRollFront = 10000; s.antiRollRear = 0;
                s.maxSteer = 38; s.brakeForce = 5900; s.brakeFront = 0.68f; s.handbrakeForce = 3300;
                s.engineSound = "i3_small"; s.enginePitch = 0.92f;
                break;
            case "lacetti":
                s.brand = "DEV"; s.displayName = "Jayron"; s.blurb = "1.6 16V, 109 ot kuchi. Yengil qadam, keng salon.";
                s.paints = new[] { Silver, White, Black, Grey, Blue, Beige }; s.trafficShare = 0.10f;
                s.mass = 1245; s.size = new Vector3(1.725f, 1.445f, 4.500f); s.wheelbase = 2.600f; s.trackFront = 1.480f; s.trackRear = 1.480f;
                s.cogHeight = 0.54f; s.frontWeight = 0.61f; s.dragCd = 0.33f; s.frontalArea = 2.09f;
                s.idleRpm = 800; s.redlineRpm = 6400; s.engineInertia = 0.14f; s.engineBrake = 41;
                s.torque = Curve(600, 78, 1200, 112, 2000, 130, 3000, 143, 4000, 150, 5000, 144, 5800, 132, 6500, 104, 7200, 42);
                s.gears = new[] { 3.545f, 1.952f, 1.276f, 0.971f, 0.763f }; s.reverseGear = 3.333f; s.finalDrive = 4.176f;
                s.wheelRadius = 0.298f; s.tyreWidth = 0.195f; s.grip = 0.91f;
                s.travel = 0.20f; s.frequencyFront = 1.17f; s.frequencyRear = 1.28f; s.damping = 0.30f; s.antiRollFront = 8000; s.antiRollRear = 4500;
                s.maxSteer = 37; s.brakeForce = 11400; s.brakeFront = 0.70f; s.handbrakeForce = 5600; s.abs = true;
                s.engineSound = "i4_16v"; s.enginePitch = 0.95f;
                break;
            case "gentra":
                s.brand = "DEV"; s.displayName = "Safar"; s.blurb = "1.5, 107 ot kuchi. Uzoq yo‘lga eng yaxshi hamroh.";
                s.paints = new[] { White, White, Silver, Black, Grey, Wine }; s.trafficShare = 0.16f;
                s.mass = 1290; s.size = new Vector3(1.725f, 1.445f, 4.520f); s.wheelbase = 2.600f; s.trackFront = 1.480f; s.trackRear = 1.480f;
                s.cogHeight = 0.54f; s.frontWeight = 0.60f; s.dragCd = 0.33f; s.frontalArea = 2.09f;
                s.idleRpm = 780; s.redlineRpm = 6200; s.engineInertia = 0.14f; s.engineBrake = 40;
                s.torque = Curve(600, 74, 1200, 106, 2000, 124, 3000, 137, 3800, 141, 5000, 137, 5800, 130, 6400, 106, 7100, 42);
                s.gears = new[] { 3.545f, 1.952f, 1.276f, 0.892f, 0.707f }; s.reverseGear = 3.333f; s.finalDrive = 4.18f;
                s.wheelRadius = 0.298f; s.tyreWidth = 0.195f; s.grip = 0.90f;
                s.travel = 0.20f; s.frequencyFront = 1.15f; s.frequencyRear = 1.26f; s.damping = 0.30f; s.antiRollFront = 7500; s.antiRollRear = 4000;
                s.maxSteer = 37; s.brakeForce = 11600; s.brakeFront = 0.70f; s.handbrakeForce = 5700; s.abs = true;
                s.engineSound = "i4_new"; s.enginePitch = 1.02f;
                break;
            case "malibu1":
                s.brand = "TULPOR"; s.displayName = "Sulton 1"; s.blurb = "2.4, 167 ot kuchi. Katta, og‘ir va sokin.";
                s.paints = new[] { Black, White, Silver, Grey, Blue }; s.trafficShare = 0.05f;
                s.mass = 1620; s.size = new Vector3(1.855f, 1.465f, 4.865f); s.wheelbase = 2.737f; s.trackFront = 1.574f; s.trackRear = 1.577f;
                s.cogHeight = 0.55f; s.frontWeight = 0.61f; s.dragCd = 0.30f; s.frontalArea = 2.28f; s.efficiency = 0.86f; s.shiftTime = 0.26f;
                s.idleRpm = 700; s.redlineRpm = 6500; s.engineInertia = 0.18f; s.engineBrake = 58;
                s.torque = Curve(600, 118, 1200, 165, 2000, 195, 3000, 213, 4600, 225, 5400, 215, 5900, 200, 6500, 165, 7200, 65);
                s.gears = new[] { 4.584f, 2.964f, 1.912f, 1.446f, 1.000f, 0.746f }; s.reverseGear = 2.943f; s.finalDrive = 2.89f;
                s.wheelRadius = 0.335f; s.tyreWidth = 0.225f; s.grip = 0.94f;
                s.travel = 0.20f; s.frequencyFront = 1.06f; s.frequencyRear = 1.17f; s.damping = 0.33f; s.antiRollFront = 11500; s.antiRollRear = 6500;
                s.maxSteer = 36; s.brakeForce = 15600; s.brakeFront = 0.69f; s.handbrakeForce = 7200; s.abs = true;
                s.engineSound = "i4_big"; s.enginePitch = 1f;
                break;
            case "malibu2":
                s.brand = "TULPOR"; s.displayName = "Sulton 2"; s.blurb = "2.0 turbo, 253 ot kuchi. Ko‘chaning sultoni.";
                s.paints = new[] { White, Black, Grey, Silver, Wine, Blue }; s.trafficShare = 0.06f;
                s.mass = 1600; s.size = new Vector3(1.855f, 1.461f, 4.930f); s.wheelbase = 2.829f; s.trackFront = 1.592f; s.trackRear = 1.592f;
                s.cogHeight = 0.54f; s.frontWeight = 0.60f; s.dragCd = 0.28f; s.frontalArea = 2.28f; s.efficiency = 0.88f; s.shiftTime = 0.20f;
                s.idleRpm = 700; s.redlineRpm = 6400; s.engineInertia = 0.17f; s.engineBrake = 52;
                s.torque = Curve(600, 130, 1200, 215, 1600, 300, 2000, 350, 3000, 353, 4000, 352, 5000, 344, 5400, 330, 6000, 285, 6500, 225, 7200, 80);
                s.gears = new[] { 4.584f, 2.964f, 1.912f, 1.446f, 1.000f, 0.746f }; s.reverseGear = 2.940f; s.finalDrive = 2.77f;
                s.wheelRadius = 0.339f; s.tyreWidth = 0.245f; s.grip = 0.98f;
                s.travel = 0.19f; s.frequencyFront = 1.15f; s.frequencyRear = 1.26f; s.damping = 0.35f; s.antiRollFront = 13000; s.antiRollRear = 7000;
                s.maxSteer = 36; s.brakeForce = 16800; s.brakeFront = 0.68f; s.handbrakeForce = 7400; s.abs = true;
                s.engineSound = "i4_big"; s.enginePitch = 1.06f;
                break;
            case "k5":
                s.brand = "KIYIK"; s.displayName = "Shahzoda"; s.blurb = "2.0, 150 ot kuchi, avtomat. Biznes sedan: keng, sokin, chiroyli.";
                s.paints = new[] { White, Black, Grey, Silver, Red, Blue }; s.trafficShare = 0.06f;
                s.mass = 1510; s.size = new Vector3(1.860f, 1.445f, 4.905f); s.wheelbase = 2.850f; s.trackFront = 1.618f; s.trackRear = 1.625f;
                s.cogHeight = 0.54f; s.frontWeight = 0.60f; s.dragCd = 0.27f; s.frontalArea = 2.23f; s.efficiency = 0.86f; s.shiftTime = 0.24f;
                s.idleRpm = 700; s.redlineRpm = 6500; s.engineInertia = 0.16f; s.engineBrake = 50;
                s.torque = Curve(600, 100, 1200, 142, 2000, 166, 3000, 183, 4000, 192, 5000, 186, 6200, 170, 6600, 146, 7300, 58);
                s.gears = new[] { 4.400f, 2.726f, 1.834f, 1.392f, 1.000f, 0.774f }; s.reverseGear = 3.440f; s.finalDrive = 3.37f;
                s.wheelRadius = 0.327f; s.tyreWidth = 0.225f; s.grip = 0.95f;
                s.travel = 0.19f; s.frequencyFront = 1.13f; s.frequencyRear = 1.24f; s.damping = 0.34f; s.antiRollFront = 12000; s.antiRollRear = 6500;
                s.maxSteer = 36; s.brakeForce = 15700; s.brakeFront = 0.69f; s.handbrakeForce = 6900; s.abs = true;
                s.engineSound = "i4_big"; s.enginePitch = 0.98f;
                break;
            case "tesla":
                s.brand = "TOK"; s.displayName = "Chaqmoq"; s.blurb = "Elektromotor, 283 ot kuchi. Tovushsiz uchadi. O‘g‘rini o‘zi politsiyaga olib boradi.";
                s.paints = new[] { White, Black, Grey, Red, Blue, Silver }; s.trafficShare = 0.08f; s.drive = DriveType.RearWheel; s.electric = true;
                s.mass = 1790; s.size = new Vector3(1.849f, 1.443f, 4.694f); s.wheelbase = 2.875f; s.trackFront = 1.580f; s.trackRear = 1.580f;
                s.cogHeight = 0.47f; s.frontWeight = 0.48f; s.dragCd = 0.23f; s.frontalArea = 2.22f; s.efficiency = 0.93f;
                s.idleRpm = 0; s.redlineRpm = 16500; s.engineInertia = 0.045f; s.engineBrake = 92;
                s.torque = Curve(0, 396, 2500, 396, 4900, 394, 5800, 342, 6800, 292, 8000, 248, 10000, 198, 12000, 160, 14000, 131, 15800, 108, 16300, 72, 16700, 0, 18000, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.5f; s.finalDrive = 9.0f;
                s.wheelRadius = 0.330f; s.tyreWidth = 0.235f; s.grip = 0.95f;
                s.travel = 0.18f; s.frequencyFront = 1.17f; s.frequencyRear = 1.28f; s.damping = 0.36f; s.antiRollFront = 10000; s.antiRollRear = 5000;
                s.maxSteer = 36; s.brakeForce = 18600; s.brakeFront = 0.64f; s.handbrakeForce = 8200; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = 1f;
                break;
            case "yuanup":
                s.brand = "ORZU"; s.displayName = "Yulduz"; s.blurb = "Elektromotor, 177 ot kuchi. Shahar uchun qulay, baland va jimjit krossover.";
                s.paints = new[] { White, Grey, Black, Sky, Green, Beige }; s.trafficShare = 0.08f; s.electric = true;
                s.mass = 1620; s.size = new Vector3(1.830f, 1.675f, 4.310f); s.wheelbase = 2.620f; s.trackFront = 1.570f; s.trackRear = 1.570f;
                s.cogHeight = 0.55f; s.frontWeight = 0.56f; s.dragCd = 0.29f; s.frontalArea = 2.55f; s.efficiency = 0.93f;
                s.idleRpm = 0; s.redlineRpm = 13200; s.engineInertia = 0.045f; s.engineBrake = 70;
                s.torque = Curve(0, 312, 2500, 312, 4200, 310, 5000, 267, 6000, 222, 7500, 178, 9000, 148, 10500, 127, 12000, 110, 12800, 74, 13300, 0, 14500, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.5f; s.finalDrive = 10.4f;
                s.wheelRadius = 0.344f; s.tyreWidth = 0.215f; s.grip = 0.91f;
                s.travel = 0.20f; s.frequencyFront = 1.15f; s.frequencyRear = 1.26f; s.damping = 0.35f; s.antiRollFront = 13500; s.antiRollRear = 7500;
                s.maxSteer = 36; s.brakeForce = 16000; s.brakeFront = 0.67f; s.handbrakeForce = 7000; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = 1.06f;
                break;
            case "chazor":
                s.brand = "ORZU"; s.displayName = "Bahor"; s.blurb = "Gibrid, 180 ot kuchi. Benzini kam ketadi, joyidan elektromobildek siljiydi.";
                s.paints = new[] { White, Black, Grey, Silver, Blue, Wine }; s.trafficShare = 0.10f; s.electric = true;
                s.mass = 1595; s.size = new Vector3(1.837f, 1.495f, 4.780f); s.wheelbase = 2.696f; s.trackFront = 1.580f; s.trackRear = 1.590f;
                s.cogHeight = 0.52f; s.frontWeight = 0.59f; s.dragCd = 0.27f; s.frontalArea = 2.28f; s.efficiency = 0.93f;
                s.idleRpm = 0; s.redlineRpm = 15200; s.engineInertia = 0.045f; s.engineBrake = 68;
                s.torque = Curve(0, 325, 2200, 325, 3900, 323, 4700, 277, 6000, 217, 7500, 174, 9000, 145, 11000, 119, 13000, 100, 14600, 80, 15300, 0, 16500, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.5f; s.finalDrive = 9.85f;
                s.wheelRadius = 0.330f; s.tyreWidth = 0.215f; s.grip = 0.92f;
                s.travel = 0.19f; s.frequencyFront = 1.14f; s.frequencyRear = 1.25f; s.damping = 0.34f; s.antiRollFront = 11500; s.antiRollRear = 6000;
                s.maxSteer = 36; s.brakeForce = 15900; s.brakeFront = 0.68f; s.handbrakeForce = 7000; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = 0.98f;
                break;
            case "han":
                s.brand = "ORZU"; s.displayName = "Xoqon"; s.blurb = "Ikki elektromotor, 517 ot kuchi, to‘rt g‘ildirak yuritma. Yuz kilometrga 3,9 soniyada chiqadi.";
                s.paints = new[] { White, Black, Grey, Red, Blue, Green }; s.trafficShare = 0.03f; s.drive = DriveType.AllWheel; s.electric = true;
                s.mass = 2330; s.size = new Vector3(1.910f, 1.495f, 4.995f); s.wheelbase = 2.920f; s.trackFront = 1.640f; s.trackRear = 1.650f;
                s.cogHeight = 0.49f; s.frontWeight = 0.50f; s.dragCd = 0.233f; s.frontalArea = 2.36f; s.efficiency = 0.97f;
                s.idleRpm = 0; s.redlineRpm = 14800; s.engineInertia = 0.080f; s.engineBrake = 104;
                s.torque = Curve(0, 750, 2500, 750, 5300, 747, 6300, 640, 7300, 556, 8500, 478, 10000, 406, 12000, 338, 14000, 288, 14700, 124, 15100, 0, 16500, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.4f; s.finalDrive = 10.6f;
                s.wheelRadius = 0.352f; s.tyreWidth = 0.245f; s.grip = 0.96f;
                s.travel = 0.18f; s.frequencyFront = 1.17f; s.frequencyRear = 1.28f; s.damping = 0.37f; s.antiRollFront = 16000; s.antiRollRear = 9500;
                s.maxSteer = 36; s.brakeForce = 25000; s.brakeFront = 0.64f; s.handbrakeForce = 10800; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = 0.92f;
                break;
            case "zeekr":
                s.brand = "NUR"; s.displayName = "Shunqor"; s.blurb = "Ikki elektromotor, 544 ot kuchi, to‘rt g‘ildirak yuritma. Shahardagi eng tez mashina.";
                s.paints = new[] { White, Grey, Black, C(0xB8561E), Green, Blue }; s.trafficShare = 0.02f; s.drive = DriveType.AllWheel; s.electric = true;
                s.mass = 2430; s.size = new Vector3(1.999f, 1.548f, 4.970f); s.wheelbase = 3.005f; s.trackFront = 1.703f; s.trackRear = 1.716f;
                s.cogHeight = 0.50f; s.frontWeight = 0.49f; s.dragCd = 0.23f; s.frontalArea = 2.48f; s.efficiency = 0.97f;
                s.idleRpm = 0; s.redlineRpm = 14800; s.engineInertia = 0.080f; s.engineBrake = 118;
                s.torque = Curve(0, 868, 2400, 868, 4950, 862, 5900, 735, 7000, 621, 8500, 511, 10000, 434, 12000, 362, 14000, 308, 14700, 132, 15100, 0, 16500, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.4f; s.finalDrive = 10.6f;
                s.wheelRadius = 0.381f; s.tyreWidth = 0.255f; s.grip = 0.955f;
                s.travel = 0.18f; s.frequencyFront = 1.11f; s.frequencyRear = 1.21f; s.damping = 0.37f; s.antiRollFront = 16500; s.antiRollRear = 9800;
                s.maxSteer = 36; s.brakeForce = 26500; s.brakeFront = 0.63f; s.handbrakeForce = 11400; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = 0.88f;
                break;
            case "l07": case "l07h":
                bool range = id == "l07h";                                          // drives on the motor all the time, the petrol engine fills the battery
                s.brand = "MOVIY"; s.displayName = range ? "To‘lqin Gibrid" : "To‘lqin";
                s.blurb = range ? "Gibrid, 218 ot kuchi, orqa yuritma. Shaharda tokda yuradi, uzoq yo‘lda benzin yordam beradi."
                                : "Elektromotor, 252 ot kuchi, orqa yuritma. Past, silliq va jimjit sedan.";
                s.paints = new[] { White, Grey, Black, Blue, C(0x5F7F78), Silver }; s.trafficShare = range ? 0.05f : 0.03f; s.drive = DriveType.RearWheel; s.electric = true;
                s.mass = range ? 1865 : 1900; s.size = new Vector3(1.890f, 1.480f, 4.875f); s.wheelbase = 2.900f; s.trackFront = 1.620f; s.trackRear = 1.630f;
                s.cogHeight = 0.49f; s.frontWeight = range ? 0.51f : 0.48f; s.dragCd = 0.215f; s.frontalArea = 2.31f; s.efficiency = 0.97f;
                s.idleRpm = 0; s.redlineRpm = range ? 15200 : 16700; s.engineInertia = 0.045f; s.engineBrake = range ? 80 : 76;
                s.torque = range ? Curve(0, 320, 2500, 320, 4600, 318, 5500, 278, 6500, 235, 8000, 191, 10000, 153, 12000, 127, 14000, 109, 14900, 74, 15300, 0, 16500, 0)
                                 : Curve(0, 310, 2500, 310, 5500, 308, 6500, 272, 7500, 236, 9000, 196, 10500, 168, 12000, 147, 14000, 126, 15600, 113, 16400, 74, 16900, 0, 18000, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.5f; s.finalDrive = range ? 11.0f : 12.6f;
                s.wheelRadius = 0.345f; s.tyreWidth = 0.245f; s.grip = 0.965f;
                s.travel = 0.18f; s.frequencyFront = 1.15f; s.frequencyRear = 1.26f; s.damping = 0.36f; s.antiRollFront = 11500; s.antiRollRear = 5600;
                s.maxSteer = 36; s.brakeForce = 19400; s.brakeFront = 0.64f; s.handbrakeForce = 8600; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = range ? 0.98f : 1.02f;
                break;
            case "s07": case "s07h":
                bool fed = id == "s07h";                                            // the same idea as in the L07
                s.brand = "MOVIY"; s.displayName = fed ? "Bo‘ron Gibrid" : "Bo‘ron";
                s.blurb = fed ? "Gibrid krossover, 238 ot kuchi, orqa yuritma. Shaharda tokda yuradi, uzoq yo‘lda benzin yordam beradi."
                              : "Elektr krossover, 258 ot kuchi, orqa yuritma. Baland, keng va jimjit.";
                s.paints = new[] { White, Grey, C(0x5F7F78), Black, Blue, Silver }; s.trafficShare = fed ? 0.05f : 0.03f; s.drive = DriveType.RearWheel; s.electric = true;
                s.mass = fed ? 2055 : 2025; s.size = new Vector3(1.930f, 1.625f, 4.750f); s.wheelbase = 2.900f; s.trackFront = 1.640f; s.trackRear = 1.650f;
                s.cogHeight = 0.56f; s.frontWeight = fed ? 0.51f : 0.48f; s.dragCd = 0.258f; s.frontalArea = 2.57f; s.efficiency = 0.97f;
                s.idleRpm = 0; s.redlineRpm = fed ? 14500 : 16000; s.engineInertia = 0.045f; s.engineBrake = fed ? 88 : 84;
                s.torque = fed ? Curve(0, 320, 2500, 320, 5200, 318, 6000, 278, 7000, 239, 8500, 197, 10000, 167, 12000, 139, 13400, 124, 14250, 74, 14700, 0, 16000, 0)
                               : Curve(0, 320, 2500, 320, 5650, 318, 6500, 279, 7500, 242, 9000, 201, 10500, 173, 12000, 151, 14000, 129, 15000, 118, 15800, 74, 16250, 0, 17500, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.5f; s.finalDrive = fed ? 11.0f : 12.2f;
                s.wheelRadius = 0.370f; s.tyreWidth = 0.235f; s.grip = 0.94f;
                s.travel = 0.20f; s.frequencyFront = 1.14f; s.frequencyRear = 1.25f; s.damping = 0.36f; s.antiRollFront = 14800; s.antiRollRear = 7200;
                s.maxSteer = 36; s.brakeForce = 20700; s.brakeFront = 0.64f; s.handbrakeForce = 9200; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = fed ? 0.95f : 0.99f;
                break;
            case "equinox":
                s.brand = "TULPOR"; s.displayName = "Qoplon"; s.blurb = "1.5 turbo, 172 ot kuchi, to‘rt g‘ildirak yuritma. Tog‘ ham, shahar ham.";
                s.paints = new[] { White, Black, Grey, Silver, Blue, Red }; s.trafficShare = 0.05f; s.drive = DriveType.AllWheel;
                s.mass = 1690; s.size = new Vector3(1.843f, 1.661f, 4.652f); s.wheelbase = 2.725f; s.trackFront = 1.584f; s.trackRear = 1.588f;
                s.cogHeight = 0.64f; s.frontWeight = 0.58f; s.dragCd = 0.34f; s.frontalArea = 2.58f; s.efficiency = 0.86f; s.shiftTime = 0.22f;
                s.idleRpm = 720; s.redlineRpm = 6200; s.engineInertia = 0.15f; s.engineBrake = 46;
                s.torque = Curve(600, 105, 1200, 180, 1600, 245, 2000, 274, 3000, 275, 4500, 268, 5600, 216, 6200, 175, 7000, 65);
                s.gears = new[] { 4.584f, 2.964f, 1.912f, 1.446f, 1.000f, 0.746f }; s.reverseGear = 2.943f; s.finalDrive = 3.53f;
                s.wheelRadius = 0.355f; s.tyreWidth = 0.225f; s.grip = 0.93f;
                s.travel = 0.23f; s.frequencyFront = 1.10f; s.frequencyRear = 1.22f; s.damping = 0.33f; s.antiRollFront = 13500; s.antiRollRear = 7000;
                s.maxSteer = 35; s.brakeForce = 16200; s.brakeFront = 0.68f; s.handbrakeForce = 7300; s.abs = true;
                s.engineSound = "i4_big"; s.enginePitch = 1.03f;
                break;
            case "l9":
                s.brand = "UFQ"; s.displayName = "Saroy"; s.blurb = "Gibrid, 449 ot kuchi, to‘rt g‘ildirak yuritma. Olti o‘rinli uy: keng, jim va juda tez.";
                s.paints = new[] { White, Grey, Black, Silver, C(0x4B5A4C), C(0x6E5A48) }; s.trafficShare = 0.03f; s.drive = DriveType.AllWheel; s.electric = true;
                s.mass = 2650; s.size = new Vector3(1.998f, 1.760f, 5.250f); s.wheelbase = 3.105f; s.trackFront = 1.695f; s.trackRear = 1.710f;
                s.cogHeight = 0.60f; s.frontWeight = 0.50f; s.dragCd = 0.30f; s.frontalArea = 2.95f; s.efficiency = 0.97f;
                s.idleRpm = 0; s.redlineRpm = 13200; s.engineInertia = 0.080f; s.engineBrake = 116; s.limiter = 180;
                s.torque = Curve(0, 640, 2500, 640, 4900, 638, 5800, 545, 7000, 452, 8500, 372, 10000, 316, 11500, 275, 12600, 251, 13100, 120, 13500, 0, 15000, 0);
                s.gears = new[] { 1f }; s.reverseGear = 0.4f; s.finalDrive = 9.9f;
                s.wheelRadius = 0.386f; s.tyreWidth = 0.265f; s.grip = 0.94f;
                s.travel = 0.22f; s.frequencyFront = 1.04f; s.frequencyRear = 1.14f; s.damping = 0.38f; s.antiRollFront = 23000; s.antiRollRear = 13500;
                s.maxSteer = 37; s.brakeForce = 28000; s.brakeFront = 0.64f; s.handbrakeForce = 12000; s.abs = true;
                s.engineSound = "ev"; s.enginePitch = 0.86f;
                break;
            case "gklass":
                s.brand = "QOYA"; s.displayName = "Pahlavon"; s.blurb = "4.0 V8 turbo, 422 ot kuchi, to‘rt g‘ildirak yuritma. Burchakli, baland, tog‘dan qo‘rqmaydi.";
                s.paints = new[] { Black, White, Grey, C(0x3F4A3A), Silver, C(0x6B6257) }; s.trafficShare = 0.02f; s.drive = DriveType.AllWheel;
                s.mass = 2430; s.size = new Vector3(1.960f, 2.006f, 4.850f); s.wheelbase = 2.890f; s.trackFront = 1.640f; s.trackRear = 1.640f;
                s.cogHeight = 0.76f; s.frontWeight = 0.52f; s.dragCd = 0.54f; s.frontalArea = 3.00f; s.efficiency = 0.79f; s.shiftTime = 0.14f;
                s.idleRpm = 650; s.redlineRpm = 6200; s.engineInertia = 0.24f; s.engineBrake = 92; s.limiter = 210;
                s.torque = Curve(600, 260, 1000, 380, 1500, 540, 2000, 610, 3500, 612, 4750, 608, 5300, 560, 5900, 480, 6300, 390, 7000, 140);
                s.gears = new[] { 5.354f, 3.243f, 2.252f, 1.636f, 1.211f, 1.000f, 0.865f, 0.717f, 0.601f }; s.reverseGear = 4.798f; s.finalDrive = 3.45f;
                s.wheelRadius = 0.392f; s.tyreWidth = 0.275f; s.grip = 0.92f;
                s.travel = 0.24f; s.frequencyFront = 1.14f; s.frequencyRear = 1.26f; s.damping = 0.36f; s.antiRollFront = 30000; s.antiRollRear = 17000;
                s.maxSteer = 36; s.brakeForce = 25200; s.brakeFront = 0.66f; s.handbrakeForce = 11000; s.abs = true;
                s.engineSound = "v8"; s.enginePitch = 0.93f;
                break;
            case "e34":
                s.brand = "QANOT"; s.displayName = "Akula"; s.blurb = "2.5, olti silindr, 192 ot kuchi, orqa yuritma. To‘qsoninchi yillarning afsonasi.";
                s.paints = new[] { Black, C(0x2B2E33), Silver, Wine, Blue, C(0x35493F) }; s.trafficShare = 0.04f; s.drive = DriveType.RearWheel;
                s.mass = 1555; s.size = new Vector3(1.754f, 1.432f, 4.730f); s.wheelbase = 2.800f; s.trackFront = 1.476f; s.trackRear = 1.495f;
                s.cogHeight = 0.53f; s.frontWeight = 0.52f; s.dragCd = 0.31f; s.frontalArea = 2.07f; s.efficiency = 0.87f; s.shiftTime = 0.28f;
                s.idleRpm = 720; s.redlineRpm = 6500; s.engineInertia = 0.17f; s.engineBrake = 58;
                s.torque = Curve(600, 118, 1200, 180, 2000, 210, 3000, 232, 4200, 250, 5000, 243, 5900, 228.5f, 6500, 196, 7200, 80);
                s.gears = new[] { 4.230f, 2.520f, 1.660f, 1.220f, 1.000f }; s.reverseGear = 4.040f; s.finalDrive = 3.23f;
                s.wheelRadius = 0.318f; s.tyreWidth = 0.225f; s.grip = 0.93f;
                s.travel = 0.20f; s.frequencyFront = 1.12f; s.frequencyRear = 1.24f; s.damping = 0.32f; s.antiRollFront = 11000; s.antiRollRear = 4500;
                s.maxSteer = 38; s.brakeForce = 15300; s.brakeFront = 0.67f; s.handbrakeForce = 7200; s.abs = true;
                s.engineSound = "i6"; s.enginePitch = 1.04f;
                break;
            case "x5":
                s.brand = "QANOT"; s.displayName = "Arslon"; s.blurb = "3.0 turbo, olti silindr, 306 ot kuchi, to‘rt g‘ildirak yuritma. Katta, kuchli va chaqqon.";
                s.paints = new[] { Black, White, Grey, Silver, Blue, C(0x4A3B33) }; s.trafficShare = 0.04f; s.drive = DriveType.AllWheel;
                s.mass = 2145; s.size = new Vector3(1.926f, 1.770f, 4.870f); s.wheelbase = 2.885f; s.trackFront = 1.628f; s.trackRear = 1.634f;
                s.cogHeight = 0.66f; s.frontWeight = 0.50f; s.dragCd = 0.33f; s.frontalArea = 2.87f; s.efficiency = 0.84f; s.shiftTime = 0.14f;
                s.idleRpm = 680; s.redlineRpm = 6900; s.engineInertia = 0.20f; s.engineBrake = 70;
                s.torque = Curve(600, 150, 1000, 290, 1300, 395, 3000, 402, 5000, 400, 5800, 370.5f, 6400, 325, 6900, 250, 7600, 80);
                s.gears = new[] { 4.714f, 3.143f, 2.106f, 1.667f, 1.285f, 1.000f, 0.839f, 0.667f }; s.reverseGear = 3.317f; s.finalDrive = 3.91f;
                s.wheelRadius = 0.372f; s.tyreWidth = 0.255f; s.grip = 0.94f;
                s.travel = 0.22f; s.frequencyFront = 1.14f; s.frequencyRear = 1.25f; s.damping = 0.36f; s.antiRollFront = 21000; s.antiRollRear = 12000;
                s.maxSteer = 36; s.brakeForce = 22000; s.brakeFront = 0.65f; s.handbrakeForce = 9600; s.abs = true;
                s.engineSound = "i6"; s.enginePitch = 0.98f;
                break;
            case "f90":
                s.brand = "QANOT"; s.displayName = "Yo‘lbars"; s.blurb = "4.4 V8 turbo, 600 ot kuchi, to‘rt g‘ildirak yuritma. Yuz kilometrga 3,4 soniya. Ehtiyot bo‘l.";
                s.paints = new[] { C(0x1F3F78), Black, White, C(0x6F7378), Red, C(0x2F3A33) }; s.trafficShare = 0.015f; s.drive = DriveType.AllWheel;
                s.mass = 1940; s.size = new Vector3(1.902f, 1.484f, 4.997f); s.wheelbase = 2.982f; s.trackFront = 1.595f; s.trackRear = 1.590f;
                s.cogHeight = 0.53f; s.frontWeight = 0.54f; s.dragCd = 0.33f; s.frontalArea = 2.35f; s.efficiency = 0.97f; s.shiftTime = 0.08f;
                s.idleRpm = 680; s.redlineRpm = 7000; s.engineInertia = 0.20f; s.engineBrake = 96; s.limiter = 250;
                s.torque = Curve(600, 300, 1000, 430, 1400, 600, 1800, 750, 3500, 770, 5600, 770, 6200, 700, 6700, 640, 7000, 570, 7700, 180);
                s.gears = new[] { 5.000f, 3.200f, 2.143f, 1.720f, 1.313f, 1.000f, 0.823f, 0.640f }; s.reverseGear = 3.478f; s.finalDrive = 3.15f;
                s.wheelRadius = 0.352f; s.tyreWidth = 0.280f; s.grip = 0.97f;
                s.travel = 0.18f; s.frequencyFront = 1.16f; s.frequencyRear = 1.28f; s.damping = 0.37f; s.antiRollFront = 13800; s.antiRollRear = 7600;
                s.maxSteer = 36; s.brakeForce = 21500; s.brakeFront = 0.64f; s.handbrakeForce = 9000; s.abs = true;
                s.engineSound = "v8"; s.enginePitch = 1f;
                break;
            case "bus":
                s.displayName = "Avtobus"; s.blurb = "12 metr, 300 ot kuchi, 13 tonna. Shoshilmaydi.";
                s.paints = new[] { White, BusGreen }; s.trafficShare = 0.04f; s.drive = DriveType.RearWheel;
                s.mass = 14800; s.size = new Vector3(2.550f, 3.120f, 12.134f); s.wheelbase = 5.900f; s.trackFront = 2.100f; s.trackRear = 1.850f;
                s.cogHeight = 1.12f; s.frontWeight = 0.38f; s.dragCd = 0.62f; s.frontalArea = 7.4f; s.efficiency = 0.79f; s.shiftTime = 0.60f;
                s.idleRpm = 600; s.redlineRpm = 2300; s.engineInertia = 1.6f; s.engineBrake = 360;
                s.torque = Curve(400, 320, 800, 680, 1200, 1080, 1600, 1100, 2000, 980, 2200, 910, 2400, 640, 2700, 200);
                s.gears = new[] { 3.364f, 1.909f, 1.421f, 1.000f, 0.720f }; s.reverseGear = 4.235f; s.finalDrive = 6.45f;
                s.wheelRadius = 0.465f; s.tyreWidth = 0.300f; s.grip = 0.70f;
                s.travel = 0.22f; s.frequencyFront = 1.15f; s.frequencyRear = 1.20f; s.damping = 0.30f; s.antiRollFront = 110000; s.antiRollRear = 130000;
                s.maxSteer = 48; s.brakeForce = 82000; s.brakeFront = 0.50f; s.handbrakeForce = 52000; s.abs = true;
                s.engineSound = "bus"; s.enginePitch = 1f;
                break;
        }
    }
}
