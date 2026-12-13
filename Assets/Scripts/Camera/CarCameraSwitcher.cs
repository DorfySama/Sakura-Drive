using Unity.Cinemachine;
using UnityEngine;

// Switches between car cameras with SwitchCamera (C).
// Element 0 in the list is the main chase camera (the one driven by CarCameraFollow).
// Add more CinemachineCameras for other views (hood, bumper, far chase) and the key will cycle through them.
public class CarCameraSwitcher : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CarInputHandler _inputHandler;
    [SerializeField] private CinemachineCamera[] _cameras;

    [Header("Priority")]
    [Tooltip("Priority of the active camera. Must be higher than any other camera in the scene.")]
    [SerializeField] private int _activePriority = 20;
    [SerializeField] private int _inactivePriority = 0;

    private int _currentIndex;

    public int CurrentIndex => _currentIndex;
    public bool IsMainCamera => _currentIndex == 0;

    private void OnEnable()
    {
        if (_inputHandler != null) _inputHandler.SwitchCameraPressed += Next;
    }

    private void OnDisable()
    {
        if (_inputHandler != null) _inputHandler.SwitchCameraPressed -= Next;
    }

    private void Start()
    {
        if (_inputHandler == null || _cameras == null || _cameras.Length == 0)
        {
            Debug.LogError("CarCameraSwitcher: assign CarInputHandler and at least one CinemachineCamera.", this);
            enabled = false;
            return;
        }

        Apply();
    }

    public void Next()
    {
        if (_cameras.Length < 2) return;

        _currentIndex = (_currentIndex + 1) % _cameras.Length;
        Apply();
    }

    private void Apply()
    {
        for (int i = 0; i < _cameras.Length; i++)
        {
            if (_cameras[i] != null) _cameras[i].Priority = i == _currentIndex ? _activePriority : _inactivePriority;
        }
    }
}