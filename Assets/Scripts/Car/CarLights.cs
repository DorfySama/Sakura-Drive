using System;
using UnityEngine;

// Car lights: headlights (white, front) and tail lights (red, back).
// L turns them on and off. Tail lights get brighter while braking.
// At night (NIGHT or STARS sky) they turn on by themselves, and L can still turn them off.
// Put it on Car_Root (the object with the Rigidbody).
[RequireComponent(typeof(Rigidbody))]
public class CarLights : MonoBehaviour
{
    [Serializable]
    public class LightGroup
    {
        [Tooltip("Spot or point lights of this group (they light up the road).")]
        public Light[] lights;

        [Tooltip("Optional. Meshes of the lamps themselves that should glow (for example the headlight glass).")]
        public Renderer[] glowRenderers;

        [Tooltip("Which material on those meshes is the lamp material (0 = first).")]
        public int materialIndex = 0;

        public Color glowColor = Color.white;

        [Tooltip("Glow brightness of the lamp material. HDRP needs big numbers, try 1000-10000.")]
        public float glowIntensity = 4000f;
    }

    private static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");

    [Header("References")]
    [SerializeField] private CarInputHandler _inputHandler;

    [Header("Lights")]
    [SerializeField] private LightGroup _headlights = new LightGroup { glowColor = Color.white, glowIntensity = 5000f };
    [SerializeField] private LightGroup _tailLights = new LightGroup { glowColor = new Color(1f, 0.05f, 0.05f), glowIntensity = 1500f };

    [Header("Brake")]
    [Tooltip("Tail lights are this many times brighter while braking.")]
    [SerializeField] private float _brakeMultiplier = 3f;

    [Tooltip("Tail lights glow a little even when the lights are off, but only while braking (like a real car).")]
    [SerializeField] private bool _brakeLightsAlwaysWork = true;

    private Rigidbody _rigidbody;
    private float[] _headlightIntensities;
    private float[] _tailIntensities;
    private Material[] _headlightMaterials;
    private Material[] _tailMaterials;

    private bool _isOn;
    private bool _wasBraking;

    public bool IsOn => _isOn;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();

        if (_inputHandler == null) Debug.LogError("CarLights: assign CarInputHandler.", this);

        _headlightIntensities = SaveIntensities(_headlights.lights);
        _tailIntensities = SaveIntensities(_tailLights.lights);
        _headlightMaterials = GetMaterials(_headlights);
        _tailMaterials = GetMaterials(_tailLights);
    }

    private void OnEnable()
    {
        if (_inputHandler != null) _inputHandler.HeadlightsPressed += Toggle;
        SkyController.NightChanged += OnNightChanged;

        SetOn(SkyController.IsNight);
    }

    private void OnDisable()
    {
        if (_inputHandler != null) _inputHandler.HeadlightsPressed -= Toggle;
        SkyController.NightChanged -= OnNightChanged;
    }

    private void Update()
    {
        bool braking = IsBraking();
        if (braking == _wasBraking) return;

        _wasBraking = braking;
        ApplyTailLights();
    }

    public void Toggle() => SetOn(!_isOn);

    public void SetOn(bool on)
    {
        _isOn = on;

        SetGroup(_headlights, _headlightIntensities, _headlightMaterials, on, 1f);
        ApplyTailLights();
    }

    private void OnNightChanged(bool isNight)
    {
        SetOn(isNight);
    }

    private void ApplyTailLights()
    {
        bool braking = _wasBraking;
        bool visible = _isOn || (braking && _brakeLightsAlwaysWork);
        float multiplier = braking ? _brakeMultiplier : 1f;

        // With the lights off, braking shows the base brightness, not the boosted one.
        if (!_isOn && braking) multiplier = 1f;

        SetGroup(_tailLights, _tailIntensities, _tailMaterials, visible, multiplier);
    }

    private bool IsBraking()
    {
        if (_inputHandler == null) return false;

        float forwardSpeed = Vector3.Dot(_rigidbody.linearVelocity, transform.forward) * 3.6f;
        bool reverseWhileMovingForward = _inputHandler.ReverseInput > 0.1f && forwardSpeed > 2f;

        return _inputHandler.BrakeInput || _inputHandler.HandbrakeInput || reverseWhileMovingForward;
    }

    private static void SetGroup(LightGroup group, float[] intensities, Material[] materials, bool on, float multiplier)
    {
        for (int i = 0; i < group.lights.Length; i++)
        {
            Light light = group.lights[i];
            if (light == null) continue;

            light.enabled = on;
            light.intensity = intensities[i] * multiplier;
        }

        Color glow = on ? group.glowColor * group.glowIntensity * multiplier : Color.black;

        foreach (Material material in materials)
        {
            if (material != null) material.SetColor(EmissiveColorId, glow);
        }
    }

    private static float[] SaveIntensities(Light[] lights)
    {
        float[] result = new float[lights.Length];

        for (int i = 0; i < lights.Length; i++) result[i] = lights[i] != null ? lights[i].intensity : 0f;

        return result;
    }

    // renderer.materials makes copies, so only this car's lamps glow and the material asset is not changed.
    private static Material[] GetMaterials(LightGroup group)
    {
        if (group.glowRenderers == null) return Array.Empty<Material>();

        Material[] result = new Material[group.glowRenderers.Length];

        for (int i = 0; i < group.glowRenderers.Length; i++)
        {
            Renderer renderer = group.glowRenderers[i];
            if (renderer == null) continue;

            Material[] materials = renderer.materials;
            if (group.materialIndex < materials.Length) result[i] = materials[group.materialIndex];
        }

        return result;
    }
}
