package com.birgroup.gtauz;

import android.content.ContentResolver;
import android.content.ContentUris;
import android.content.Context;
import android.database.Cursor;
import android.media.AudioAttributes;
import android.media.AudioFocusRequest;
import android.media.AudioManager;
import android.media.MediaPlayer;
import android.media.audiofx.Equalizer;
import android.net.Uri;
import android.provider.MediaStore;

/**
 * The music files that lie on the player's own phone: their list, and one player for the car radio and the phone of the hero.
 * Scripts/Audio/PhoneMusic.cs calls it. Nothing here throws into the game: a file that cannot be played ends in the state BROKEN.
 */
public final class PhoneMusic {
    private static final int NONE = 0, LOADING = 1, PLAYING = 2, PAUSED = 3, ENDED = 4, BROKEN = 5, TAKEN = 6;      // the same as MusicState
    private static final char FIELD = '\u0001', ROW = '\u0002';

    private static MediaPlayer player;
    private static Equalizer tone;
    private static AudioFocusRequest focus;
    private static int state = NONE;
    private static boolean want, called;        // should it sound as soon as it can? does somebody call?
    private static float loud = 1f, dull = 0f;

    private PhoneMusic() { }

    /** All songs, the newest first: number, title, artist, album and length in milliseconds of each. Takes a moment: not on the game's own thread. */
    public static String list(Context context, int most) {
        StringBuilder all = new StringBuilder(4096);
        String[] fields = { MediaStore.Audio.Media._ID, MediaStore.Audio.Media.TITLE, MediaStore.Audio.Media.ARTIST, MediaStore.Audio.Media.DURATION };
        ContentResolver files = context.getContentResolver();
        try (Cursor row = files.query(MediaStore.Audio.Media.EXTERNAL_CONTENT_URI, fields,
                MediaStore.Audio.Media.IS_MUSIC + " != 0 AND " + MediaStore.Audio.Media.DURATION + " >= 20000", null, MediaStore.Audio.Media.DATE_ADDED + " DESC")) {
            while (row != null && most-- > 0 && row.moveToNext())
                all.append(row.getLong(0)).append(FIELD).append(clean(row.getString(1))).append(FIELD).append(clean(row.getString(2))).append(FIELD).append(row.getLong(3)).append(ROW);
        } catch (RuntimeException e) { return all.toString(); }        // no permission any more, or a broken list: what was read so far
        return all.toString();
    }

    private static String clean(String s) { return s == null || s.equals(MediaStore.UNKNOWN_STRING) ? "" : s.replace(FIELD, ' ').replace(ROW, ' '); }

    public static synchronized void play(Context context, long song) {
        drop();
        want = true; state = LOADING;
        try {
            final MediaPlayer p = player = new MediaPlayer();
            p.setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_GAME).setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build());
            p.setOnPreparedListener(m -> ready(m));
            p.setOnCompletionListener(m -> set(m, ENDED));
            p.setOnErrorListener((m, what, extra) -> { set(m, BROKEN); return true; });
            p.setDataSource(context, ContentUris.withAppendedId(MediaStore.Audio.Media.EXTERNAL_CONTENT_URI, song));
            p.prepareAsync();
            listen(context);
        } catch (Exception e) { drop(); state = BROKEN; }
    }

    private static synchronized void set(MediaPlayer m, int now) { if (m == player) state = now; }

    private static synchronized void ready(MediaPlayer m) {
        if (m != player) return;
        try { tone = new Equalizer(0, m.getAudioSessionId()); tone.setEnabled(true); } catch (RuntimeException e) { tone = null; }      // some phones have none
        sound();
        try { boolean go = want && !called; if (go) m.start(); state = go ? PLAYING : PAUSED; } catch (IllegalStateException e) { state = BROKEN; }
    }

    public static synchronized void pause() {
        want = false;
        try { if (state == PLAYING) { player.pause(); state = PAUSED; } } catch (IllegalStateException e) { state = BROKEN; }
    }

    public static synchronized void resume() {
        want = true;
        try { if (state == PAUSED && !called) { player.start(); state = PLAYING; } } catch (IllegalStateException e) { state = BROKEN; }
    }

    public static synchronized void stop(Context context) {
        drop(); state = NONE; want = false;
        if (focus != null) { manager(context).abandonAudioFocusRequest(focus); focus = null; called = false; }
    }

    private static void drop() {
        if (tone != null) { try { tone.release(); } catch (RuntimeException e) { /* it is gone anyway */ } tone = null; }
        if (player != null) { MediaPlayer old = player; player = null; try { old.release(); } catch (RuntimeException e) { /* it is gone anyway */ } }
    }

    /** loud 0..1; dull 0 = clear, 1 = heard through the closed doors of a car. */
    public static synchronized void sound(float newLoud, float newDull) {
        boolean bend = Math.abs(newDull - dull) > 0.02f; loud = newLoud; dull = bend ? newDull : dull;
        if (player == null || state == LOADING || state == BROKEN) return;
        try { player.setVolume(loud, loud); } catch (IllegalStateException e) { return; }
        if (bend) bend();
    }

    private static void sound() { try { player.setVolume(loud, loud); } catch (IllegalStateException e) { return; } bend(); }

    private static void bend() {
        if (tone == null) return;
        try {
            short[] range = tone.getBandLevelRange();
            for (short i = 0; i < tone.getNumberOfBands(); i++) {
                double high = Math.max(0, Math.log(tone.getCenterFreq(i) / 300000.0) / Math.log(2));       // octaves over 300 Hz
                tone.setBandLevel(i, (short) Math.max(range[0], Math.round(-dull * high * 480)));
            }
        } catch (RuntimeException e) { tone = null; }
    }

    public static synchronized int state() { return state; }

    /** Milliseconds from the start of the song. */
    public static synchronized int position() {
        try { return player != null && (state == PLAYING || state == PAUSED) ? player.getCurrentPosition() : 0; } catch (IllegalStateException e) { return 0; }
    }

    private static AudioManager manager(Context c) { return (AudioManager) c.getSystemService(Context.AUDIO_SERVICE); }

    /** Other players go silent while this one plays, and this one while somebody calls. */
    private static void listen(Context context) {
        if (focus != null) return;
        focus = new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN)
            .setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_GAME).setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build())
            .setOnAudioFocusChangeListener(change -> focused(change)).build();
        called = manager(context).requestAudioFocus(focus) == AudioManager.AUDIOFOCUS_REQUEST_FAILED;
    }

    private static synchronized void focused(int change) {
        if (change == AudioManager.AUDIOFOCUS_LOSS) { drop(); focus = null; called = false; state = TAKEN; return; }
        if (change == AudioManager.AUDIOFOCUS_LOSS_TRANSIENT_CAN_DUCK) return;
        called = change != AudioManager.AUDIOFOCUS_GAIN;
        try {
            if (called && state == PLAYING) { player.pause(); state = PAUSED; }
            else if (!called && want && state == PAUSED) { player.start(); state = PLAYING; }
        } catch (IllegalStateException e) { state = BROKEN; }
    }
}
