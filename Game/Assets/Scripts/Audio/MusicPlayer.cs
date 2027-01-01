using UnityEngine;

/// Lets the player's music sound where it belongs: clear inside his car, dull when the camera is outside, from the pocket when he walks.
/// Silent without the key, in menus and while the game is away. AudioDirector makes it.
public class MusicPlayer : MonoBehaviour
{
    const float Outside = 0.55f, OutsideDull = 0.7f, Pocket = 0.75f, Fade = 1.6f;
    public AudioDirector director;
    float loud, dull;
    bool away;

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
        return Game.Mode == PlayerMode.OnFoot ? Songs.Ear.Pocket : Songs.Ear.Nobody;
    }

    void Update()
    {
        var who = away ? Songs.Ear.Nobody : Listening();
        bool inside = director && director.Inside;
        float want = who == Songs.Ear.Car ? inside ? 1f : Outside : Pocket, bend = who == Songs.Ear.Car && !inside ? OutsideDull : 0f, dt = Time.unscaledDeltaTime;
        loud = who != Songs.Listener ? 0f : Mathf.MoveTowards(loud, want, dt * Fade); dull = Mathf.MoveTowards(dull, bend, dt * 3f);
        Songs.Tick(who, loud * AudioDirector.Master * AudioDirector.Music, dull);
    }
}
