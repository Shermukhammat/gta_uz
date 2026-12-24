using UnityEngine;

/// Finds the person closest to the crosshair, for the soft help that thumbs on glass need. Looks around eight times a second.
public class AimHelp
{
    const float Every = 0.12f;
    static readonly Collider[] near = new Collider[48];

    Collider target; float next;

    /// Somebody within these degrees of the middle, in range and in sight. right and down = degrees the view is off.
    public bool Find(Transform view, GameObject self, float range, float degrees, float now, out float right, out float down, out float off)
    {
        if (now >= next || !Good(target)) { next = now + Every; target = Search(view, self, range, degrees); }
        right = down = 0f; off = 99f;
        if (!target) return false;
        Vector3 local = view.InverseTransformDirection(Middle(view, target) - view.position);
        if (local.z <= 0.2f) return false;
        right = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg; down = -Mathf.Atan2(local.y, local.z) * Mathf.Rad2Deg;
        off = Mathf.Sqrt(right * right + down * down);
        return off <= degrees;
    }

    static bool Good(Collider c)
    {
        if (!c || !c.enabled || !c.gameObject.activeInHierarchy || Bullets.IsChild(c)) return false;
        var h = c.GetComponentInParent<IHittable>();
        return h != null && !h.IsDown;
    }

    static Collider Search(Transform view, GameObject self, float range, float degrees)
    {
        Vector3 eye = view.position, ahead = view.forward;
        int n = Physics.OverlapSphereNonAlloc(eye + ahead * (range * 0.5f), range * 0.5f + 2f, near, 1 << Layers.Ped, QueryTriggerInteraction.Ignore);
        Collider best = null; float least = degrees;
        for (int i = 0; i < n; i++)
        {
            var c = near[i];
            Vector3 to = Middle(view, c) - eye;
            float d = to.magnitude;
            if (d > range || d < 0.8f) continue;
            float a = Vector3.Angle(ahead, to);
            if (a >= least || !Good(c) || c.transform.IsChildOf(self.transform)) continue;
            if (Physics.Linecast(eye, eye + to * ((d - 0.4f) / d), Layers.StaticMask, QueryTriggerInteraction.Ignore)) continue;
            least = a; best = c;
        }
        return best;
    }

    /// The height of the body the crosshair is closest to, between the hips and the neck.
    static Vector3 Middle(Transform view, Collider c)
    {
        var b = c.bounds;
        float low = b.min.y + b.size.y * 0.52f, high = b.min.y + b.size.y * 0.80f;
        Vector3 p = b.center, eye = view.position, f = view.forward;
        float flat = new Vector2(p.x - eye.x, p.z - eye.z).magnitude, along = new Vector2(f.x, f.z).magnitude;
        p.y = Mathf.Clamp(eye.y + (along > 0.05f ? f.y / along * flat : 0f), low, high);
        return p;
    }
}
