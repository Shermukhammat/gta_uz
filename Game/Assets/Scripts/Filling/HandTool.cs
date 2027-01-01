using UnityEngine;

/// The right arm of somebody who holds the tool of a pump: the fist round its handle, bending down to it when his arm is too short, his eyes on it.
/// Plain math on the bones after the animation of the picture, like the hands on guns.
public class HandTool
{
    /// The fist in the space of the tool: the knuckles look ahead and down, the palm to the left, so that the handle lies across it.
    static readonly Quaternion Fist = Quaternion.LookRotation(new Vector3(0f, -0.643f, 0.766f), Vector3.left);
    const float MostBend = 42f, MostLook = 48f;

    readonly Person person; readonly Limb arm; readonly Transform head, neck, chest, spine, fingers;
    readonly Quaternion palm; readonly Vector3 inPalm, curl;
    /// Metres the palm stays away from the handle, and degrees he bends: for tests.
    public float Off { get; private set; }
    public float Bent { get; private set; }

    public HandTool(Person p)
    {
        person = p; head = p.head; neck = head.parent; chest = neck.parent; spine = chest.parent; arm = new Limb(p.armR[0], p.armR[1], p.armR[2]);
        fingers = p.armR[2].childCount > 0 ? p.armR[2].GetChild(0) : null; GunBody.Palm(out palm, out inPalm, out curl);
    }

    /// weight = how much his hand is on it.
    public void Hold(FuelPlan.Grip tool, float weight)
    {
        Bent = 0f; if (weight <= 0f) { Off = 0f; return; }
        float size = person.scale; Quaternion hand = tool.turn * Fist * Quaternion.Inverse(palm); Vector3 wrist = tool.at - hand * inPalm * size, hip = spine.position, side = person.transform.right;
        // He bends over until the arm is long enough.
        Vector3 to = wrist - hip; to -= side * Vector3.Dot(to, side) * 0.6f; to.y = 0f;
        if (to.sqrMagnitude > 1e-4f)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, to.normalized), shoulder = person.armR[0].position - hip; float long_ = arm.Length * size * 0.965f;
            bool Far(float a) => (wrist - hip - Quaternion.AngleAxis(a, axis) * shoulder).sqrMagnitude > long_ * long_;
            if (Far(0f))
            {
                float low = 0f, high = MostBend;
                if (!Far(high)) for (int i = 0; i < 7; i++) { float mid = (low + high) * 0.5f; if (Far(mid)) low = mid; else high = mid; }
                Bent = high * weight; spine.rotation = Quaternion.AngleAxis(Bent, axis) * spine.rotation;
            }
        }
        // His eyes are on what he does.
        Vector3 see = tool.P(new Vector3(0f, 0.03f, 0.12f)) - head.position;
        if (see.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.RotateTowards(Quaternion.Slerp(chest.rotation, person.transform.rotation, 0.7f), Quaternion.LookRotation(see, Vector3.up), MostLook), h = Quaternion.Slerp(head.rotation, look, weight * 0.75f);
            neck.rotation = Quaternion.Slerp(neck.rotation, Quaternion.Slerp(chest.rotation, h, 0.5f), weight); head.rotation = h;
        }
        Vector3 pole = Vector3.Lerp(arm.Pole().normalized, person.transform.rotation * new Vector3(0.55f, -0.75f, -0.5f).normalized, weight);
        arm.Solve(wrist, hand, pole, weight, size);
        if (fingers) fingers.localRotation = Quaternion.Slerp(fingers.localRotation, Quaternion.AngleAxis(52f, curl), weight);
        Off = Vector3.Distance(GunBody.RightPalm(person), tool.at);
    }
}
