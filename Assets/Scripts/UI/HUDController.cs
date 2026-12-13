using UnityEngine;
using UnityEngine.UIElements;

// Sakura Drive HUD. Put it on the object with the UIDocument (HUD.uxml).
// It reads data from the car scripts: CarEngine, CarNitro, CarInputHandler, CarCameraInput.
[RequireComponent(typeof(UIDocument))]
public class HUDController : MonoBehaviour
{
    [Header("Car")]
    [SerializeField] private CarEngine _carEngine;
    [SerializeField] private CarNitro _carNitro;
    [SerializeField] private CarInputHandler _inputHandler;

    [Header("Camera")]
    [Tooltip("Used to free the mouse cursor during pause, so the buttons can be clicked.")]
    [SerializeField] private CarCameraInput _cameraInput;

    [Header("Speedometer")]
    [Tooltip("ON = show PerceivedSpeed from CarEngine instead of the real speed.")]
    [SerializeField] private bool _usePerceivedSpeed = false;
    [SerializeField] private float _maxRpm = 9000f;
    [SerializeField] private float _shiftRpm = 7800f;

    [Tooltip("Top speed of each gear in km/h (fits 180 normal and 250 with nitro).")]
    [SerializeField] private float[] _gearTopSpeeds = { 40f, 70f, 100f, 135f, 180f, 250f };

    [Tooltip("How fast the needle follows the RPM. Bigger = sharper.")]
    [SerializeField] private float _needleSmooth = 10f;

    [Header("Minimap (island corners in world space, X and Z)")]
    [SerializeField] private Vector2 _worldMin = new Vector2(-500f, -500f);
    [SerializeField] private Vector2 _worldMax = new Vector2(500f, 500f);

    [Header("Hints")]
    [SerializeField] private bool _showHintsOnStart = true;

    [Header("Scenes")]
    [Tooltip("Name of the main menu scene. It must be added in File > Build Profiles (Scene List).")]
    [SerializeField] private string _mainMenuScene = "MainMenu";

    // Needle angles: -135 = 0 RPM (bottom left), 135 = max RPM (bottom right).
    private const float NeedleMinAngle = -135f;
    private const float NeedleMaxAngle = 135f;

    // Nitro segments on the picture start at 21.5% and end at 97.5% of its width.
    private const float NitroEmptyPercent = 21.5f;
    private const float NitroFullPercent = 97.5f;

    private VisualElement _needle, _nitroRoot, _nitroFillMask, _hints, _pauseOverlay;
    private SettingsPanel _settings;
    private VisualElement _minimapMask, _minimapMap, _minimapPlayer;
    private Label _speedValue;

    private float _shownRpm;
    private bool _paused, _hintsVisible;

    public bool IsPaused => _paused;

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;

        _needle = root.Q("SpeedoNeedle");
        _speedValue = root.Q<Label>("SpeedValue");
        _nitroRoot = root.Q("Nitro");
        _nitroFillMask = root.Q("NitroFillMask");
        _hints = root.Q("HintsPanel");
        _pauseOverlay = root.Q("PauseOverlay");
        _minimapMask = root.Q("MinimapMask");
        _minimapMap = root.Q("MinimapMap");
        _minimapPlayer = root.Q("MinimapPlayer");

        _settings = new SettingsPanel(root.Q("SettingsOverlay"));
        _settings.Closed += OnSettingsClosed;

        root.Q<Button>("BtnPause").clicked += TogglePause;
        root.Q<Button>("BtnContinue").clicked += TogglePause;
        root.Q<Button>("BtnSettings").clicked += OpenSettings;
        root.Q<Button>("BtnMainMenu").clicked += GoToMainMenu;
        root.Q<Button>("BtnQuit").clicked += QuitGame;

        if (_inputHandler != null)
        {
            _inputHandler.PausePressed += OnPausePressed;
            _inputHandler.HideHintsPressed += ToggleHints;
        }

        SetHints(_showHintsOnStart);
        SetPaused(false);

        // Make sure the loading screen exists (when the game is started from this scene in the editor).
        SceneLoader.Prepare();
    }

    private void OnDisable()
    {
        _settings?.Dispose();

        if (_inputHandler != null)
        {
            _inputHandler.PausePressed -= OnPausePressed;
            _inputHandler.HideHintsPressed -= ToggleHints;
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    private void Update()
    {
        if (_carEngine == null) return;

        UpdateSpeedometer();
        UpdateNitro();
        UpdateMinimap();
    }

    // ---------- Speedometer ----------

    private void UpdateSpeedometer()
    {
        float speed = _usePerceivedSpeed ? _carEngine.PerceivedSpeed : _carEngine.CurrentSpeed;
        float rpm = _carEngine.CurrentSpeed < 0.5f ? 0f : GetFakeRpm(_carEngine.CurrentSpeed);

        // Small shake at the rev limiter, like a real car.
        if (rpm > _shiftRpm) rpm += Mathf.Sin(Time.time * 60f) * 120f;

        _shownRpm = Mathf.Lerp(_shownRpm, rpm, 1f - Mathf.Exp(-_needleSmooth * Time.deltaTime));

        float angle = Mathf.Lerp(NeedleMinAngle, NeedleMaxAngle, Mathf.Clamp01(_shownRpm / _maxRpm));
        _needle.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));

        _speedValue.text = Mathf.RoundToInt(speed).ToString();
    }

    // There is no gearbox in CarEngine, so the RPM is faked from the speed with virtual gears.
    private float GetFakeRpm(float speed)
    {
        int gear = _gearTopSpeeds.Length;

        for (int i = 0; i < _gearTopSpeeds.Length; i++)
        {
            if (speed < _gearTopSpeeds[i])
            {
                gear = i + 1;
                break;
            }
        }

        float gearLow = gear == 1 ? 0f : _gearTopSpeeds[gear - 2];
        float gearHigh = _gearTopSpeeds[gear - 1];
        // First gear starts from 0, so the needle rests exactly on 0 when the car stands still.
        float startRpm = gear == 1 ? 0f : 3500f;

        return Mathf.Lerp(startRpm, _shiftRpm, Mathf.InverseLerp(gearLow, gearHigh, speed));
    }

    // ---------- Nitro ----------

    private void UpdateNitro()
    {
        if (_carNitro == null) return;

        float width = Mathf.Lerp(NitroEmptyPercent, NitroFullPercent, _carNitro.NitroPercent);
        _nitroFillMask.style.width = Length.Percent(width);
        _nitroRoot.EnableInClassList("nitro--active", _carNitro.IsActive);
    }

    // ---------- Minimap (north is always up) ----------

    private void UpdateMinimap()
    {
        Vector3 carPosition = _carEngine.transform.position;
        float u = Mathf.InverseLerp(_worldMin.x, _worldMax.x, carPosition.x);
        float v = Mathf.InverseLerp(_worldMin.y, _worldMax.y, carPosition.z);

        float mapWidth = _minimapMap.resolvedStyle.width;
        float mapHeight = _minimapMap.resolvedStyle.height;
        float maskWidth = _minimapMask.resolvedStyle.width;
        float maskHeight = _minimapMask.resolvedStyle.height;

        // Move the map so the car is always in the middle of the round window.
        _minimapMap.style.translate = new Translate(0, 0);
        _minimapMap.style.left = maskWidth * 0.5f - u * mapWidth;
        _minimapMap.style.top = maskHeight * 0.5f - (1f - v) * mapHeight;

        // The arrow points where the car points.
        float yaw = _carEngine.transform.eulerAngles.y;
        _minimapPlayer.style.rotate = new Rotate(new Angle(yaw, AngleUnit.Degree));
    }

    // ---------- Hints ----------

    public void ToggleHints() => SetHints(!_hintsVisible);

    public void SetHints(bool visible)
    {
        _hintsVisible = visible;
        _hints.EnableInClassList("hints-panel--hidden", !visible);
    }

    // ---------- Pause ----------

    // Esc: closes settings first, then the pause window, otherwise opens the pause.
    private void OnPausePressed()
    {
        if (_settings.IsOpen)
        {
            _settings.Close();
            return;
        }

        TogglePause();
    }

    public void TogglePause() => SetPaused(!_paused);

    public void SetPaused(bool paused)
    {
        _paused = paused;
        _pauseOverlay.EnableInClassList("hidden", !paused);

        Time.timeScale = paused ? 0f : 1f;
        AudioListener.pause = paused;

        if (_inputHandler != null) _inputHandler.SetGameplayInputEnabled(!paused);
        if (_cameraInput != null) _cameraInput.SetGameplayActive(!paused);
    }

    // ---------- Pause buttons ----------

    private void OpenSettings()
    {
        _pauseOverlay.AddToClassList("hidden");
        _settings.Open();
    }

    private void OnSettingsClosed()
    {
        if (_paused) _pauseOverlay.RemoveFromClassList("hidden");
    }

    private void GoToMainMenu()
    {
        SceneLoader.Load(_mainMenuScene);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
