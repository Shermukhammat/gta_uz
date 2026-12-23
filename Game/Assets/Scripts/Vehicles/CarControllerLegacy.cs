using UnityEngine;

/// Only for the first prototype scene (DriveTest, PrototypeBuilder) and the old HUD.
/// When the new scene and HUD are in: delete this file and LegacyTouch.cs, and the two Legacy calls in CarController.
public partial class CarController
{
    [System.Serializable]
    public class Axle { public WheelCollider left, right; public Transform leftVisual, rightVisual; }

    [Header("Old prototype scene")]
    public Axle front = new Axle();
    public Axle rear = new Axle();
    public Vector3 centerOfMass;
    [Header("Touch input of the old HUD")]
    public TouchButton gasButton, brakeButton, leftButton, rightButton, handbrakeButton;

    /// Old scenes have WheelColliders and loose wheel meshes instead of a CarRig: make a rig from them.
    CarRig LegacyRig()
    {
        foreach (var wc in GetComponentsInChildren<WheelCollider>(true)) { wc.enabled = false; if (Application.isPlaying) Destroy(wc); else DestroyImmediate(wc); }
        var parts = new[] { front.leftVisual, front.rightVisual, rear.leftVisual, rear.rightVisual };
        var pivots = new Transform[4];
        float radius = spec.wheelRadius;
        for (int i = 0; i < 4; i++)
        {
            // A pivot in the wheel centre with the car's axes; the old mesh hangs below it and keeps its own rotation.
            var pivot = new GameObject("WheelPivot" + i).transform;
            pivot.SetParent(transform, false);
            if (parts[i])
            {
                var mesh = parts[i].GetComponentInChildren<Renderer>();
                pivot.position = mesh ? mesh.bounds.center : parts[i].position;
                if (mesh) radius = mesh.bounds.extents.y;
                parts[i].SetParent(pivot, true);
            }
            else pivot.localPosition = new Vector3((i % 2 == 0 ? -0.5f : 0.5f) * (i < 2 ? spec.trackFront : spec.trackRear), radius, (i < 2 ? 0.5f : -0.5f) * spec.wheelbase);
            pivots[i] = pivot;
        }
        // CarRig remembers the wheel positions when it wakes up, so it is filled in while its object is switched off.
        var holder = new GameObject("Rig");
        holder.SetActive(false);
        holder.transform.SetParent(transform, false);
        var made = holder.AddComponent<CarRig>();
        made.wheels = pivots; made.wheelRadius = radius;
        holder.SetActive(true);
        return made;
    }

    void LegacyStart()
    {
        if (!gasButton || driver != null || Game.PlayerCar != null) return;
        if (!FindAnyObjectByType<GameRoot>()) new GameObject("GameRoot").AddComponent<GameRoot>();
        gameObject.AddComponent<LegacyTouch>().car = this;
        Driver = new PlayerDriver();
        Game.Drive(this);
    }
}
