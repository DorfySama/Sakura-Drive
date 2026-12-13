using UnityEngine;

// Plays a list of music tracks one after another with a smooth crossfade between them.
// Use one MusicPlayer per scene: menu (Sakura Sunset), game (Mountain Pass + Island Morning), loading (Garage Lights).
// The music volume comes from GameSettings (the settings window), so it is the same in all scenes.
public class MusicPlayer : MonoBehaviour
{
    [Header("Tracks")]
    [Tooltip("Tracks in play order. With one track it simply loops with a crossfade into itself.")]
    [SerializeField] private AudioClip[] _tracks;

    [Tooltip("ON = start from a random track instead of the first one.")]
    [SerializeField] private bool _randomStart = true;

    [Header("Fades")]
    [Tooltip("Length of the crossfade between two tracks, in seconds.")]
    [SerializeField] private float _crossfadeTime = 4f;

    [Tooltip("Fade-in when the scene starts, in seconds.")]
    [SerializeField] private float _startFadeTime = 2f;

    [Header("Volume")]
    [Tooltip("Loudness of this player before the settings volume is applied. Use it to balance scenes.")]
    [SerializeField, Range(0f, 1f)] private float _baseVolume = 0.8f;

    private AudioSource _sourceA;
    private AudioSource _sourceB;
    private AudioSource _current;
    private AudioSource _next;

    private int _trackIndex;
    private float _fadeTimer;
    private float _fadeDuration;
    private bool _isFading;
    private bool _fadeInOnly;

    public static MusicPlayer Instance { get; private set; }

    private void Awake()
    {
        Instance = this;

        // Menu and loading scenes have no camera, so there may be no AudioListener. Without it nothing is heard.
        if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();

        _sourceA = CreateSource("Music A");
        _sourceB = CreateSource("Music B");
        _current = _sourceA;
        _next = _sourceB;
    }

    private void Start()
    {
        if (_tracks == null || _tracks.Length == 0)
        {
            Debug.LogWarning("MusicPlayer: no tracks assigned.", this);
            enabled = false;
            return;
        }

        _trackIndex = _randomStart ? Random.Range(0, _tracks.Length) : 0;

        _current.clip = _tracks[_trackIndex];
        _current.volume = 0f;
        _current.Play();

        StartFade(_startFadeTime, fadeInOnly: true);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        // Unscaled time, so the music keeps fading normally while the game is paused.
        float dt = Time.unscaledDeltaTime;

        if (_isFading)
        {
            UpdateFade(dt);
            return;
        }

        _current.volume = TargetVolume;

        float timeLeft = _current.clip.length - _current.time;
        if (timeLeft <= _crossfadeTime) PlayNextTrack();
    }

    private float TargetVolume => _baseVolume * GameSettings.MusicVolume;

    private void PlayNextTrack()
    {
        _trackIndex = (_trackIndex + 1) % _tracks.Length;

        _next.clip = _tracks[_trackIndex];
        _next.volume = 0f;
        _next.Play();

        StartFade(_crossfadeTime, fadeInOnly: false);
    }

    private void StartFade(float duration, bool fadeInOnly)
    {
        _fadeDuration = Mathf.Max(0.01f, duration);
        _fadeTimer = 0f;
        _fadeInOnly = fadeInOnly;
        _isFading = true;
    }

    private void UpdateFade(float dt)
    {
        _fadeTimer += dt;
        float t = Mathf.Clamp01(_fadeTimer / _fadeDuration);

        // Smooth curve, so the volume change does not sound linear and abrupt.
        float smooth = t * t * (3f - 2f * t);

        if (_fadeInOnly)
        {
            _current.volume = smooth * TargetVolume;
        }
        else
        {
            _current.volume = (1f - smooth) * TargetVolume;
            _next.volume = smooth * TargetVolume;
        }

        if (t < 1f) return;

        _isFading = false;

        if (_fadeInOnly) return;

        _current.Stop();

        AudioSource old = _current;
        _current = _next;
        _next = old;
    }

    private AudioSource CreateSource(string sourceName)
    {
        GameObject child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.priority = 0;

        // The pause sets AudioListener.pause. Music ignores it and keeps playing in the pause menu.
        source.ignoreListenerPause = true;

        return source;
    }
}