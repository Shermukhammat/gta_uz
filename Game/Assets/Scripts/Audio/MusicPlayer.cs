using UnityEngine;

/// Lets the player's music sound where it belongs: clear in his car, from the pocket when he walks, and out of the car that he has left with its
/// engine on: dull through the closed doors, clear through an open one, quieter with every step. Silent without the key, in menus and while the
/// game is away. AudioDirector makes it.
public class MusicPlayer : MonoBehaviour
{
    const float Outside = 0.85f, OutsideDull = 0.12f, Pocket = 0.75f, Fade = 1.6f;
    public AudioDirector director;
    float loud, dull, side;
    bool away;
    Transform cam;

    void Awake()
    {
        if (Songs.Box != null) return;
        Songs.Box = Application.platform == RuntimePlatform.Android ? new PhoneMusic() : (IMusicBox)new PretendMusic();
    }

    void OnDestroy() => Songs.Box?.Stop();

    void OnApplicationPause(bool gone) { away = gone; if (gone) Songs.Hush(); }

    /// The engine may be off as long as the key is turned: an electric car has no other sign of life either.
    public static Songs.Ear Listening()
    {
        if (Game.Mode == PlayerMode.Menu || Game.Paused || Health.Down) return Songs.Ear.Nobody;
        var c = Game.PlayerCar;
        if (c.Alive()) return Game.Mode == PlayerMode.Driving && c.Ignition ? Songs.Ear.Car : Songs.Ear.Nobody;
        if (Game.Mode != PlayerMode.OnFoot) return Songs.Ear.Nobody;
        return !Songs.PocketOn && Songs.CarOn && LeftCar.Now != null ? Songs.Ear.Beside : Songs.Ear.Pocket;
    }

    static readonly CarPart[] holes = { CarPart.DoorL, CarPart.DoorR, CarPart.WindL, CarPart.WindR, CarPart.Boot };
    static float WidestDoor(ICar c)
    {
        float most = c.Rig ? c.Rig.DoorOpen : 0f;
        var d = CarDamage.Of(c); if (d == null || d.Pieces == null) return most;
        for (int i = 0; i < holes.Length; i++) most = Mathf.Max(most, d.Pieces.HowFar(holes[i]) * (holes[i] == CarPart.Boot ? 0.5f : 1f));
        return most;
    }

    void Update()
    {
        Songs.Place(Game.PlayerCar.Alive() ? Songs.Ear.Car : Songs.Ear.Pocket);
        var who = away ? Songs.Ear.Nobody : Listening();
        float want = Pocket, bend = 0f, turn = 0f, dt = Time.unscaledDeltaTime;
        if (who == Songs.Ear.Car && !(director && director.Inside)) { want = Outside; bend = OutsideDull; }
        else if (who == Songs.Ear.Car) want = 1f;
        else if (who == Songs.Ear.Beside)
        {
            var c = LeftCar.Now.transform; if (!cam && Camera.main) cam = Camera.main.transform;
            Vector3 from = Game.Focus ? Game.Focus.position : c.position, to = c.position - from; to.y = 0f;
            (want, bend) = LeftCar.Radio(to.magnitude, WidestDoor(LeftCar.Now));
            if (cam && to.sqrMagnitude > 1f) turn = 0.6f * Vector3.Dot(cam.right, to.normalized) * Mathf.Clamp01(to.magnitude / 6f);
        }
        // from inside to beside the car and back it only changes, everything else begins from silence
        bool same = who == Songs.Listener || who != Songs.Ear.Nobody && Songs.Listener != Songs.Ear.Nobody && who != Songs.Ear.Pocket && Songs.Listener != Songs.Ear.Pocket;
        loud = same ? Mathf.MoveTowards(loud, want, dt * Fade) : 0f; dull = Mathf.MoveTowards(dull, bend, dt * 3f); side = Mathf.MoveTowards(side, turn, dt * 2f);
        Songs.Tick(who, loud * AudioDirector.Master * AudioDirector.Music, dull, side);
    }
}
