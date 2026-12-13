using System.Collections;
using UnityEngine;

// Car sounds: engine, tire screech, turbo blow-off, nitro and crashes.
// Volume comes from GameSettings.SoundVolume (the SOUND slider). Put it on Car_Root.
[RequireComponent(typeof(Rigidbody))]
public class CarAudio : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CarInputHandler _inputHandler;
    [SerializeField] private CarEngine _carEngine;
    [SerializeField] private CarNitro _carNitro;
    [SerializeField] private WheelCollider _rearLeftWheel;
    [SerializeField] private WheelCollider _rearRightWheel;

    [Header("Clips")]
    [Tooltip("A looping engine sound with steady revs.")]
    [SerializeField] private AudioClip _engineLoop;
    [Tooltip("A looping tire screech. A short loop of 1-2 seconds is fine.")]
    [SerializeField] private AudioClip _tireLoop;
    [Tooltip("Turbo blow-off (pssh). Plays when you let go of the gas at high revs and on gear shifts.")]
    [SerializeField] private AudioClip _blowOff;
    [Tooltip("Crash sound. Only the start is played (see Crash Max Length).")]
    [SerializeField] private AudioClip _crash;
    [Tooltip("Optional. Short whoosh when the nitro turns on.")]
    [SerializeField] private AudioClip _nitroStart;
    [Tooltip("Optional. Looping hiss or flame roar while the nitro is on.")]
    [SerializeField] private AudioClip _nitroLoop;
    [Tooltip("Optional. ONE nitro sound with a start, a middle and an end. If set, Nitro Start and Nitro Loop are not used.")]
    [SerializeField] private AudioClip _nitroFull;

    [Header("Engine")]
    [SerializeField] private float _engineVolume = 0.6f;
    [Tooltip("Pitch at 0 RPM and at max RPM. 1 = the original recording.")]
    [SerializeField] private float _minPitch = 0.7f;
    [SerializeField] private float _maxPitch = 2.0f;
    [Tooltip("Extra volume while the gas is pressed (0..1).")]
    [SerializeField] private float _throttleVolumeBoost = 0.3f;
    [Tooltip("Same gears as in HUDController, so the sound and the needle match.")]
    [SerializeField] private float[] _gearTopSpeeds = { 40f, 70f, 100f, 135f, 180f, 250f };
    [SerializeField] private float _maxRpm = 9000f;
    [SerializeField] private float _pitchSmooth = 6f;

    [Header("Tires")]
    [SerializeField] private float _tireVolume = 0.5f;
    [Tooltip("Sideways slip where the screech starts and where it is loudest.")]
    [SerializeField] private float _slipStart = 0.25f;
    [SerializeField] private float _slipFull = 0.8f;

    [Header("Blow-off")]
    [Tooltip("Can be above 1 to make a quiet recording louder.")]
    [SerializeField, Range(0f, 3f)] private float _blowOffVolume = 1.5f;
    [Tooltip("Blow-off plays only above these revs.")]
    [SerializeField] private float _blowOffMinRpm = 3500f;
    [SerializeField] private float _blowOffCooldown = 0.6f;
    [Tooltip("Engine volume while the blow-off plays (0..1), so the pssh is clearly heard.")]
    [SerializeField, Range(0f, 1f)] private float _engineDuck = 0.35f;
    [Tooltip("How long the engine stays quieter, in seconds.")]
    [SerializeField] private float _engineDuckTime = 0.45f;

    [Header("Nitro")]
    [SerializeField, Range(0f, 3f)] private float _nitroStartVolume = 1.2f;
    [SerializeField, Range(0f, 2f)] private float _nitroLoopVolume = 0.7f;
    [Tooltip("Nitro Full: second where playback starts. Skips a slow build-up at the beginning of the recording.")]
    [SerializeField] private float _nitroStartOffset = 0f;
    [Tooltip("Nitro Full: second where the middle part starts (the part that repeats while Shift is held).")]
    [SerializeField] private float _nitroMiddleStart = 0.5f;
    [Tooltip("Nitro Full: second where the middle part ends and the ending starts.")]
    [SerializeField] private float _nitroMiddleEnd = 2f;
    [SerializeField, Range(0f, 2f)] private float _nitroFullVolume = 0.5f;
    [Tooltip("Extra engine pitch while the nitro is on.")]
    [SerializeField] private float _nitroPitchBoost = 0.15f;
    [Tooltip("Extra engine volume while the nitro is on (0..1).")]
    [SerializeField] private float _nitroVolumeBoost = 0.25f;

    [Header("Crash")]
    [SerializeField] private float _crashVolume = 0.8f;
    [Tooltip("Hits slower than this (m/s, straight into the wall) make no sound.")]
    [SerializeField] private float _crashMinSpeed = 3f;
    [Tooltip("Hit speed for full volume (m/s).")]
    [SerializeField] private float _crashFullSpeed = 15f;
    [Tooltip("Only this many seconds of the crash clip are played, then it fades out.")]
    [SerializeField] private float _crashMaxLength = 0.8f;
    [SerializeField] private float _crashCooldown = 0.4f;

    private Rigidbody _rigidbody;
    private AudioSource _engineSource;
    private AudioSource _tireSource;
    private AudioSource _oneShotSource;
    private AudioSource _crashSource;
    private AudioSource _nitroSource;
    private AudioSource _nitroFullSource;

    private float _rpm;
    private int _gear = 1;
    private bool _wasOnGas;
    private float _lastBlowOffTime = -999f;
    private float _lastCrashTime = -999f;
    private Coroutine _crashFade;
    private float _duckUntil;
    private float _duck = 1f;
    private float _nitroBlend;
    private bool _wasNitroActive;

    private float Volume => GameSettings.SoundVolume;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();

        if (_inputHandler == null || _carEngine == null) Debug.LogError("CarAudio: assign CarInputHandler and CarEngine.", this);

        _engineSource = CreateSource("Engine", _engineLoop, true);
        _tireSource = CreateSource("Tires", _tireLoop, true);
        _oneShotSource = CreateSource("OneShots", null, false);
        _crashSource = CreateSource("Crash", null, false);
        _nitroSource = CreateSource("NitroLoop", _nitroLoop, true);
        _nitroFullSource = CreateSource("NitroFull", _nitroFull, false);

        if (_carNitro == null) _carNitro = GetComponent<CarNitro>();
    }

    private void Start()
    {
        if (_engineLoop != null) _engineSource.Play();

        if (_nitroLoop != null)
        {
            _nitroSource.volume = 0f;
            _nitroSource.Play();
        }

        if (_tireLoop == null) return;

        _tireSource.volume = 0f;
        _tireSource.Play();
    }

    private void Update()
    {
        if (_inputHandler == null || _carEngine == null) return;

        UpdateNitro();
        UpdateEngine();
        UpdateTires();
        UpdateBlowOff();
    }

    // ---------- Engine ----------

    private void UpdateEngine()
    {
        float speed = _carEngine.CurrentSpeed;
        int gear = GetGear(speed);

        // Gear up while on the gas: a short blow-off like a real turbo car.
        if (gear > _gear && _inputHandler.GasInput > 0.5f) PlayBlowOff(0.7f);
        _gear = gear;

        float targetRpm = speed < 0.5f ? 900f : GetRpm(speed, gear);

        // Pressing gas while standing still revs the engine.
        if (speed < 5f && _inputHandler.GasInput > 0.1f) targetRpm = Mathf.Max(targetRpm, 2500f + _inputHandler.GasInput * 2500f);

        _rpm = Mathf.Lerp(_rpm, targetRpm, 1f - Mathf.Exp(-_pitchSmooth * Time.deltaTime));

        float rpm01 = Mathf.Clamp01(_rpm / _maxRpm);
        float throttle = Mathf.Clamp01(Mathf.Max(_inputHandler.GasInput, _inputHandler.ReverseInput));

        // Engine gets quieter for a moment while the blow-off plays.
        float duckTarget = Time.time < _duckUntil ? _engineDuck : 1f;
        _duck = Mathf.Lerp(_duck, duckTarget, 1f - Mathf.Exp(-20f * Time.deltaTime));

        float throttleVolume = 1f - _throttleVolumeBoost + _throttleVolumeBoost * throttle;
        float nitroVolume = 1f + _nitroVolumeBoost * _nitroBlend;

        _engineSource.pitch = Mathf.Lerp(_minPitch, _maxPitch, rpm01) + _nitroPitchBoost * _nitroBlend;
        _engineSource.volume = _engineVolume * throttleVolume * nitroVolume * _duck * Volume;
    }

    private int GetGear(float speed)
    {
        for (int i = 0; i < _gearTopSpeeds.Length; i++)
        {
            if (speed < _gearTopSpeeds[i]) return i + 1;
        }

        return _gearTopSpeeds.Length;
    }

    private float GetRpm(float speed, int gear)
    {
        float gearLow = gear == 1 ? 0f : _gearTopSpeeds[gear - 2];
        float gearHigh = _gearTopSpeeds[gear - 1];
        float startRpm = gear == 1 ? 900f : 3500f;

        return Mathf.Lerp(startRpm, 7800f, Mathf.InverseLerp(gearLow, gearHigh, speed));
    }

    // ---------- Tires ----------

    private void UpdateTires()
    {
        if (_tireLoop == null) return;

        float slip = Mathf.Max(GetSideSlip(_rearLeftWheel), GetSideSlip(_rearRightWheel));
        float target = Mathf.InverseLerp(_slipStart, _slipFull, slip) * _tireVolume * Volume;

        // Fast attack, slower release, so the screech does not flicker.
        float speed = target > _tireSource.volume ? 12f : 5f;
        _tireSource.volume = Mathf.Lerp(_tireSource.volume, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        _tireSource.pitch = Mathf.Lerp(0.9f, 1.1f, Mathf.InverseLerp(_slipStart, _slipFull, slip));
    }

    private static float GetSideSlip(WheelCollider wheel)
    {
        if (wheel == null || !wheel.GetGroundHit(out WheelHit hit)) return 0f;

        return Mathf.Abs(hit.sidewaysSlip);
    }

    // ---------- Blow-off ----------

    private void UpdateBlowOff()
    {
        bool onGas = _inputHandler.GasInput > 0.5f;

        // Let go of the gas at high revs: pssh.
        if (_wasOnGas && !onGas && _rpm > _blowOffMinRpm) PlayBlowOff(1f);

        _wasOnGas = onGas;
    }

    private void PlayBlowOff(float strength)
    {
        if (_blowOff == null || Time.time - _lastBlowOffTime < _blowOffCooldown) return;

        _lastBlowOffTime = Time.time;
        _duckUntil = Time.time + _engineDuckTime * strength;
        _oneShotSource.pitch = Random.Range(0.95f, 1.05f);
        _oneShotSource.PlayOneShot(_blowOff, _blowOffVolume * strength * Volume);
    }

    // ---------- Nitro ----------

    private void UpdateNitro()
    {
        bool active = _carNitro != null && _carNitro.IsActive;

        if (_nitroFull != null)
        {
            UpdateNitroFull(active);
        }
        else if (active && !_wasNitroActive && _nitroStart != null)
        {
            // Whoosh at the moment the nitro turns on.
            _oneShotSource.PlayOneShot(_nitroStart, _nitroStartVolume * Volume);
        }

        _wasNitroActive = active;

        // Smooth 0..1 value: fast in, slower out.
        float speed = active ? 8f : 3f;
        _nitroBlend = Mathf.Lerp(_nitroBlend, active ? 1f : 0f, 1f - Mathf.Exp(-speed * Time.deltaTime));

        if (_nitroLoop != null && _nitroFull == null) _nitroSource.volume = _nitroBlend * _nitroLoopVolume * Volume;
    }

    // One clip in three parts: start once, middle repeats while Shift is held, end after letting go.
    private void UpdateNitroFull(bool active)
    {
        _nitroFullSource.volume = _nitroFullVolume * Volume;

        bool justPressed = active && !_wasNitroActive;
        bool justReleased = !active && _wasNitroActive;

        if (justPressed)
        {
            _nitroFullSource.Play();
            _nitroFullSource.time = Mathf.Clamp(_nitroStartOffset, 0f, _nitroFull.length - 0.01f);
            return;
        }

        if (!_nitroFullSource.isPlaying) return;

        // Still held: jump back from the end of the middle to its start.
        if (active && _nitroFullSource.time >= _nitroMiddleEnd) _nitroFullSource.time = _nitroMiddleStart;

        // Let go: skip the rest of the middle and play the ending.
        if (justReleased && _nitroFullSource.time < _nitroMiddleEnd) _nitroFullSource.time = Mathf.Min(_nitroMiddleEnd, _nitroFull.length - 0.01f);
    }

    // ---------- Crash ----------

    private void OnCollisionEnter(Collision collision)
    {
        if (_crash == null || Time.time - _lastCrashTime < _crashCooldown) return;

        // Only the speed straight into the surface counts, so driving along a wall or bumping the road is quiet.
        ContactPoint contact = collision.GetContact(0);
        float hitSpeed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
        if (hitSpeed < _crashMinSpeed) return;

        // Hits from below (landing on the road) are not crashes.
        if (contact.normal.y > 0.7f) return;

        _lastCrashTime = Time.time;
        float strength = Mathf.InverseLerp(_crashMinSpeed, _crashFullSpeed, hitSpeed);

        if (_crashFade != null) StopCoroutine(_crashFade);
        _crashFade = StartCoroutine(PlayCrash(Mathf.Lerp(0.3f, 1f, strength)));
    }

    private IEnumerator PlayCrash(float strength)
    {
        float volume = _crashVolume * strength * Volume;

        _crashSource.clip = _crash;
        _crashSource.pitch = Random.Range(0.92f, 1.08f);
        _crashSource.volume = volume;
        _crashSource.Play();

        yield return new WaitForSeconds(_crashMaxLength);

        // Quick fade instead of the long metal ringing at the end of the clip.
        float fade = 0.25f;

        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            _crashSource.volume = volume * (1f - t / fade);
            yield return null;
        }

        _crashSource.Stop();
    }

    // ---------- Helpers ----------

    private AudioSource CreateSource(string sourceName, AudioClip clip, bool loop)
    {
        GameObject child = new GameObject("Audio_" + sourceName);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        return source;
    }
}
