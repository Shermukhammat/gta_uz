using UnityEngine;
using UnityEngine.UI;

/// The music page of the hero's phone: the songs that are saved on the player's own phone. The same list plays in his cars (RadioStrip). The rules: Songs.
public partial class HeroPhone
{
    RectTransform player, hint;
    Text songName, songArtist, songAt, songLeft, hintText;
    RectTransform songBar;
    TapButton playKey, mixKey, hintKey;
    Image hintPic;
    PhoneList songs;
    int shownSong = -2, shownSecond = -1;

    void BuildMusic(RectTransform t)
    {
        Head(t, "Musiqa", Pink);

        player = Ui.Fill(t, "Player");
        songName = Say(player, "Song", -164, 42, Color.white, TextAnchor.MiddleLeft, 30, Width - 60, Ui.Skin.title);
        songArtist = Say(player, "Artist", -208, 30, Ui.White);
        var bar = Ui.Box(player, "Bar", Ui.TopLeft, new Vector2(30, -248), new Vector2(Width - 60, 6), new Vector2(0, 0.5f)); Ui.Pic(bar, "white", new Color(1, 1, 1, 0.22f));
        songBar = Ui.Box(bar, "Done", Ui.Left, Vector2.zero, new Vector2(Width - 60, 6), new Vector2(0, 0.5f)); Ui.Pic(songBar, "white", Color.white);
        songAt = Say(player, "At", -270, 24, Ui.Dim, TextAnchor.MiddleLeft, 30, 120, Ui.Skin.text);
        songLeft = Say(player, "Length", -270, 24, Ui.Dim, TextAnchor.MiddleRight, Width - 150, 120, Ui.Skin.text);
        mixKey = MusicKey("shuffle", -176, 84, 44, () => { Songs.Shuffle(); Toast.Say(Songs.Mixed ? "Aralash tartib" : "Ro‘yxat tartibida"); });
        var b = MusicKey("skip", -96, 88, 44, Songs.Back); b.icon.transform.localScale = new Vector3(-1, 1, 1);
        playKey = MusicKey("play", 0, 104, 50, Songs.Toggle);
        Ui.Pic(Ui.Fill(playKey.transform, "Ring"), "disc", Color.white).transform.SetAsFirstSibling(); playKey.icon.color = Hex(0x3A0A26);
        MusicKey("skip", 96, 88, 44, Songs.Next);

        songs = PhoneList.Create(player, Width, Bar, 410, 92, SongRow, i => { if (Songs.Chosen == i && Songs.On) Songs.Toggle(); else Songs.Pick(i); });

        // instead of all that: why there is nothing to hear
        hint = Ui.Fill(t, "Hint");
        hintPic = Ui.Pic(Ui.Box(hint, "Picture", Ui.Top, new Vector2(0, -330), new Vector2(150, 150)), "music", Fade(Color.white, 0.9f));
        hintText = Ui.Label(Ui.Box(hint, "Words", Ui.Top, new Vector2(0, -540), new Vector2(Width - 76, 220)), "", 32, Ui.White, TextAnchor.UpperCenter, Ui.Skin.text, false);
        hintText.horizontalOverflow = HorizontalWrapMode.Wrap; hintText.lineSpacing = 1.05f;
        hintKey = Wide(hint, -760, Color.white, Hex(0x3A0A26), () => { Songs.Open(); LookMusic(false); });
    }

    TapButton MusicKey(string icon, float x, float size, float pic, System.Action act)
    {
        var rt = Ui.Box(player, icon, Ui.Top, new Vector2(x, -338), new Vector2(size, size));
        Ui.Pic(rt, "white", Color.clear, true);
        var b = rt.gameObject.AddComponent<TapButton>(); b.Tapped = act;
        b.icon = Ui.Icon(rt, icon, Vector2.zero, pic, Ui.White);
        return b;
    }

    void LookMusic(bool fresh)
    {
        bool ready = Songs.State == Songs.Look.Ready;
        player.gameObject.SetActive(ready); hint.gameObject.SetActive(!ready);
        if (!ready)
        {
            var s = Songs.State;
            hintText.text = s == Songs.Look.Reading ? "Telefoningizdagi qo‘shiqlar izlanmoqda…" : s == Songs.Look.Empty ? "Telefoningizda qo‘shiq topilmadi. Telegramdagi qo‘shiqni avval telefonga saqlang: qo‘shiqdagi uch nuqta, «Musiqaga saqlash» (Save to music)" :
                            s == Songs.Look.Asking ? "Telefon ruxsat so‘rayapti: «Ruxsat berish»ni bosing" :
                            "O‘z musiqangizni shu yerda va mashinada eshiting. Buning uchun o‘yinga musiqa fayllarini ko‘rishga ruxsat bering. Savol chiqmasa: telefon sozlamalari, Ilovalar, UZ Drive, Ruxsatlar";
            hintKey.label.text = s == Songs.Look.Empty ? "Yana izlash" : "Ruxsat berish";
            hintKey.gameObject.SetActive(s == Songs.Look.Refused || s == Songs.Look.Empty);
            shownSong = -2;
            return;
        }
        playKey.icon.sprite = Ui.Skin.Get(Songs.On ? "pause" : "play");
        mixKey.icon.color = Songs.Mixed ? Color.white : new Color(1, 1, 1, 0.42f);
        var now = Songs.Now;
        if (shownSong != Songs.Chosen || fresh)
        {
            shownSong = Songs.Chosen; shownSecond = -1;
            Ui.Fit(songName, now != null ? now.title : "", Width - 60); Ui.Fit(songArtist, now != null ? now.artist == "" ? "Noma’lum ijrochi" : now.artist : "", Width - 60);
            songLeft.text = now != null ? now.Length : "";
        }
        songs.Show(Songs.All.Count, false);
        if (fresh && Songs.Chosen >= 0) songs.Reach(Songs.Chosen);
        TickMusic();
    }

    void TickMusic()
    {
        var now = Songs.Now;
        if (now == null || Songs.State != Songs.Look.Ready) return;
        int s = (int)Songs.Position;
        if (s == shownSecond) return;
        shownSecond = s;
        songAt.text = s / 60 + ":" + (s % 60).ToString("00");
        songBar.localScale = new Vector3(now.seconds > 1f ? Mathf.Clamp01(s / now.seconds) : 0f, 1f, 1f);
    }

    static void SongRow(PhoneList.Row r)
    {
        var s = Songs.All[r.index]; bool now = r.index == Songs.Chosen;
        r.icon.sprite = Ui.Skin.Get(now && Songs.On ? "sound" : "music"); r.icon.color = now ? Color.white : Fade(Pink, 0.85f);
        r.back.color = now ? Fade(Pink, 0.28f) : Color.clear;
        Ui.Fit(r.name, s.title, Width - 204); Ui.Fit(r.note, s.artist == "" ? "Noma’lum ijrochi" : s.artist, Width - 204);
        r.value.text = s.Length; r.value.color = Ui.Dim;
    }
}
