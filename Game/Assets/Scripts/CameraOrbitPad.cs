using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// Full-screen invisible touch area that sits BEHIND the driving buttons.
/// Touches that start on GAZ / TORMOZ / < > are taken by those buttons and never reach here,
/// so you can hold gas with one thumb and swipe the camera with the other.
/// One finger = orbit, two fingers = pinch zoom, a double tap = back behind the car. Mouse drag works in the editor.
public class CameraOrbitPad : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
{
    public ChaseCamera chaseCamera;
    public float pinchMetresPerScreenHeight = 8f;

    readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
    float lastPinch = -1f;
    float downAt, tapAt = -9f, moved;                        // to recognise a double tap

    public void OnPointerDown(PointerEventData e)
    {
        fingers[e.pointerId] = e.position;
        if (chaseCamera) chaseCamera.BeginOrbit();
        lastPinch = -1f; downAt = Time.unscaledTime; moved = fingers.Count > 1 ? 1e6f : 0f;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (fingers.Remove(e.pointerId) && chaseCamera) chaseCamera.EndOrbit();
        lastPinch = -1f;
        bool tap = moved < Screen.height * 0.02f && Time.unscaledTime - downAt < 0.25f;
        if (tap && downAt - tapAt < 0.3f && chaseCamera) { chaseCamera.Behind(); tap = false; }
        tapAt = tap ? Time.unscaledTime : -9f;
    }

    // Start orbiting immediately, no drag threshold.
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    public void OnDrag(PointerEventData e)
    {
        if (!chaseCamera || !fingers.ContainsKey(e.pointerId)) return;
        fingers[e.pointerId] = e.position; moved += e.delta.magnitude;

        if (fingers.Count >= 2)
        {
            var it = fingers.Values.GetEnumerator();
            it.MoveNext(); Vector2 a = it.Current;
            it.MoveNext(); Vector2 b = it.Current;
            float dist = Vector2.Distance(a, b);
            if (lastPinch > 0f)
                chaseCamera.Zoom((lastPinch - dist) / Mathf.Max(1f, Screen.height) * pinchMetresPerScreenHeight);
            lastPinch = dist;
        }
        else
        {
            chaseCamera.Orbit(e.delta);
        }
    }

    void OnDisable()
    {
        if (chaseCamera) for (int i = 0; i < fingers.Count; i++) chaseCamera.EndOrbit();
        fingers.Clear();
    }
}
