using UnityEngine;

// Quiet background nature sounds: birds by day, crickets at night.
// Switches with a smooth crossfade when the SKY setting changes between day and night.
// Volume comes from GameSettings.SoundVolume (the SOUND slider). Put it on any object in the game scene.
public class AmbientAudio : MonoBehaviour
{
    [SerializeField] private AudioClip _dayLoop;
    [SerializeField] private AudioClip _nightLoop;

    [Tooltip("Keep it low, so it does not cover the music. 0.15-0.3 is a good range.")]
    [SerializeField, Range(0f, 1f)] private float _volume = 0.2f;

    [Tooltip("Day / night crossfade time, in seconds.")]
    [SerializeField] private float _fadeTime = 3f;

    private AudioSource _daySource;
    private AudioSource _nightSource;
    private float _nightBlend;

    private void Awake()
    {
        _daySource = CreateSource("Ambient_Day", _dayLoop);
        _nightSource = CreateSource("Ambient_Night", _nightLoop);
    }

    private void Start()
    {
        _nightBlend = SkyController.IsNight ? 1f : 0f;

        PlayFromRandomPoint(_daySource);
        PlayFromRandomPoint(_nightSource);

        ApplyVolumes();
    }

    private void Update()
    {
        float target = SkyController.IsNight ? 1f : 0f;
        _nightBlend = Mathf.MoveTowards(_nightBlend, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, _fadeTime));

        ApplyVolumes();
    }

    private void ApplyVolumes()
    {
        float volume = _volume * GameSettings.SoundVolume;

        _daySource.volume = (1f - _nightBlend) * volume;
        _nightSource.volume = _nightBlend * volume;
    }

    // Random start point, so the loop does not sound the same every time.
    private static void PlayFromRandomPoint(AudioSource source)
    {
        if (source.clip == null) return;

        source.Play();
        source.time = Random.Range(0f, source.clip.length * 0.9f);
    }

    private AudioSource CreateSource(string sourceName, AudioClip clip)
    {
        GameObject child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        return source;
    }
}
