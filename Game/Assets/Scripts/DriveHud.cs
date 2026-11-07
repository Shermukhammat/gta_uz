using UnityEngine;
using UnityEngine.UI;

/// Speed + FPS on screen, and a [PERF] line in the log every 5 s (read with: adb logcat -s Unity).
public class DriveHud : MonoBehaviour
{
    public CarController car;
    public Text speedText;
    public Text fpsText;
    public int targetFps = 60;

    float acc, worst;
    int frames;
    float logAcc;
    int logFrames;
    float logWorst;

    void Awake()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = targetFps;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    void Start()
    {
        // Game-style HUD (pedals, round buttons, speedometer) built in code at startup.
        var style = GetComponent<HudStyle>();
        if (!style) style = gameObject.AddComponent<HudStyle>();
        style.car = car;
        style.Build();
        if (speedText) speedText.gameObject.SetActive(false);
        if (fpsText) { fpsText.fontSize = 22; fpsText.color = new Color(1, 1, 1, 0.55f); }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        acc += dt; frames++; worst = Mathf.Max(worst, dt);
        logAcc += dt; logFrames++; logWorst = Mathf.Max(logWorst, dt);

        if (car && speedText) speedText.text = Mathf.RoundToInt(car.SpeedKmh) + " km/soat";

        if (acc >= 0.5f)
        {
            if (fpsText) fpsText.text = Mathf.RoundToInt(frames / acc) + " FPS";
            acc = 0f; frames = 0; worst = 0f;
        }

        if (logAcc >= 5f)
        {
            Debug.Log($"[PERF] avg {logFrames / logAcc:F1} fps, avg {logAcc * 1000f / logFrames:F1} ms, worst {logWorst * 1000f:F1} ms, speed {(car ? car.SpeedKmh : 0f):F0} km/h");
            logAcc = 0f; logFrames = 0; logWorst = 0f;
        }
    }
}
