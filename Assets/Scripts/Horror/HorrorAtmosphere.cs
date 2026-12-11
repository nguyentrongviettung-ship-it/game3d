using System.Collections;
using UnityEngine;

// Story systems call these methods only after their own quest conditions pass.
public class HorrorAtmosphere : MonoBehaviour
{
    public Light[] corridorLights = new Light[0];
    public AudioSource ambience;
    public AudioSource tension;
    public AudioSource eventSource;
    public AudioClip buildingHum, tensionLoop, powerCut, powerReturn, distantSteps, finalBell;
    [Range(0, 1)] public float masterVolume = 0.7f;
    [Range(0, 1)] public float tensionLevel;
    public bool reducedFlicker = true;
    public float fadeSpeed = 0.4f;
    public bool startWithPowerOff;
    public bool manageEnvironment;
    public Light daylight;
    public float poweredDaylightIntensity = 0.65f;
    Color darkSky, darkEquator, darkGround;
    float darkDaylight;

    float[] originalIntensity;
    bool[] originalEnabled;
    Coroutine sequence;
    bool blackout;
    bool powerRestored;

    void Awake()
    {
        darkSky = RenderSettings.ambientSkyColor;
        darkEquator = RenderSettings.ambientEquatorColor;
        darkGround = RenderSettings.ambientGroundColor;
        if (daylight) darkDaylight = daylight.intensity;
        originalIntensity = new float[corridorLights.Length];
        originalEnabled = new bool[corridorLights.Length];
        for (int i = 0; i < corridorLights.Length; i++)
            if (corridorLights[i])
            {
                originalIntensity[i] = corridorLights[i].intensity;
                originalEnabled[i] = corridorLights[i].enabled;
            }
        if (startWithPowerOff) { blackout = true; SetAll(false); }
    }

    void Start()
    {
        StartLoop(ambience, buildingHum);
        StartLoop(tension, tensionLoop);
        if (ambience) ambience.volume = 0;
        if (tension) tension.volume = 0;
    }

    static void StartLoop(AudioSource source, AudioClip clip)
    {
        if (!source || !clip) return;
        source.clip = clip;
        source.loop = true;
        source.Play();
    }

    void Update()
    {
        // Freeze fades and audio along with the existing Time.timeScale pause convention.
        bool paused = Time.timeScale == 0;
        PauseSource(ambience, paused);
        PauseSource(tension, paused);
        PauseSource(eventSource, paused);
        if (paused) return;
        if (ambience) ambience.volume = Mathf.MoveTowards(ambience.volume,
            masterVolume * (blackout ? 0.04f : 0.23f), fadeSpeed * Time.deltaTime);
        if (tension) tension.volume = Mathf.MoveTowards(tension.volume,
            masterVolume * tensionLevel * 0.35f, fadeSpeed * Time.deltaTime);
    }

    static void PauseSource(AudioSource source, bool paused)
    {
        if (!source) return;
        if (paused) source.Pause(); else source.UnPause();
    }

    public void SetTension(float value) { tensionLevel = Mathf.Clamp01(value); }
    public void FirstAnomaly()
    {
        if (powerRestored) return;
        SetTension(0.25f);
        RunSequence(Flicker());
    }
    public void CutPower()
    {
        // Repairing the fuse permanently protects the lighting for this playthrough.
        if (powerRestored) return;
        CancelSequence();
        blackout = true;
        SetAll(false);
        SetEnvironment(false);
        SetTension(0.6f);
        PlayEvent(powerCut);
    }
    public void RestorePower()
    {
        if (powerRestored) return;
        powerRestored = true;
        SetTension(0.35f);
        RunSequence(Restore());
    }
    public void CollectParkingCard() { SetTension(1); }
    public void BadEnding() { CutPower(); PlayEvent(finalBell); }
    public void GoodEnding() { SetTension(0); RestorePower(); }
    public void PlayDistantSteps() { PlayEvent(distantSteps); }

    public void PlayEvent(AudioClip clip)
    {
        if (eventSource && clip) eventSource.PlayOneShot(clip, masterVolume * 0.65f);
    }

    void CancelSequence()
    {
        if (sequence != null) StopCoroutine(sequence);
        sequence = null;
    }
    void RunSequence(IEnumerator action) { CancelSequence(); sequence = StartCoroutine(action); }
    void SetAll(bool on)
    {
        for (int i = 0; i < corridorLights.Length; i++)
            if (corridorLights[i]) corridorLights[i].enabled = on;
    }
    void SetEnvironment(bool powered)
    {
        if (!manageEnvironment) return;
        RenderSettings.ambientSkyColor = powered ? new Color(0.17f, 0.19f, 0.23f) : darkSky;
        RenderSettings.ambientEquatorColor = powered ? new Color(0.09f, 0.10f, 0.12f) : darkEquator;
        RenderSettings.ambientGroundColor = powered ? new Color(0.035f, 0.04f, 0.05f) : darkGround;
        if (daylight) daylight.intensity = powered ? poweredDaylightIntensity : darkDaylight;
    }
    IEnumerator Flicker()
    {
        if (blackout) yield break;
        // Slow dimming by default; never random full-screen strobing.
        int cycles = reducedFlicker ? 1 : 2;
        for (int c = 0; c < cycles; c++)
        {
            for (float t = 0; t < 1; t += Time.deltaTime / 0.7f)
            {
                for (int i = 0; i < corridorLights.Length; i++)
                    if (corridorLights[i]) corridorLights[i].intensity = originalIntensity[i] *
                        Mathf.Lerp(1, 0.18f, Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
        }
        RestoreIntensities();
        sequence = null;
    }
    IEnumerator Restore()
    {
        RestoreIntensities();
        blackout = false;
        SetEnvironment(true);
        PlayEvent(powerReturn);
        for (int i = 0; i < corridorLights.Length; i++)
        {
            if (corridorLights[i]) corridorLights[i].enabled = true;
            yield return new WaitForSeconds(0.15f);
        }
        sequence = null;
    }
    void RestoreIntensities()
    {
        for (int i = 0; i < corridorLights.Length; i++)
            if (corridorLights[i]) corridorLights[i].intensity = originalIntensity[i];
    }
    void OnDisable()
    {
        CancelSequence();
        RestoreIntensities();
        for (int i = 0; i < corridorLights.Length; i++)
            if (corridorLights[i]) corridorLights[i].enabled = originalEnabled[i];
        SetEnvironment(false);
        if (ambience) ambience.Stop();
        if (tension) tension.Stop();
        if (eventSource) eventSource.Stop();
    }
}
