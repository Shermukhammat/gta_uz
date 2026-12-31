using System;

/// Turns what a car does into what is heard of its engine, or of its motor: starter, running, foot off, switched off.
/// Step is called by the game, Fill by the sound thread.
public sealed class EnginePlayer
{
    public readonly EngineVoice voice = new EngineVoice();
    public readonly ElectricVoice motor = new ElectricVoice();
    volatile bool electric;
    float fade, load, rpm = 800f, cabin, quiet; bool begun, ran;

    public bool Electric { get => electric; set => electric = value; }
    public bool Silent => fade <= 0f && (electric ? motor.Silent : voice.Silent);

    /// The engine runs as it is, without a start.
    public void Jump(bool running, float carRpm, bool inside)
    {
        fade = running ? 1f : 0f; rpm = electric ? carRpm : Math.Max(carRpm, 500f); load = 0f; cabin = inside ? 1f : 0f; quiet = 0f; begun = true; ran = running;
    }

    /// Another car takes over: the old one is heard no more, quickly but without a click and without being switched off.
    public void Hush(float dt)
    {
        ran = false; begun = true; fade = Toward(fade, 0f, dt * 9f); load *= (float)Math.Exp(-13f * dt);
        if (electric) motor.Gain = fade * fade * motor.Loud; else voice.Gain = fade * fade * voice.Loud;
    }

    /// loud: loudness of this car, 1 = as recorded.
    public void Step(bool running, float carRpm, float carLoad, float kmh, float loud, bool inside, float dt)
    {
        if (!begun) Jump(false, carRpm, inside);
        voice.Loud = motor.Loud = loud;
        if (running != ran)
        {
            ran = running; quiet = 0f; var bank = voice.Current;
            if (electric) motor.Say(running ? EngineVoice.Start : EngineVoice.Stop);
            // Standing still it needs the starter; the running engine comes in under the end of that. A rolling car turns it by itself.
            else if (running && carRpm < 400f && bank != null && bank.Has(EngineVoice.Start)) { voice.Say(EngineVoice.Start); quiet = EngineVoice.Bank.Catch; }
            else if (!running && fade > 0.5f) voice.Say(EngineVoice.Stop);
        }
        quiet -= dt;
        bool sound = running && quiet <= 0f;
        fade = Toward(fade, sound ? 1f : 0f, dt * (sound ? 3.5f : 4f));
        float turns = Math.Max(carRpm, electric ? 0f : 300f), next = rpm + (turns - rpm) * (1f - (float)Math.Exp(-26f * dt));
        rpm = electric ? Toward(rpm, next, 5000f * dt) : next;                 // a motor that slips for a blink of time would chirp
        float want = running ? carLoad < 0f ? 0f : carLoad > 1f ? 1f : carLoad : 0f;
        load += (want - load) * (1f - (float)Math.Exp((want > load ? -20f : -13f) * dt));
        cabin = Toward(cabin, inside ? 1f : 0f, dt * 6f);
        if (electric)
        {
            // With the foot off the motor brakes the car, and that is heard too.
            float brakes = running ? 0.5f * Math.Max(0f, 1f - load / 0.22f) : 0f;
            motor.Rpm = rpm; motor.Kmh = kmh; motor.Pull = Math.Max(load, brakes); motor.Cabin = cabin; motor.Gain = fade * fade * loud;
        }
        else { voice.Rpm = rpm; voice.Pull = (float)Math.Pow(load, 0.75); voice.Cabin = cabin; voice.Gain = fade * fade * loud; }
    }

    public void Fill(float[] buffer, int channels, float rate) { if (electric) motor.Fill(buffer, channels, rate); else voice.Fill(buffer, channels, rate); }

    static float Toward(float a, float b, float step) => Math.Abs(b - a) <= step ? b : a + Math.Sign(b - a) * step;
}
