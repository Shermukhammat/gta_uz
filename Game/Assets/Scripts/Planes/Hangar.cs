using System.Collections.Generic;
using UnityEngine;

/// The player's own hangar outside the city. Its doors open when he comes near, his jets (MyJets) stand on their three places, and a jet that he
/// brings to the apron is rolled in, also one from the harbiy baza. Before he has bought it (ShopDoors, Garages.Hangar) it is shut. The cars in it
/// belong to HomeGarage. A jet is in the world only while he is near; one that he left somewhere else is back here when he is far away from it.
/// Axes of this object: x to the right when one looks out of the doors, z towards the runway.
public class Hangar : MonoBehaviour
{
    public static Hangar Instance { get; private set; }

    public Jet[] models = new Jet[0];                       // prefabs, one of each kind
    public Transform[] stands = new Transform[0];           // nose to the doors
    public Transform[] cars = new Transform[0];             // places for HomeGarage
    public Transform[] desks = new Transform[0];            // where its page opens (ShopDoors): behind the hall and inside
    public Transform[] doors = new Transform[0];            // each hangs from its upper edge
    public GameObject[] forSale = new GameObject[0];        // signs, until it is his

    public const float Near = 190f, Far = 260f;             // m to the hall: his jets are made, and put away
    const float Open = 95f, Shut = 130f, Lost = 420f;       // m: the doors open and close; a jet left so far behind comes home
    const float Folded = 0.06f, Takes = 4.5f;               // height of an open door, share of a shut one; s to open

    readonly Dictionary<OwnJet, Jet> living = new Dictionary<OwnJet, Jet>();
    readonly List<OwnJet> gone = new List<OwnJet>();
    float wide = -1f, next;                                 // 0 = the doors are shut, 1 = open
    string news;                                            // said when the end scene is over

    void Awake() => Instance = this;

    void Start()
    {
        MyJets.Load();
        MyJets.Changed += Sync; MyCars.Changed += Sync;
        Swing(0f);
        Sync();
    }

    void OnDestroy()
    {
        MyJets.Changed -= Sync; MyCars.Changed -= Sync;
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------ his jets
    /// His jet in the world, null = it is not there now.
    public Jet Of(OwnJet o) => o != null && living.TryGetValue(o, out var j) && j ? j : null;

    /// The entry of a jet in the world, null = it is not his.
    public OwnJet Own(Jet j)
    {
        if (j) foreach (var p in living) if (p.Value == j) return p.Key;
        return null;
    }

    Jet Make(OwnJet o)
    {
        Jet model = null; foreach (var m in models) if (m && m.id == o.jet) model = m;
        if (!model || o.place >= stands.Length) return null;
        var s = stands[o.place];
        var j = Instantiate(model, s.position + Vector3.up * model.numbers.stand, s.rotation, transform.parent);
        j.name = "Own " + o.jet; j.Mine = true; j.Fuel(1f - o.used);
        j.Crashed += _ => Crash(o, j);
        living[o] = j;
        return j;
    }

    /// It is lost. The wreck burns out, then it is gone.
    void Crash(OwnJet o, Jet j)
    {
        living.Remove(o);
        j.Gone = () => Destroy(j.gameObject);
        MyJets.Lose(o);
        news = j.title + " halokatga uchradi, endi u yo‘q";
    }

    void PutAway(OwnJet o) { var j = Of(o); if (j) MyJets.Burnt(o, 1f - j.tank.Share, false); living.Remove(o); if (j) Destroy(j.gameObject); }

    /// Bought or sold something, or the hangar itself.
    void Sync()
    {
        MyJets.Welcome();
        foreach (var s in forSale) if (s) s.SetActive(!MyJets.Open);
        gone.Clear();
        foreach (var p in living) { bool his = false; foreach (var o in MyJets.All) his |= o == p.Key; if (!his) gone.Add(p.Key); }
        foreach (var o in gone) PutAway(o);
        next = 0f;
    }

    /// Nothing stands or rolls on this place, except this one.
    bool Free(int place, Jet but)
    {
        foreach (var j in Jet.All) if (j != but && !j.Broken && Flat(j.transform.position, stands[place].position) < 12f) return false;
        return true;
    }

    void Mind(OwnJet o, Vector3 me)
    {
        if (o.place >= stands.Length) return;
        var j = Of(o); Vector3 place = stands[o.place].position; float home = Flat(me, place);
        if (!j) { if (home < Near && Free(o.place, null)) Make(o); return; }
        if (!j.Broken) MyJets.Burnt(o, 1f - j.tank.Share, j.Flown);
        if (j.Flown || j.Broken) return;
        bool here = Flat(j.transform.position, place) < 2f;
        if (here ? home > Far : Flat(j.transform.position, me) > Lost) PutAway(o);
    }

    // ------------------------------------------------------------------ rolling a jet in
    /// He sits in this jet on the apron or in the hall, and it stands.
    public bool Reaches(Jet j)
    {
        if (!j || j.Broken || j.numbers.heavy || !MyJets.Open || !j.Flight.grounded || j.Flight.Speed > 2.5f) return false;
        Vector3 p = transform.InverseTransformPoint(j.transform.position);
        return Mathf.Abs(p.x) < 46f && p.z > -15f && p.z < 62f && Mathf.Abs(p.y) < 8f;
    }

    /// Puts the jet that he sits in on its place, nose to the doors; he gets out beside it. A jet from the harbiy baza is his from now on; the base
    /// gets another one. false = there is no room.
    public bool RollIn(Jet j, out Vector3 beside, out float yaw)
    {
        beside = default; yaw = 0f;
        if (!Reaches(j)) return false;
        var o = Own(j);
        if (o == null && MyJets.Full) return false;
        if (o == null)
        {
            o = MyJets.Keep(j.id, 1f - j.tank.Share); if (o == null) return false;             // Sync has not made it yet: it takes the place of the one from the base
            news = $"{j.title} endi sizniki ({MyJets.All.Count}/{MyJets.Places})";
        }
        else news = j.title + " o‘z joyida";
        int place = Free(o.place, j) ? o.place : FreeStand(j, o.place);
        MyJets.Park(o, place);
        var s = stands[place];
        beside = s.TransformPoint(new Vector3(-5.6f, 0f, 5f)); yaw = s.eulerAngles.y + 90f;
        if (Own(j) == o) j.Settle(s.position, s.eulerAngles.y);
        else { j.GoHome(); if (!Of(o)) Make(o); }
        return true;
    }

    /// Something that is not his stands on his place: take another one.
    int FreeStand(Jet j, int otherwise)
    {
        for (int p = 0; p < stands.Length; p++) if (MyJets.At(p) == null && Free(p, j)) return p;
        return otherwise;
    }

    // ------------------------------------------------------------------ time
    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

    void Update()
    {
        if (!Game.Focus) return;
        Vector3 me = Game.Focus.position; float away = Flat(me, transform.position);
        bool open = MyJets.Open && (away < Open || wide > 0f && away < Shut);
        if (wide != (open ? 1f : 0f)) Swing(Mathf.MoveTowards(wide, open ? 1f : 0f, Time.deltaTime / Takes));
        if (Time.time < next) return;
        next = Time.time + 0.25f;
        for (int i = MyJets.All.Count - 1; i >= 0; i--) Mind(MyJets.All[i], me);
        if (news != null && Game.Mode != PlayerMode.Menu && !EndScene.Playing && !Health.Down) { Toast.Say(news); news = null; }
    }

    /// The doors fold upwards.
    void Swing(float k)
    {
        if (Mathf.Approximately(k, wide)) return;
        if (Application.isPlaying && (wide == 0f && k > 0f || wide == 1f && k < 1f)) Sfx.Play("hangar_door", transform.TransformPoint(new Vector3(8f, 6f, 14f)), 0.9f);
        wide = k;
        float y = Mathf.Lerp(1f, Folded, k * k * (3f - 2f * k));
        foreach (var d in doors) if (d) d.localScale = new Vector3(1f, y, 1f);
    }
}
