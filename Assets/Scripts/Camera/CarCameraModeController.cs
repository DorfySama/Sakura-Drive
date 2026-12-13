using Unity.Cinemachine;
using UnityEngine;

// Switches the car camera style from the settings window.
// Cinematic: all modules on (speed FOV, tilt, drift look, reverse look).
// Classic: a simple camera behind and above the car. Free look (right mouse) and wheel zoom still work.
// Put it on CarCameraRig, next to CarCameraFollow and the other camera modules.
[DisallowMultipleComponent]
public class CarCameraModeController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The same CinemachineCamera that CarCameraFollow uses.")]
    [SerializeField] private CinemachineCamera _cinemachineCamera;

    [Header("Classic Camera")]
    [Tooltip("Fixed field of view in Classic mode, in degrees.")]
    [SerializeField] private float _classicFov = 60f;

    // Modules that are turned off in Classic mode. CarCameraFollow skips switched-off modules.
    private CarCameraEffects _effects;
    private CarCameraLens _lens;
    private CarCameraReverseLook _reverseLook;

    private void Awake()
    {
        _effects = GetComponent<CarCameraEffects>();
        _lens = GetComponent<CarCameraLens>();
        _reverseLook = GetComponent<CarCameraReverseLook>();

        if (_cinemachineCamera == null) Debug.LogError("CarCameraModeController: assign the CinemachineCamera.", this);
    }

    private void OnEnable()
    {
        GameSettings.Changed += Apply;
        Apply();
    }

    private void OnDisable()
    {
        GameSettings.Changed -= Apply;
    }

    private void Apply()
    {
        bool cinematic = GameSettings.CurrentCameraMode == GameSettings.CameraMode.Cinematic;

        if (_effects != null) _effects.enabled = cinematic;
        if (_lens != null) _lens.enabled = cinematic;
        if (_reverseLook != null) _reverseLook.enabled = cinematic;

        if (cinematic || _cinemachineCamera == null) return;

        // The lens module is off now, so reset what it changed: field of view and side tilt.
        LensSettings lens = _cinemachineCamera.Lens;
        lens.FieldOfView = _classicFov;
        lens.Dutch = 0f;
        _cinemachineCamera.Lens = lens;
    }
}
