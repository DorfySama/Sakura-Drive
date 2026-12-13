using System;
using UnityEngine;

// The only owner of player input in the game.
// Other scripts read values from here or subscribe to its events.
[DefaultExecutionOrder(-200)]
public class CarInputHandler : MonoBehaviour
{
    private InputSystem_Actions _inputActions;

    // Car (map "Car")
    public float SteeringInput => _inputActions.Car.Steering.ReadValue<Vector2>().x;
    public float GasInput => _inputActions.Car.Gas.ReadValue<float>();
    public float ReverseInput => _inputActions.Car.Reverse.ReadValue<float>();
    public bool BrakeInput => _inputActions.Car.Brake.IsPressed();
    public bool HandbrakeInput => _inputActions.Car.Handbrake.IsPressed();
    public bool NitroInput => _inputActions.Car.Nitro.IsPressed();

    // Camera (map "Camera")
    public float LookX => _inputActions.Camera.LookX.ReadValue<float>();
    public float LookY => _inputActions.Camera.LookY.ReadValue<float>();
    public float Zoom => _inputActions.Camera.Zoom.ReadValue<float>();
    public bool FreeLookInput => _inputActions.Camera.FreeLook.IsPressed();

    // One-time presses
    public event Action ResetPressed;        // Car / Reset (R)
    public event Action HeadlightsPressed;   // Car / Headlights (L)
    public event Action SwitchCameraPressed; // Camera / SwitchCamera (C)
    public event Action PausePressed;        // UI / Pause (Esc)
    public event Action HideHintsPressed;    // UI / HideHints (H)

    private void Awake()
    {
        _inputActions = new InputSystem_Actions();

        _inputActions.Car.Reset.performed += _ => ResetPressed?.Invoke();
        _inputActions.Car.Headlights.performed += _ => HeadlightsPressed?.Invoke();
        _inputActions.Camera.SwitchCamera.performed += _ => SwitchCameraPressed?.Invoke();
        _inputActions.UI.Pause.performed += _ => PausePressed?.Invoke();
        _inputActions.UI.HideHints.performed += _ => HideHintsPressed?.Invoke();
    }

    private void OnEnable()
    {
        _inputActions.Enable();
    }

    private void OnDisable()
    {
        _inputActions?.Disable();
    }

    private void OnDestroy()
    {
        _inputActions?.Dispose();
    }

    // Pause turns off the Car and Camera maps. The UI map (pause, hints) always stays on.
    public void SetGameplayInputEnabled(bool enabled)
    {
        if (enabled)
        {
            _inputActions.Car.Enable();
            _inputActions.Camera.Enable();
        }
        else
        {
            _inputActions.Car.Disable();
            _inputActions.Camera.Disable();
        }
    }
}
