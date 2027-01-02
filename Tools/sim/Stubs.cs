// Parts of the game that the driving and traffic tests touch but do not need.
using UnityEngine;
/// The city without its pictures: what stands where, and what was knocked over.
public class CityWorld : MonoBehaviour { public CityData data; readonly System.Collections.Generic.HashSet<int> gone = new System.Collections.Generic.HashSet<int>(); public void Hide(int copy, bool on) { if (on) gone.Add(copy); else gone.Remove(copy); } public bool Hidden(int copy) => gone.Contains(copy); }
public static class WheelStub { public static void Show(CarController car, int i, bool off) { } }
public static class CrashEffects { public static void Flames(Vector3 at, Vector3 speed, float size, float life) { } public static void Splinters(Vector3 at, bool leaves) { } public static void Sparks(Vector3 at, Vector3 speed, int count) { } public static int booms; public static void Explosion(Vector3 at, float big = 1f) => booms++; public static void Crash(Vector3 at, Vector3 normal, float lost) { } public static int dust; public static void Dust(Vector3 at, Vector3 speed, float size, float life, Color c) => dust++; }
public class CarContactShadow : MonoBehaviour { }  public static class CarEffects { public static void Wake() { } }
public class LegacyTouch : MonoBehaviour { public CarController car; } public class TouchButton : MonoBehaviour { }
public class CameraOrbitPad : MonoBehaviour { public ChaseCamera chaseCamera; }
public enum QualityTier { Low, Medium, High } public class QualityProfile { public int trafficCars = 12, people = 14; } public static class Quality { public static QualityProfile Now = new QualityProfile(); public static QualityTier Tier = QualityTier.Medium; public static bool IsAutomatic = true; public static void Init() { } public static void Choose(QualityTier? t) { } }
public static class SmoothKeeper { public static float Scale = 0.82f; }
public class AudioDirector : MonoBehaviour { public static float Master = 1f, Music = 0.5f; public static bool Inside, Cockpit; public SoundBank bank; public static AudioClip Clip(string id) => null; public static AudioClip Engine(string id, int k) => null; public static AudioSource NewSource(Transform parent, string name, float spatial, float min, float max) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g.AddComponent<AudioSource>(); } }
#if !STREET
public class Benches : MonoBehaviour { public static Benches Instance; public bool Near; public void Sit() { } }
public class SeatedDrivers : MonoBehaviour { public static SeatedDrivers Instance; public void Drop(ICar c) { } }
/// The people of the street: only those who work at a place.
public class PedestrianManager : MonoBehaviour
{
    public class Body { public Person person; public Transform t; public bool held; }
    public static PedestrianManager Instance; public Person[] prefabs = new Person[0]; public bool Shy; public Person KindOf(int look) => prefabs.Length == 0 ? null : prefabs[Mathf.Abs(look) % prefabs.Length]; void Awake() => Instance = this; void OnDestroy() { if (Instance == this) Instance = null; }
    public void Report(TrafficSim s) { } public void FillNow(float seconds = 1f) { } public void Frighten(Vector3 at, float radius) { }
    public Body Hire(Person kind, int look, Vector3 pos, Vector3 dir) { if (Shy) return null; var p = Bones.Make(kind.name); p.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up)); return new Body { person = p, t = p.transform, held = true }; }
    public void Release(Body b) => b.held = false;
    public void Vanish(Body b) { b.held = false; if (b.person) Object.Destroy(b.person.gameObject); b.person = null; }
}
public class DoorMover : MonoBehaviour { public static DoorMover Of(ICar c) => null; public static bool Has(ICar c) => false; public void ShutNow() { } public void Move(float goal, float seconds) { } public bool Opens; public float Open, EdgeZ; } 
public static class CarDoorway { public static bool Alive(this ICar c) => CarRegistry.Alive(c); public static bool DoorCanOpen(ICar c) => true; }
#endif
/// The damage of a car without its pictures: only what is saved.
public class CarDamage : MonoBehaviour
{
    DamageSheet sheet = new DamageSheet();
    public bool Exploded, Burning; public int Changes; public float Engine => sheet.engine; public float Health => sheet.health; public bool Hurt => !sheet.Clean; public CarPieces Pieces => TryGetComponent<CarPieces>(out var p) ? p : gameObject.AddComponent<CarPieces>();
    public static CarDamage Of(ICar c) => c.Alive() && c.transform.TryGetComponent<CarDamage>(out var d) ? d : null;
    static DamageSheet Copy(DamageSheet s) => s == null ? new DamageSheet() : JsonUtility.FromJson<DamageSheet>(JsonUtility.ToJson(s));
    public DamageSheet Save() => Copy(sheet);
    public void Load(DamageSheet s) { sheet = Copy(s); Changes++; }
    public void Repair() { sheet = new DamageSheet(); Exploded = false; Changes++; }
    public void Explode() { Exploded = true; Changes++; if (!TryGetComponent<CarController>(out var car)) return; car.Driver = null; car.Wrecked = true; if (Play.on && TrafficManager.Instance && !CarRegistry.Kept.Contains(car)) TrafficManager.Instance.Adopt(car); }
    public void Shot(Vector3 at, float amount, float reach = 0f) { Damage(amount); if (TryGetComponent<ICar>(out var c)) CarAlarm.Shake(c); } public bool Smash(CarPart window) { if (!Pieces.Smash(window)) return false; Changes++; return true; } public void Damage(float amount) { sheet.health -= amount; sheet.engine = Mathf.Max(0f, sheet.engine - amount); Changes++; }
}
#if !STREET
/// The hero: where he is and what he does, as far as others ask. A play (Fuelling) moves him like the real one, only the door is a wait.
public class PlayerOnFoot : MonoBehaviour, IFiller
{
    public enum State : byte { Hidden, Posing, Walking, Air, ToDoor, GettingIn, Driving, Stopping, GettingOut, Fading, Down, Sitting, Scene, Breaking }
    public static PlayerOnFoot Instance { get; private set; } public static readonly string[] HeroNames = { "Bolta", "Aziza" };
    public State Now { get; private set; } = State.Hidden; public bool CanEnter; void Awake() => Instance = this;
    public Person person; public ICar Car; public static ICar Last; void OnDestroy() { if (Instance == this) { Instance = null; Last = null; } }
    public void BeginOnFoot(Vector3 at, float yaw) { Leave(); if (rides) person.ShowHead(true); rides = false; if (person) { person.SetVisible(true); HandReach.Of(person).LetAll(0f); } transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); Now = State.Walking; Car = null; Game.Walk(transform); }
    public void Hide() { Leave(); if (rides) person.ShowHead(true); if (person) person.SetVisible(false); rides = false; Now = State.Hidden; CanEnter = false; }
    bool rides;
    public void RideIn(Transform plane, Vector3 seat, Transform stick, Vector3 stickHold, Transform lever, Vector3 leverHold)
    {
        Hide(); if (!person) return; rides = true; transform.SetParent(plane, false); transform.localPosition = seat - Vector3.up * (person.seatHip * person.scale); transform.localRotation = Quaternion.identity;
        person.SetVisible(true); if (person.Action != PersonAction.Sit) person.Do(PersonAction.Sit, 0f); var h = HandReach.Of(person); h.Hold(0, lever, leverHold, 0.02f); h.Hold(1, stick, stickHold, 0.02f);
    }
    public void ShowRider(bool whole, bool cockpit) { if (!rides) return; person.ShowHead(whole); person.SetVisible(whole || cockpit); }
    public void Put(Vector3 at, Quaternion turn) => transform.SetPositionAndRotation(at, turn);

    public System.Func<ICarDriver> MakeDriver = () => new PlayerDriver();
    public void BeginInCar(ICar c) { Leave(); Car = c; Sit(); Now = State.Driving; c.Driver = MakeDriver(); c.Ignition = true; Game.Drive(c); }
    System.Func<float, bool> scene; bool fromSeat; float door;
    void Leave() { scene = null; if (transform.parent) transform.SetParent(null, true); }
    void Sit() { transform.SetParent(Car.Rig.body, false); transform.localPosition = Car.Rig.driverSeat - Vector3.up * (person ? person.seatHip * person.scale : 0.46f); transform.localRotation = Quaternion.identity; if (person) person.Do(PersonAction.Sit); }
    public bool Plays(System.Func<float, bool> act) => Now == State.Scene && scene == act;
    public bool Play(System.Func<float, bool> act)
    {
        if (Now == State.Driving && Car.Alive()) { Car.Driver = null; fromSeat = true; } else if (Now == State.Walking) fromSeat = false; else return false;
        scene = act; door = 0f; Now = State.Scene; return true;
    }
    void Update() { if (Game.Paused || Now != State.Scene) return; var act = scene; if (act(Mathf.Min(Time.deltaTime, 0.05f))) return; if (Now == State.Scene && scene == act) Over(); }
    public void Break() { if (Now == State.Scene) Over(); }
    void Over()
    {
        scene = null;
        if (transform.parent && Car.Alive()) { Now = State.Driving; Car.Driver = MakeDriver(); Car.Ignition = true; }
        else { if (fromSeat && Car.Alive()) Car.Driver = null; Car = null; Now = State.Walking; Game.Walk(transform); }
    }
    public Vector3 At => transform.position; public float Yaw => transform.eulerAngles.y; public float Size => person ? person.scale : 1f;
    public bool Out(float dt)
    {
        if ((door += dt) < 2.2f && dt < 1f) return false; door = 0f; transform.SetParent(null, true); var r = Car.Rig; if (person) person.Do(PersonAction.Idle);
        transform.SetPositionAndRotation(Car.transform.TransformPoint(new Vector3(r.bounds.min.x - 0.44f, 0f, r.driverSeat.z - 0.54f)), Car.transform.rotation * Quaternion.Euler(0f, 14f, 0f)); return true;
    }
    public bool In(float dt) { if ((door += dt) < 2.4f && dt < 1f) return false; door = 0f; Sit(); return true; }
    public void Stand(Vector3 at, float yaw, float v, float dt) { transform.SetPositionAndRotation(StationMan.OnGround(at, transform.position.y, dt, out _), Quaternion.Euler(0f, yaw, 0f)); if (person) person.Walk(v, dt); }
    public void Halt() { if (person) person.Halt(); }
}
#endif
/// The number plate of a car without its picture.
public class CarLook : MonoBehaviour
{
    public string Number { get; private set; }
    public static CarLook Of(ICar c) { if (!c.Alive()) return null; if (!c.transform.TryGetComponent<CarLook>(out var l)) l = c.transform.gameObject.AddComponent<CarLook>(); return l; }
    public void Set(string n) { if (n != Number) { Plates.Free(Number); Plates.Take(n); } Number = n; }
    public void Renew() { Plates.Free(Number); Number = null; Set(Plates.New()); }
}
public class EndScene { public static bool Playing; }
public class SoundBank : ScriptableObject { public AudioClip Pick(string id) => null; }
/// The loose parts of a car without the parts.
public class CarPieces : MonoBehaviour
{
    public bool Any, Broken; readonly System.Collections.Generic.Dictionary<CarPart, Lid> lids = new System.Collections.Generic.Dictionary<CarPart, Lid>(); readonly System.Collections.Generic.Dictionary<CarPart, PieceState> states = new System.Collections.Generic.Dictionary<CarPart, PieceState>();
    public int Stripped; public bool RearDoor; public float Angle(CarPart p) => HowFar(p) * 60f;
    Lid Of(CarPart p) { if (!lids.TryGetValue(p, out var l)) lids[p] = l = new Lid(); return l; }
    public bool Open { get { foreach (var l in lids.Values) if (l.Open > 0f || l.Moves) return true; return false; } }
    public PieceState State(CarPart p) => states.TryGetValue(p, out var s) ? s : PieceState.Fixed; public bool CanOpen(CarPart p) => State(p) == PieceState.Fixed; public bool Opened(CarPart p) => Of(p).Goal; public float HowFar(CarPart p) => Of(p).Open;
    readonly System.Collections.Generic.HashSet<CarPart> burst = new System.Collections.Generic.HashSet<CarPart>(); public bool DriverWindow => !Burst(CarPart.DoorL); public bool Burst(CarPart window) => burst.Contains(window); public bool Smash(CarPart window) { if (!burst.Add(window)) return false; Sfx.Play("glass", transform.position, 0.65f); return true; }
    public void OpenByHand(CarPart p, bool on) { if (CanOpen(p)) Of(p).Move(on, 0.6f); }
    /// For tests and pictures: this part is broken, or so much time goes by.
    public void Break(CarPart p, PieceState s) { states[p] = s; Of(p).Drop(); Broken = s != PieceState.Fixed; } public void Step(float dt) { foreach (var l in lids.Values) l.Step(dt); } void Update() => Step(Time.deltaTime);
}
/// Loads the signs of the city in the editor.
public static class PoliceBuilder { public static Texture Picture(string path) => null; }
/// Shots without their light and smoke.
public static class GunEffects { public static void Flash(Transform muzzle, float size, Vector3 carried = default) { } public static void Tracer(Vector3 from, Vector3 to) { } public static void Shell(Transform eject, GunKind kind, Vector3 speed) { } public static void Hit(HitKind kind, SurfaceType ground, Vector3 point, Vector3 normal, Vector3 dir, Transform moving) { } }
#if !STREET
public enum HitKind : byte { Stone, Earth, Metal, Wood, Person, Car, Tyre, Glass, Water }
/// Bullets that only say where they went.
public static class Bullets { public static event System.Action<Vector3, Vector3, bool> Flew; public static void Fire(Vector3 from, Vector3 dir, WeaponSpec w, GameObject shooter, bool byPlayer) => Flew?.Invoke(from, from + dir.normalized * w.range, byPlayer); }
#endif
#if STREET
namespace UnityEngine { public static class QualitySettings { public static float lodBias = 1f; public static int maximumLODLevel = 0; } }
namespace Unity.Profiling { public struct ProfilerCategory { public static ProfilerCategory Memory; } public struct ProfilerRecorder : System.IDisposable { public long LastValue => 0; public static ProfilerRecorder StartNew(ProfilerCategory c, string what) => default; public void Dispose() { } } }
#endif
