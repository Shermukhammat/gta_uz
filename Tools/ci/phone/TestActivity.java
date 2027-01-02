package com.birgroup.musictest;

import android.app.Activity;
import android.content.Intent;
import android.media.AudioManager;
import android.os.Bundle;
import android.util.Log;
import com.birgroup.gtauz.PhoneMusic;
import java.lang.reflect.Method;

/**
 * Tries Plugins/Android/PhoneMusic.java on a real Android, the way the game calls it: from a thread of its own that is not Android's main thread.
 * Every line in the log that begins with "MUSIC ok" or "MUSIC FAILED" is one check. Tools/ci/phone/run.sh starts it.
 */
public class TestActivity extends Activity {
    static final String[] NAMES = { "NONE", "LOADING", "PLAYING", "PAUSED", "ENDED", "BROKEN", "TAKEN" };
    static boolean started;
    volatile boolean front;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        if (!started) { started = true; new Thread(this::all, "Game").start(); }
    }
    @Override protected void onResume() { super.onResume(); front = true; }
    @Override protected void onPause() { super.onPause(); front = false; }

    static void say(String s) { Log.i("MUSIC", s); }
    static void check(boolean good, String what) { say((good ? "ok " : "FAILED ") + what + " | " + now()); }
    static String now() { return NAMES[PhoneMusic.state()] + " at " + PhoneMusic.position() + " ms"; }
    /** The old plugin had no side. */
    static void sound(float loud, float dull) {
        for (Method m : PhoneMusic.class.getMethods()) if (m.getName().equals("sound"))
            try { if (m.getParameterTypes().length == 3) m.invoke(null, loud, dull, 0f); else m.invoke(null, loud, dull); } catch (Exception e) { say("FAILED sound " + e); }
    }
    static void rest(long ms) { try { Thread.sleep(ms); } catch (InterruptedException e) { /* never */ } }
    static boolean until(int state, long most) { for (long t = 0; t < most; t += 50) { if (PhoneMusic.state() == state) return true; rest(50); } return PhoneMusic.state() == state; }
    /** It plays and the time runs. */
    static boolean runs(long most) { if (!until(2, most)) return false; int a = PhoneMusic.position(); rest(1200); int b = PhoneMusic.position(); return b > a + 400; }

    void all() {
        try {
            rest(1500);
            String list = PhoneMusic.list(this, 3000);
            String[] rows = list.split("\u0002");
            say("list: " + list.replace('\u0001', '|').replace("\u0002", " ; "));
            check(list.length() > 0 && rows.length >= 4, "the songs of the phone are found: " + (list.isEmpty() ? 0 : rows.length));
            if (list.isEmpty()) { say("done"); return; }
            sound(0f, 0f);
            for (String row : rows) {
                long id = Long.parseLong(row.split("\u0001")[0]);
                PhoneMusic.play(this, id); sound(0.7f, 0f);
                check(runs(6000), "plays " + row.split("\u0001")[1]);
            }
            check(((AudioManager) getSystemService(AUDIO_SERVICE)).isMusicActive(), "Android itself hears music");
            long first = Long.parseLong(rows[0].split("\u0001")[0]);
            PhoneMusic.play(this, first); runs(6000);
            PhoneMusic.pause(); rest(300); int at = PhoneMusic.position(); rest(600); check(PhoneMusic.state() == 3 && Math.abs(PhoneMusic.position() - at) < 60, "pause");
            PhoneMusic.resume(); check(runs(3000), "goes on after the pause");
            sound(0.3f, 0.8f); check(runs(1000), "dull, as from outside"); sound(0.7f, 0f); check(runs(1000), "clear again");
            PhoneMusic.play(this, first); PhoneMusic.pause(); rest(2500); check(PhoneMusic.state() == 3, "paused before it was ready"); PhoneMusic.resume(); check(runs(3000), "and goes on");
            PhoneMusic.stop(this); rest(300); check(PhoneMusic.state() == 0, "stopped");

            // Android 15 and later refuse the sound focus to an app that is not in front: the answer to the permission question can fall into that moment.
            startActivity(new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_HOME).setFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
            rest(9000); say("in the background: " + !front);
            PhoneMusic.play(this, first); rest(1500); say("asked for in the background: " + now());
            for (int i = 0; i < 600 && !front; i++) rest(100);
            rest(1000); say("in front again: " + front);
            for (int i = 0; i < 4 && PhoneMusic.state() != 2; i++) { PhoneMusic.resume(); rest(1000); }
            check(runs(1000), "a song begun in the background sounds when the game is back");

            PhoneMusic.play(this, 999999999L); rest(1500); check(PhoneMusic.state() == 5, "a file that is gone ends as broken");
            PhoneMusic.play(this, first); check(runs(6000), "and the next one plays");
            PhoneMusic.stop(this);
        } catch (Throwable t) { say("FAILED with " + Log.getStackTraceString(t)); }
        say("done");
    }
}
