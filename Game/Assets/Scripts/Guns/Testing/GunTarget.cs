#if UNITY_EDITOR
using UnityEngine;

/// A city person on the shooting range: falls down when hit often enough and gets up again. Tests only.
public class GunTarget : MonoBehaviour, IHittable
{
    public Person person; public float health = 100f; public int hits;
    float down;
    public bool IsDown => down > 0f;

    void Start() { person.SetLook(GetInstanceID()); if (person.capsule) person.capsule.enabled = true; }

    public void TakeHit(in Shot shot)
    {
        if (IsDown) return;
        hits++; health -= shot.damage;
        if (health > 0f) { person.Do(PersonAction.Dodge, 0.06f); return; }
        bool front = Vector3.Dot(shot.dir, transform.forward) >= 0f;
        down = 5f; person.capsule.enabled = false; person.Do(front ? PersonAction.Fall : PersonAction.FallBack, 0.06f);
    }

    void Update()
    {
        if (down > 0f) { down -= Time.deltaTime; if (down <= 0f) { health = 100f; person.capsule.enabled = true; person.Do(PersonAction.Idle, 0.4f); } return; }
        person.Walk(0f, Time.deltaTime);
    }
}
#endif
