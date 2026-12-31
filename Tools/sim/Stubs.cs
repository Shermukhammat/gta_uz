// Parts of the game that the driving and traffic tests touch but do not need.
using UnityEngine;
/// The city without its pictures: what stands where, and what was knocked over.
public class CityWorld : MonoBehaviour { public CityData data; readonly System.Collections.Generic.HashSet<int> gone = new System.Collections.Generic.HashSet<int>(); public void Hide(int copy, bool on) { if (on) gone.Add(copy); else gone.Remove(copy); } public bool Hidden(int copy) => gone.Contains(copy); }
public static class WheelStub { public static void Show(CarController car, int i, bool off) { } }
public static class CrashEffects { public static void Splinters(Vector3 at, bool leaves) { } public static void Sparks(Vector3 at, Vector3 speed, int count) { } }
public class CarContactShadow : MonoBehaviour { } public class CarDamage : MonoBehaviour { public bool Exploded; public float Engine = 100f; public static CarDamage Of(ICar c) => null; } public static class CarEffects { public static void Wake() { } }
public class LegacyTouch : MonoBehaviour { public CarController car; } public class TouchButton : MonoBehaviour { }
public class CameraClear : MonoBehaviour { } public class CameraOrbitPad : MonoBehaviour { public ChaseCamera chaseCamera; }
public class QualityProfile { public int trafficCars = 12; } public static class Quality { public static QualityProfile Now = new QualityProfile(); public static void Init() { } }
public class SeatedDrivers : MonoBehaviour { public static SeatedDrivers Instance; public void Drop(ICar c) { } } public class PedestrianManager : MonoBehaviour { public static PedestrianManager Instance; public void Report(TrafficSim s) { } }
public class DoorMover : MonoBehaviour { public static DoorMover Of(ICar c) => null; public static bool Has(ICar c) => false; public void ShutNow() { } } public class CarLook : MonoBehaviour { public static CarLook Of(ICar c) => null; public void Renew() { } }
public static class CarDoorway { public static bool Alive(this ICar c) => CarRegistry.Alive(c); public static bool DoorCanOpen(ICar c) => true; }
public enum CrimeKind : byte { ShotsFired, HurtPerson, StoleCar, HitPoliceCar, HurtOfficer } public static class Crime { public static void Report(CrimeKind k, Vector3 at, ICar car = null) { } }
