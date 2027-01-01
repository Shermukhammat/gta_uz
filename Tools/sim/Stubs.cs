// Parts of the game that the driving and traffic tests touch but do not need.
using UnityEngine;
/// The city without its pictures: what stands where, and what was knocked over.
public class CityWorld : MonoBehaviour { public CityData data; readonly System.Collections.Generic.HashSet<int> gone = new System.Collections.Generic.HashSet<int>(); public void Hide(int copy, bool on) { if (on) gone.Add(copy); else gone.Remove(copy); } public bool Hidden(int copy) => gone.Contains(copy); }
public static class WheelStub { public static void Show(CarController car, int i, bool off) { } }
public static class CrashEffects { public static void Splinters(Vector3 at, bool leaves) { } public static void Sparks(Vector3 at, Vector3 speed, int count) { } public static void Explosion(Vector3 at) { } }
public class CarContactShadow : MonoBehaviour { }  public static class CarEffects { public static void Wake() { } }
public class LegacyTouch : MonoBehaviour { public CarController car; } public class TouchButton : MonoBehaviour { }
public class CameraOrbitPad : MonoBehaviour { public ChaseCamera chaseCamera; }
public enum QualityTier { Low, Medium, High } public class QualityProfile { public int trafficCars = 12; } public static class Quality { public static QualityProfile Now = new QualityProfile(); public static QualityTier Tier = QualityTier.Medium; public static bool IsAutomatic = true; public static void Init() { } public static void Choose(QualityTier? t) { } }
public static class SmoothKeeper { public static float Scale = 0.82f; } public class Benches : MonoBehaviour { public static Benches Instance; public bool Near; public void Sit() { } }
public class AudioDirector : MonoBehaviour { public static float Master = 1f, Music = 0.5f; public static bool Inside, Cockpit; public SoundBank bank; public static AudioSource NewSource(Transform parent, string name, float spatial, float min, float max) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g.AddComponent<AudioSource>(); } }
public class SeatedDrivers : MonoBehaviour { public static SeatedDrivers Instance; public void Drop(ICar c) { } } public class PedestrianManager : MonoBehaviour { public static PedestrianManager Instance; public void Report(TrafficSim s) { } }
public class DoorMover : MonoBehaviour { public static DoorMover Of(ICar c) => null; public static bool Has(ICar c) => false; public void ShutNow() { } } 
public static class CarDoorway { public static bool Alive(this ICar c) => CarRegistry.Alive(c); public static bool DoorCanOpen(ICar c) => true; }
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
    public void Damage(float amount) { sheet.health -= amount; sheet.engine = Mathf.Max(0f, sheet.engine - amount); Changes++; }
}
/// The hero without his body: where he is and what he does, as far as others ask.
public class PlayerOnFoot : MonoBehaviour
{
    public enum State : byte { Hidden, Posing, Walking, Air, ToDoor, GettingIn, Driving, Stopping, GettingOut, Fading, Down, Sitting }
    public static PlayerOnFoot Instance { get; private set; } public static readonly string[] HeroNames = { "Bolta", "Aziza" };
    public State Now { get; private set; } = State.Hidden; public bool CanEnter; void Awake() => Instance = this;
    public Person person; public ICar Car; public static ICar Last; void OnDestroy() { if (Instance == this) { Instance = null; Last = null; } }
    public void BeginOnFoot(Vector3 at, float yaw) { transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); Now = State.Walking; Game.Walk(transform); }
    public void Hide() { Now = State.Hidden; CanEnter = false; }
}
/// A person without a body.
public class Person : MonoBehaviour { public Transform head; }
/// The number plate of a car without its picture.
public class CarLook : MonoBehaviour
{
    public string Number { get; private set; }
    public static CarLook Of(ICar c) { if (!c.Alive()) return null; if (!c.transform.TryGetComponent<CarLook>(out var l)) l = c.transform.gameObject.AddComponent<CarLook>(); return l; }
    public void Set(string n) { if (n != Number) { Plates.Free(Number); Plates.Take(n); } Number = n; }
    public void Renew() { Plates.Free(Number); Number = null; Set(Plates.New()); }
}
public class EndScene { public static bool Playing; }
/// The hose of a pump without its tube.
public class Hose : MonoBehaviour { public static Hose Pump(Stations.Station s, ICar c) => new GameObject("Hose").AddComponent<Hose>(); public static Hose Plug(Stations.Bay b, ICar c) => new GameObject("Cable").AddComponent<Hose>(); }
public class SoundBank : ScriptableObject { public AudioClip Pick(string id) => null; }
/// The loose parts of a car without the parts.
public class CarPieces : MonoBehaviour
{
    public bool Any, Broken; readonly System.Collections.Generic.Dictionary<CarPart, Lid> lids = new System.Collections.Generic.Dictionary<CarPart, Lid>(); readonly System.Collections.Generic.Dictionary<CarPart, PieceState> states = new System.Collections.Generic.Dictionary<CarPart, PieceState>();
    Lid Of(CarPart p) { if (!lids.TryGetValue(p, out var l)) lids[p] = l = new Lid(); return l; }
    public bool Open { get { foreach (var l in lids.Values) if (l.Open > 0f || l.Moves) return true; return false; } }
    public PieceState State(CarPart p) => states.TryGetValue(p, out var s) ? s : PieceState.Fixed; public bool CanOpen(CarPart p) => State(p) == PieceState.Fixed; public bool Opened(CarPart p) => Of(p).Goal; public float HowFar(CarPart p) => Of(p).Open;
    public void OpenByHand(CarPart p, bool on) { if (CanOpen(p)) Of(p).Move(on, 0.6f); }
    /// For tests and pictures: this part is broken, or so much time goes by.
    public void Break(CarPart p, PieceState s) { states[p] = s; Of(p).Drop(); Broken = s != PieceState.Fixed; } public void Step(float dt) { foreach (var l in lids.Values) l.Step(dt); }
}
/// Loads the signs of the city in the editor.
public static class PoliceBuilder { public static Texture Picture(string path) => null; }
