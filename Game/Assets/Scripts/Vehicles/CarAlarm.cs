using UnityEngine;

/// The alarm of one car: its horn or a siren, and all turn lamps blink until the time is over or the engine runs. Also the short blink when
/// somebody locks or opens it with his key. Sleeps while nothing of that goes on.
public class CarAlarm : MonoBehaviour
{
    const float Beats = 1.7f;                     // blinks per second
    const Lamps Dark = Lamps.SignalL | Lamps.SignalR, Bright = Dark | Lamps.Left | Lamps.Right;

    ICar car; AudioSource voice; float left, beat; int winks; bool lit, warns;

    static CarAlarm Find(ICar c, bool make)
    {
        if (!c.Alive()) return null;
        if (!c.transform.TryGetComponent<CarAlarm>(out var a)) { if (!make) return null; a = c.transform.gameObject.AddComponent<CarAlarm>(); }
        a.car = c; return a;
    }

    public static bool Rings(ICar c) { var a = Find(c, false); return a && a.left > 0f; }

    /// Howls for so many seconds. false = this car has no alarm.
    public static bool Ring(ICar c, float seconds)
    {
        if (!c.Alive()) return false;
        var kind = CarPapers.Of(c).alarm; if (kind == CarPapers.Howl.None) return false;
        Find(c, true).Howl(kind, seconds); return true;
    }

    /// Something bumped into it, or a foot kicked it.
    public static void Shake(ICar c) { if (c.Alive() && c.transform.TryGetComponent<CarPapers>(out var p) && p.Armed) Ring(c, 8f); }

    public static void Hush(ICar c) { var a = Find(c, false); if (a) a.Stop(); }

    /// So many short blinks: locked or opened with the key.
    public static void Wink(ICar c, int times) { var a = Find(c, true); if (!a || a.left > 0f) return; a.winks = times; a.beat = 0f; a.enabled = true; }

    void Howl(CarPapers.Howl kind, float seconds)
    {
        bool begins = left <= 0f; left = Mathf.Max(left, seconds); winks = 0; enabled = true;
        if (!begins) return;
        beat = 0f;
        if (!voice) { voice = AudioDirector.NewSource(transform, "Alarm", 1f, 5f, 120f); voice.loop = true; voice.volume = 0.55f; }
        voice.transform.localPosition = new Vector3(0f, 0.8f, 1.2f);
        voice.clip = AudioDirector.Clip(kind == CarPapers.Howl.Horn ? "alarm_horn" : "alarm_siren");
        if (voice.clip) voice.Play();
    }

    void Update()
    {
        if (left <= 0f && winks <= 0 || !car.Alive()) { Stop(); return; }
        float dt = Time.deltaTime; beat += dt * (winks > 0 ? 2.6f : Beats);
        if (left > 0f) { left -= dt; if (left <= 0f || car.EngineOn || car is CarController c && c.Wrecked) { Stop(); return; } }
        else if (beat >= winks) { Stop(); return; }
        Blink(Mathf.Repeat(beat, 1f) < 0.5f);
    }

    /// A car that moves by itself shows its lamps in every picture: there it is the switch of the hazard lights.
    void Blink(bool on)
    {
        if (car is CarController c && c.Simulated) { if (!warns) { warns = true; c.Signal.Warn(true); } return; }
        if (on != lit || beat < 0.1f) CarController.Light(car, on ? Bright : Dark);
        lit = on;
    }

    void Stop()
    {
        left = 0f; winks = 0; enabled = false;
        if (voice) voice.Stop();
        if (!car.Alive()) return;
        if (warns && car is CarController c) c.Signal.Warn(false);
        if (car.Driver == null) CarController.Light(car, Lamps.None);
        warns = lit = false;
    }

    void OnDisable() { if (left > 0f || winks > 0) Stop(); }
}
