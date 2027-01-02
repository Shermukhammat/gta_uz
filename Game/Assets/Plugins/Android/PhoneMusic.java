package com.birgroup.gtauz;

import android.content.ActivityNotFoundException;
import android.content.ContentResolver;
import android.content.ContentUris;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.media.AudioAttributes;
import android.media.AudioFocusRequest;
import android.media.AudioManager;
import android.media.MediaPlayer;
import android.media.audiofx.Equalizer;
import android.net.Uri;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.SystemClock;
import android.provider.MediaStore;
import android.provider.Settings;
import android.util.Log;

/**
 * The music files that lie on the player's own phone: their list, and one player for the radio of the cars and the phone of the hero.
 * Scripts/Audio/PhoneMusic.cs calls it. Nothing here throws into the game: a file that cannot be played ends in the state BROKEN.
 *
 * The player lives on a thread of its own with a message queue, because Android brings its answers ("ready", "over") to the thread that made it,
 * and the game's thread does not read such messages. The game only leaves wishes here and reads the state; it never waits.
 * Tried on a real Android by Tools/ci/phone.
 */
public final class PhoneMusic {
    private static final int NONE = 0, LOADING = 1, PLAYING = 2, PAUSED = 3, ENDED = 4, BROKEN = 5, TAKEN = 6;      // the same as MusicState
    private static final char FIELD = '\u0001', ROW = '\u0002';
    private static final String TAG = "PhoneMusic";
    private static final long PATIENCE = 9000;           // ms that a file may take to begin

    private static Handler work;
    private static volatile int state = NONE;
    private static volatile int place; private static volatile long seen;       // where the song was, and when that was looked at
    private static volatile float loud = 1f, dull = 0f, side = 0f;

    // only on the player's own thread
    private static MediaPlayer player;
    private static Equalizer tone;
    private static boolean noTone;
    private static AudioFocusRequest focus;
    private static AudioManager manager;
    private static boolean want, held, called;           // should it sound as soon as it can? is the sound ours? does somebody call?
    private static long begun;
    private static float heardDull = -1f;

    private PhoneMusic() { }

    /** All songs, the newest first: number, title, artist and length in milliseconds of each. Takes a moment: not on the game's own thread. */
    public static String list(Context context, int most) {
        StringBuilder all = new StringBuilder(4096);
        String[] fields = { MediaStore.Audio.Media._ID, MediaStore.Audio.Media.TITLE, MediaStore.Audio.Media.ARTIST, MediaStore.Audio.Media.DURATION };
        ContentResolver files = context.getContentResolver();
        int found = 0;
        // a file that has just come has no length yet
        try (Cursor row = files.query(MediaStore.Audio.Media.EXTERNAL_CONTENT_URI, fields,
                MediaStore.Audio.Media.IS_MUSIC + " != 0 AND (" + MediaStore.Audio.Media.DURATION + " IS NULL OR " + MediaStore.Audio.Media.DURATION + " >= 20000)", null, MediaStore.Audio.Media.DATE_ADDED + " DESC")) {
            while (row != null && found < most && row.moveToNext()) {
                all.append(row.getLong(0)).append(FIELD).append(clean(row.getString(1))).append(FIELD).append(clean(row.getString(2))).append(FIELD).append(row.getLong(3)).append(ROW);
                found++;
            }
        } catch (RuntimeException e) { Log.w(TAG, "list", e); }        // no permission any more, or a broken list: what was read so far
        Log.i(TAG, found + " songs");
        return all.toString();
    }

    private static String clean(String s) { return s == null || s.equals(MediaStore.UNKNOWN_STRING) ? "" : s.replace(FIELD, ' ').replace(ROW, ' '); }

    /** The page of Android's settings where the permission can still be given after it was refused. */
    public static void settings(Context context) {
        try {
            context.startActivity(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.fromParts("package", context.getPackageName(), null)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
        } catch (ActivityNotFoundException e) { Log.w(TAG, "settings", e); }
    }

    private static synchronized Handler work() {
        if (work == null) { HandlerThread t = new HandlerThread("PhoneMusic"); t.start(); work = new Handler(t.getLooper()); }
        return work;
    }

    // ------------------------------------------------------------------ wishes of the game

    public static void play(Context context, long song) {
        final Context app = context.getApplicationContext();
        state = LOADING; place = 0;
        work().post(() -> begin(app, song));
    }

    public static void pause() { work().post(() -> { want = false; hold(); }); }

    public static void resume() { work().post(() -> { want = true; go(); }); }

    public static void stop(Context context) {
        state = NONE;
        work().post(() -> { want = false; drop(); state = NONE; letGo(); });
    }

    /** loud 0..1; dull 0 = clear, 1 = heard through the closed doors of a car; side -1 left .. 1 right. */
    public static void sound(float newLoud, float newDull, float newSide) {
        loud = newLoud; dull = newDull; side = newSide;
        work().removeCallbacks(tune); work().post(tune);
    }

    public static int state() { return state; }

    /** Milliseconds from the start of the song. */
    public static int position() {
        int s = state; if (s == PLAYING) return place + (int) (SystemClock.elapsedRealtime() - seen);
        return s == PAUSED ? place : 0;
    }

    // ------------------------------------------------------------------ the player's thread

    private static void begin(Context app, long song) {
        drop();
        want = true; state = LOADING; begun = SystemClock.elapsedRealtime();
        if (manager == null) manager = (AudioManager) app.getSystemService(Context.AUDIO_SERVICE);
        try {
            final MediaPlayer p = player = new MediaPlayer();
            p.setAudioAttributes(kind());
            p.setOnPreparedListener(m -> { if (m == player) { state = PAUSED; place = 0; tune.run(); if (want) go(); } });
            p.setOnCompletionListener(m -> { if (m == player) state = ENDED; });
            p.setOnErrorListener((m, what, extra) -> { Log.w(TAG, "error " + what + ", " + extra); if (m == player) fail(); return true; });
            p.setDataSource(app, ContentUris.withAppendedId(MediaStore.Audio.Media.EXTERNAL_CONTENT_URI, song));
            p.prepareAsync();
        } catch (Exception e) { Log.w(TAG, "song " + song, e); fail(); return; }
        work().removeCallbacks(watch); work().postDelayed(watch, 250);
    }

    private static AudioAttributes kind() { return new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build(); }

    private static void fail() { drop(); state = BROKEN; }

    private static void go() {
        if (player == null || state != PAUSED) return;
        ask();
        if (called) return;
        try { player.start(); state = PLAYING; look(); work().removeCallbacks(watch); work().postDelayed(watch, 250); } catch (IllegalStateException e) { fail(); }
    }

    private static void hold() {
        if (player == null || state != PLAYING) return;
        try { look(); player.pause(); state = PAUSED; } catch (IllegalStateException e) { fail(); }
    }

    private static void look() { place = player.getCurrentPosition(); seen = SystemClock.elapsedRealtime(); }

    /** Four times a second while there is something to watch: where the song is, and whether a file never begins. */
    private static final Runnable watch = new Runnable() {
        @Override public void run() {
            if (player == null) return;
            if (state == LOADING && SystemClock.elapsedRealtime() - begun > PATIENCE) { Log.w(TAG, "never ready"); fail(); return; }
            try { if (state == PLAYING) look(); } catch (IllegalStateException e) { fail(); return; }
            if (state == PLAYING || state == LOADING) work().postDelayed(this, 250);
        }
    };

    private static void drop() {
        if (tone != null) { try { tone.release(); } catch (RuntimeException e) { /* it is gone anyway */ } tone = null; }
        heardDull = -1f;
        if (player != null) { MediaPlayer old = player; player = null; try { old.release(); } catch (RuntimeException e) { /* it is gone anyway */ } }
    }

    private static final Runnable tune = new Runnable() {
        @Override public void run() {
            if (player == null || state == LOADING || state == BROKEN) return;
            float d = dull, l = loud * (1f - 0.25f * d), s = side;
            try { player.setVolume(l * Math.min(1f, 1f - s), l * Math.min(1f, 1f + s)); } catch (IllegalStateException e) { return; }
            if (Math.abs(d - heardDull) > 0.02f) { heardDull = d; bend(d); }
        }
    };

    /** Takes the high tones away. Made only when it is needed: a song never depends on it, and some phones have no equalizer. */
    private static void bend(float d) {
        if (noTone || tone == null && d < 0.02f) return;
        try {
            if (tone == null) tone = new Equalizer(0, player.getAudioSessionId());
            short[] range = tone.getBandLevelRange();
            for (short i = 0; i < tone.getNumberOfBands(); i++) {
                double high = Math.max(0, Math.log(tone.getCenterFreq(i) / 300000.0) / Math.log(2));       // octaves over 300 Hz
                tone.setBandLevel(i, (short) Math.max(range[0], Math.round(-d * high * 480)));
            }
            tone.setEnabled(d >= 0.02f);
        } catch (RuntimeException e) { Log.w(TAG, "no equalizer", e); noTone = true; if (tone != null) { try { tone.release(); } catch (RuntimeException x) { /* gone */ } tone = null; } }
    }

    // ------------------------------------------------------------------ other apps and calls

    /**
     * Other players go silent while this one plays, and this one while somebody calls. Android may say no for other reasons too: since version 15
     * to every app that is not quite in front yet, as just after the question for the permission. Only a call keeps the music from playing.
     */
    private static void ask() {
        if (held) { called = false; return; }
        if (focus == null) focus = new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN).setAudioAttributes(kind()).setOnAudioFocusChangeListener(change -> focused(change), work()).build();
        held = manager.requestAudioFocus(focus) == AudioManager.AUDIOFOCUS_REQUEST_GRANTED;
        int mode = manager.getMode();
        called = !held && (mode == AudioManager.MODE_IN_CALL || mode == AudioManager.MODE_IN_COMMUNICATION || mode == AudioManager.MODE_RINGTONE);
        if (!held) Log.i(TAG, "no sound focus, mode " + mode);
    }

    private static void letGo() { if (focus != null) { manager.abandonAudioFocusRequest(focus); focus = null; } held = called = false; }

    private static void focused(int change) {
        Log.i(TAG, "sound focus " + change);
        if (change == AudioManager.AUDIOFOCUS_LOSS) { boolean sounded = state == PLAYING || state == LOADING; letGo(); if (sounded) { drop(); state = TAKEN; } return; }
        if (change == AudioManager.AUDIOFOCUS_LOSS_TRANSIENT_CAN_DUCK) return;
        if (change == AudioManager.AUDIOFOCUS_GAIN) { held = true; called = false; if (want) go(); return; }
        held = false; called = true; hold();             // asked for again with the next resume(), which the game sends every second while it wants music
    }
}
