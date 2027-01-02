using UnityEngine;

/// The two bodies of an arrest in every picture: first the caught one, then the officer, whose hands lie on him. Custody says how much of everything.
[DefaultExecutionOrder(206)]
public class ArrestPose : MonoBehaviour
{
    // ---- the caught one
    public float left, right;                          // 0..1: this wrist on his back
    public float pull;                                 // 0..1: how hard he pulls
    public float lies;                                 // 0..1
    public float ducks;                                // degrees, into the car
    public bool cuffed;
    // ---- the officer
    public float kneel, holds, arm, crown;             // 0..1: knee on him, both hands on his wrists, one on his upper arm, one on his head

    ArrestBody him, officer; Transform[] rings; float t; Material metal;

    public void Begin(Person caught, Person cop, Material metal)
    {
        him = ArrestBody.Of(caught); officer = ArrestBody.Of(cop); this.metal = metal; t = 0f;
        left = right = pull = lies = ducks = kneel = holds = arm = crown = 0f; cuffed = false; enabled = true;
    }

    /// He sits in the car alone.
    public void Part() { officer = null; kneel = holds = arm = crown = 0f; }

    public void End()
    {
        him = officer = null; enabled = false; cuffed = false;
        if (rings != null) foreach (var r in rings) if (r) Destroy(r.gameObject);
        rings = null;
    }

    void OnDestroy() => End();

    void LateUpdate()
    {
        if (Game.Paused) return;
        t += Time.deltaTime; float a = Mathf.Sin(t * 9.1f) * pull, b = Mathf.Sin(t * 6.3f + 1f) * pull;
        if (him != null && him.who)
        {
            him.Lift(0.085f * lies); him.Bend(ducks + (1f - lies) * (14f * pull + 7f * b), 15f * a, 6f * b);
            him.Behind(true, left); him.Behind(false, right);
            Cuffs();
        }
        if (officer == null || !officer.who || him == null || !him.who) return;
        officer.Kneel(kneel); if (kneel < 0.5f) officer.Bend(8f * pull, -9f * a, 0f);
        Vector3 inwards = him.who.transform.right * (1f - kneel) - Vector3.up * kneel;
        if (holds > 0f) { officer.Hand(true, Grip(true), inwards, holds); officer.Hand(false, kneel > 0.5f ? Grip(false) : Vector3.Lerp(him.BackSkin, him.UpperArm(true), 0.5f), kneel > 0.5f ? inwards : him.who.transform.forward, holds); }
        if (arm > 0f) officer.Hand(false, him.UpperArm(true), (him.who.transform.right + him.who.transform.forward * 0.3f).normalized, arm);
        if (crown > 0f) officer.Hand(false, him.Crown, Vector3.down, crown);
    }

    /// A little above the wrist.
    Vector3 Grip(bool l) => Vector3.Lerp(him.Wrist(l).position, him.Forearm(l).position, 0.3f);

    /// They close around the end of the sleeve.
    const float Wide = 1.45f;

    void Cuffs()
    {
        if (!cuffed || !metal) return;
        if (rings == null)
        {
            rings = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var g = new GameObject("Handcuff") { layer = Layers.Ped }; g.AddComponent<MeshFilter>().sharedMesh = i < 2 ? HandcuffMesh.Ring : HandcuffMesh.Link; g.AddComponent<MeshRenderer>().sharedMaterial = metal;
                rings[i] = g.transform; rings[i].SetParent(transform, false);
            }
        }
        float size = him.who.scale;
        for (int i = 0; i < 2; i++)
        {
            Transform w = him.Wrist(i == 0), f = him.Forearm(i == 0); Vector3 along = (w.position - f.position).normalized;
            rings[i].SetPositionAndRotation(w.position + along * (0.006f * size), Quaternion.LookRotation(along, him.who.transform.up)); rings[i].localScale = new Vector3(Wide, Wide, 1.2f) * size;
        }
        Vector3 p = rings[0].position, q = rings[1].position, way = q - p; if (way.sqrMagnitude < 1e-6f) return;
        rings[2].SetPositionAndRotation((p + q) * 0.5f, Quaternion.LookRotation(way)); rings[2].localScale = new Vector3(size, size, Mathf.Max(0.02f, way.magnitude - 0.07f * Wide * size));
    }
}
