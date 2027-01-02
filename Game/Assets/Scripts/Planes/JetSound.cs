using UnityEngine;

/// Sound of the plane being flown, from recordings (Tools/audio/planes.py): the running engine, its thrust, the afterburner, the fan on which the F-35 stands
/// in the air, the air outside and, seen from the seat, the inside. The engine takes a moment to start, and runs down when he gets out.
public class JetSound : MonoBehaviour
{
    public JetPilot pilot;
    AudioSource idle, roar, burn, fan, wind, inside, once;
    SoundBank bank;
    float spin; bool heavy, lit, ran, stood;

    /// How loud and how high each layer plays.
    public struct Mix { public float idle, idlePitch, roar, roarPitch, burn, burnPitch, fan, fanPitch, wind, windPitch, inside; }

    /// spin: how fast the engine turns, 0 = off, 1 = running. gas: thrust without the afterburner. fire: the afterburner. speed: 1 = about 720 km/h. jets: it stands on
    /// its jets, and the fan turns. All 0..1.
    public static Mix Of(bool heavy, float spin, float gas, float fire, float speed, bool seat, float jets = 0f)
    {
        float hull = seat ? 0.45f : 1f, left = 1f - 0.4f * speed;                 // the faster, the more of the sound stays behind
        return new Mix
        {
            idle = spin * Mathf.Lerp(0.5f, 0.65f, gas) * left * hull,
            idlePitch = Mathf.Lerp(0.35f, 1f, spin) * (heavy ? 0.94f + 0.14f * gas : 0.94f + 0.24f * gas),
            roar = spin * Mathf.Pow(gas, 1.4f) * 0.9f * left * hull,
            roarPitch = heavy ? 0.80f + 0.18f * gas : 0.84f + 0.20f * gas,
            burn = spin * fire * 0.85f * left * hull,
            burnPitch = 0.96f + 0.06f * speed,
            fan = spin * jets * 0.6f * left * hull,
            fanPitch = Mathf.Lerp(0.55f, 1.16f, jets) + 0.14f * gas,
            wind = speed * speed * (seat ? 0.5f : 0.35f),
            windPitch = 0.7f + 0.6f * speed,
            inside = seat ? spin * (heavy ? 0.5f + 0.4f * Mathf.Max(gas, speed) : 0.35f) : 0f
        };
    }

    void Start()
    {
        var d = FindAnyObjectByType<AudioDirector>(); bank = d ? d.bank : null;
        idle = Loop("JetEngine"); roar = Loop("JetThrust"); burn = Loop("JetBurner"); fan = Loop("JetFan"); wind = Loop("JetWind"); inside = Loop("JetInside");
        once = AudioDirector.NewSource(transform, "JetOnce", 0f, 1f, 10f); once.priority = 20;
        if (!bank) return;
        burn.clip = bank.Pick("jet_burn"); fan.clip = bank.Pick("liner_fan"); wind.clip = bank.Pick("wind"); inside.clip = bank.Pick("liner_in"); Kind(false);
    }

    AudioSource Loop(string name)
    {
        var s = AudioDirector.NewSource(transform, name, 0f, 1f, 10f);
        s.loop = true; s.volume = 0f; s.priority = 20;
        return s;
    }

    void Kind(bool big)
    {
        heavy = big; if (!bank) return;
        idle.Stop(); roar.Stop(); idle.clip = bank.Pick(big ? "liner_fan" : "jet_idle"); roar.clip = bank.Pick(big ? "liner_roar" : "jet_roar");
    }

    void Update()
    {
        var j = pilot.Now; bool on = j && !j.Broken, runs = on && !j.Flight.dry && !j.Flight.dead; float dt = Time.deltaTime;
        if (on && !ran) { spin = 0f; if (heavy != j.Flight.numbers.heavy) Kind(j.Flight.numbers.heavy); }
        ran = on;
        spin = Mathf.MoveTowards(spin, runs ? 1f : 0f, dt * (j && j.Broken ? 6f : runs ? heavy ? 0.25f : 0.35f : 0.4f));
        bool seat = on && pilot.Seated; AudioDirector.Cockpit = seat;
        var f = on ? j.Flight : null;
        if (on && f.Burner > 0.05f && !lit && bank) { var c = bank.Pick("burner"); if (c) once.PlayOneShot(c, seat ? 0.4f : 0.8f); }
        lit = on && f.Burner > 0.05f;
        bool stands = on && f.Hover; if (stands != stood && bank && (stands || on)) { var c = bank.Pick("legs_big"); if (c) once.PlayOneShot(c, seat ? 0.25f : 0.4f); }          // its doors
        stood = stands;
        var m = Of(heavy, spin, on ? f.Power : 0f, on ? f.Burner : 0f, on ? Mathf.Clamp01(f.Speed / 200f) : 0f, seat, on ? f.Jets : 0f);
        Set(idle, m.idle, m.idlePitch); Set(roar, m.roar, m.roarPitch); Set(burn, m.burn, m.burnPitch); Set(fan, m.fan, m.fanPitch); Set(wind, m.wind, m.windPitch); Set(inside, m.inside, 1f);
    }

    void OnDestroy() => AudioDirector.Cockpit = false;

    static void Set(AudioSource s, float volume, float pitch)
    {
        if (!s.clip) return;
        s.volume = volume; s.pitch = pitch;
        if (volume > 0.002f) { if (!s.isPlaying) s.Play(); } else if (s.isPlaying) s.Stop();
    }
}
