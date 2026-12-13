using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Changes the time of day from the settings window (SKY: SUNSET, DAY, MORNING, NIGHT, STARS).
// Each preset sets the HDRI sky, sun (or moon) light, fog and exposure together,
// so night is really dark and day is really bright. Put it on the "Sky and Fog Volume" object.
// The preset order must match GameSettings.SkyNames.
[RequireComponent(typeof(Volume))]
public class SkyController : MonoBehaviour
{
    [Serializable]
    public class SkyPreset
    {
        [Tooltip("Only for you, to know which preset this is. The name in the settings comes from GameSettings.")]
        public string name = "Preset";

        [Header("Sky")]
        public Cubemap hdri;
        [Tooltip("Sky brightness (HDRI Sky > Desired Lux Value).")]
        public float skyLux = 30000f;
        [Tooltip("Turns the sky picture around, in degrees.")]
        [Range(0f, 360f)] public float skyRotation = 0f;

        [Header("Sun or Moon")]
        [Tooltip("Directional light brightness in lux. Day: 60000-100000. Night (moon): 0.5-5.")]
        public float sunLux = 60000f;
        [Tooltip("Light color. 3000 = orange sunset, 6500 = white day, 9000+ = cold blue moon.")]
        public float sunTemperature = 3500f;
        [Tooltip("X = height of the sun above the horizon (degrees), Y = direction around the island (degrees).")]
        public Vector2 sunAngles = new Vector2(10f, -60f);

        [Header("Fog")]
        public Color fogAlbedo = new Color(1f, 0.9f, 0.93f);
        [Tooltip("Fog Attenuation Distance. Smaller = thicker fog.")]
        public float fogDistance = 250f;

        [Header("Exposure")]
        [Tooltip("Minus = darker picture. Use about -1 to -2 at night, so the auto exposure does not make night look like day.")]
        public float exposureCompensation = 0f;

        [Header("Night")]
        [Tooltip("ON = turn on the objects in 'Night Objects' (street lamps, lantern lights).")]
        public bool nightLightsOn = false;
    }

    [Serializable]
    public class NightGlow
    {
        [Tooltip("The lamp mesh that should glow at night (for example the workshop lamp or the lantern windows).")]
        public Renderer renderer;

        [Tooltip("Which material on this mesh is the glowing one (0 = first).")]
        public int materialIndex = 0;

        public Color color = new Color(1f, 0.75f, 0.45f);

        [Tooltip("Glow brightness at night. HDRP needs big numbers, try 500-5000.")]
        public float intensity = 2000f;

        [HideInInspector] public Material material;
    }

    private static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");

    [Header("References")]
    [Tooltip("The Sun directional light.")]
    [SerializeField] private Light _sun;

    [Tooltip("Lamps, lantern lights, glowing windows. They are turned on only in presets with 'Night Lights On'.")]
    [SerializeField] private GameObject[] _nightObjects;

    [Tooltip("Lamp meshes that glow only at night. Their material needs Emission on (Emissive Color not black).")]
    [SerializeField] private NightGlow[] _nightGlows;

    [Header("Presets (same order as in the settings: SUNSET, DAY, MORNING, NIGHT, STARS)")]
    [SerializeField]
    private SkyPreset[] _presets =
    {
        new SkyPreset { name = "Sunset", skyLux = 30000f, sunLux = 60000f, sunTemperature = 3500f, sunAngles = new Vector2(8f, -60f), fogAlbedo = new Color(1f, 0.9f, 0.93f), fogDistance = 250f },
        new SkyPreset { name = "Day", skyLux = 40000f, sunLux = 100000f, sunTemperature = 6000f, sunAngles = new Vector2(50f, 30f), fogAlbedo = new Color(0.9f, 0.95f, 1f), fogDistance = 400f },
        new SkyPreset { name = "Morning", skyLux = 25000f, sunLux = 50000f, sunTemperature = 4500f, sunAngles = new Vector2(15f, 120f), fogAlbedo = new Color(1f, 0.92f, 0.85f), fogDistance = 200f },
        new SkyPreset { name = "Night", skyLux = 400f, sunLux = 3f, sunTemperature = 8500f, sunAngles = new Vector2(35f, 200f), fogAlbedo = new Color(0.55f, 0.6f, 0.75f), fogDistance = 300f, exposureCompensation = 0f, nightLightsOn = true },
        new SkyPreset { name = "Stars", skyLux = 200f, sunLux = 1f, sunTemperature = 9500f, sunAngles = new Vector2(50f, 160f), fogAlbedo = new Color(0.45f, 0.5f, 0.7f), fogDistance = 400f, exposureCompensation = -0.5f, nightLightsOn = true }
    };

    // True while a night preset is active. CarLights turns the headlights on by itself at night.
    public static bool IsNight { get; private set; }

    // Fired only when night starts or ends (not on every sky change), so the player's own L choice is kept.
    public static event Action<bool> NightChanged;

    private HDRISky _hdriSky;
    private Fog _fog;
    private Exposure _exposure;
    private int _appliedIndex = -1;

    private void Awake()
    {
        // volume.profile makes a copy for play mode, so the profile asset itself is never changed.
        VolumeProfile profile = GetComponent<Volume>().profile;

        profile.TryGet(out _hdriSky);
        profile.TryGet(out _fog);
        profile.TryGet(out _exposure);

        // renderer.materials makes copies, so the material asset itself is not changed.
        foreach (NightGlow glow in _nightGlows)
        {
            if (glow.renderer == null) continue;

            Material[] materials = glow.renderer.materials;
            if (glow.materialIndex < materials.Length) glow.material = materials[glow.materialIndex];
        }

        if (_hdriSky == null) Debug.LogError("SkyController: the volume profile has no HDRI Sky override.", this);
        if (_sun == null) Debug.LogError("SkyController: assign the Sun light.", this);
        if (_presets.Length != GameSettings.SkyNames.Length) Debug.LogWarning($"SkyController: {_presets.Length} presets, but the settings have {GameSettings.SkyNames.Length} sky names.", this);
    }

    private void OnEnable()
    {
        GameSettings.Changed += OnSettingsChanged;
        Apply(GameSettings.SkyIndex);
    }

    private void OnDisable()
    {
        GameSettings.Changed -= OnSettingsChanged;
    }

    // Live tuning: change a preset in the Inspector during Play and see it at once.
    // Play mode changes are lost on exit: right-click the component > Copy Component, then after Play > Paste Component Values.
    private void OnValidate()
    {
        if (Application.isPlaying && _appliedIndex >= 0 && _hdriSky != null) Apply(_appliedIndex);
    }

    private void OnSettingsChanged()
    {
        // Settings fire Changed for every slider move, so apply only when the sky really changed.
        if (GameSettings.SkyIndex != _appliedIndex) Apply(GameSettings.SkyIndex);
    }

    private void Apply(int index)
    {
        if (_presets.Length == 0) return;

        index = Mathf.Clamp(index, 0, _presets.Length - 1);
        SkyPreset preset = _presets[index];
        _appliedIndex = index;

        if (_hdriSky != null)
        {
            if (preset.hdri != null) SetParameter(_hdriSky.hdriSky, preset.hdri);
            SetParameter(_hdriSky.desiredLuxValue, preset.skyLux);
            SetParameter(_hdriSky.rotation, preset.skyRotation);
        }

        if (_fog != null)
        {
            SetParameter(_fog.albedo, preset.fogAlbedo);
            SetParameter(_fog.meanFreePath, preset.fogDistance);
        }

        if (_exposure != null) SetParameter(_exposure.compensation, preset.exposureCompensation);

        if (_sun != null)
        {
            _sun.lightUnit = LightUnit.Lux;
            _sun.intensity = preset.sunLux;
            _sun.useColorTemperature = true;
            _sun.colorTemperature = preset.sunTemperature;
            _sun.transform.rotation = Quaternion.Euler(preset.sunAngles.x, preset.sunAngles.y, 0f);
        }

        foreach (GameObject nightObject in _nightObjects)
        {
            if (nightObject != null) nightObject.SetActive(preset.nightLightsOn);
        }

        foreach (NightGlow glow in _nightGlows)
        {
            if (glow.material != null) glow.material.SetColor(EmissiveColorId, preset.nightLightsOn ? glow.color * glow.intensity : Color.black);
        }

        if (preset.nightLightsOn == IsNight) return;

        IsNight = preset.nightLightsOn;
        NightChanged?.Invoke(IsNight);
    }

    private static void SetParameter<T>(VolumeParameter<T> parameter, T value)
    {
        parameter.overrideState = true;
        parameter.value = value;
    }
}