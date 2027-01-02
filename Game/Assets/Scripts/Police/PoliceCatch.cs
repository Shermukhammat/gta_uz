using System.Collections.Generic;
using UnityEngine;

/// Who gets hold of the player, and when. The rest of an arrest is Custody.
public partial class PoliceForce
{
    Custody custody;
    public Custody Custody => custody;
    public IReadOnlyList<PoliceCar> All => cars;
    const float Arm = 1.12f, Throws = 1.3f;                 // metres between two people: to take his arm, and to run into him

    /// The gun of an officer who lies within reach.
    Officer lies;

    void Seize(float dt)
    {
        custody.Tick(dt); lies = null; Loot.Near = false;
        var hero = PlayerOnFoot.Instance; if (!hero || Health.Down) return;
        if (custody.On)
        {
            int n = 0; foreach (var o in officers) if (o != custody.Cop && o.CanGrab && Flat(o.transform.position - hero.transform.position) < 2.4f) n++;
            custody.Helpers = Mathf.Min(n, 2); return;
        }
        bool walks = hero.Now == PlayerOnFoot.State.Walking;
        if (walks) foreach (var o in officers) if (o.Loot && Flat(o.transform.position - hero.transform.position) < 1.9f) { lies = o; Loot.Near = true; break; }
        if (Wanted.Stars == 0) return;
        foreach (var o in officers)
        {
            if (!o.CanGrab || !o.isActiveAndEnabled) continue;
            Vector3 to = hero.transform.position - o.transform.position; float d = Flat(to);
            if (Mathf.Abs(to.y) > 1.2f) continue;
            if (walks && (o.Lunging ? d < Throws : d < Arm) && custody.Begin(o, hero, o.Lunging && Game.FocusVelocity.magnitude > 1.5f)) return;
            if (hero.Now == PlayerOnFoot.State.Driving && hero.Car.Alive() && Mathf.Abs(hero.Car.ForwardSpeed) < 1.2f && o.AtHisDoor && custody.AtCar(o, hero)) return;
        }
    }

    /// "Qurolni olish"
    public void TakeGun()
    {
        var w = lies ? lies.TakeGun() : null; if (!w) return;
        lies = null; Loot.Near = false; Arsenal.Give(w); Sfx.Play2D("gun_pump", 0.7f); Toast.Say("Qurol sizda");
    }

    /// He has got away from them: they are angrier now, but it is still about the same thing.
    public void Lost() { trouble = Mathf.Min(trouble + 6f, Steps[4] + 60f); hidden = 0f; lastSeen = Game.Focus.position; }

    /// The handcuffs are on: no sirens, and nobody else has to come.
    public void Cuffed() { foreach (var c in cars) c.Wail(false); nextCar = Time.time + 60f; }

    // ------------------------------------------------------------------ for films and tests
    /// This officer stands there and is one of them from now on. o = null: one of their own.
    public Officer Post(Officer o, Vector3 at, WeaponSpec gun)
    {
        if (!o) o = Instantiate(officer, transform).GetComponent<Officer>();
        o.Begin(null, gun, at, Game.Focus.position - at); officers.Add(o); return o;
    }

    /// A police car that stands there, with nobody in it.
    public PoliceCar Park(Vector3 at, Vector3 way)
    {
        var c = NewCar(); c.transform.gameObject.SetActive(true); c.car.Simulated = true; c.car.Teleport(at, Quaternion.LookRotation(way));
        Hunt(c, Vector3.zero); c.aboard = 0; AtTheWheel(c, false); if (c.lights) c.lights.Calm = true; return c;
    }

    /// This officer gets in.
    public void Board(Officer o, PoliceCar c) { if (officers.Contains(o)) { Store(o); c.aboard++; } AtTheWheel(c, true); }
}
