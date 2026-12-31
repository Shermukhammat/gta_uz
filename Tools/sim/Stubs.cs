// Parts of the game that the driving tests touch but do not need.
using UnityEngine;
public static class Breakables { public static float Sweep(Vector3 p, Quaternion r, float x, float z, Vector3 v) => 1f; public static bool Hit(Collider c, Vector3 p, Vector3 v, float into, out float keep) { keep = 1f; return false; } }
public class CarContactShadow : MonoBehaviour { } public class CarDamage : MonoBehaviour { } public static class CarEffects { public static void Wake() { } }
public class LegacyTouch : MonoBehaviour { public CarController car; } public class TouchButton : MonoBehaviour { } public class GameRoot : MonoBehaviour { } public class RoadNetwork : ScriptableObject { }
public class CameraClear : MonoBehaviour { } public class CameraOrbitPad : MonoBehaviour { public ChaseCamera chaseCamera; }
