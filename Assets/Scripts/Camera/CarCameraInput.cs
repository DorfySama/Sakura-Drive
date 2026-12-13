using UnityEngine;

// Camera input: free look (right mouse button), mouse movement and wheel zoom.
// It does not create its own InputSystem_Actions. Everything comes from CarInputHandler.
public class CarCameraInput : MonoBehaviour
{
    [Tooltip("The CarInputHandler on the car. If empty, it is found automatically.")]
    [SerializeField] private CarInputHandler _inputHandler;

    private bool _isGameplayActive;

    public bool IsLooking { get; private set; }
    public Vector2 LookInput { get; private set; }

    // Mouse wheel: 1 = wheel up (zoom in), -1 = wheel down (zoom out), 0 = no scroll this frame.
    public float ZoomInput { get; private set; }

    private void Awake()
    {
        if (_inputHandler == null) _inputHandler = FindFirstObjectByType<CarInputHandler>();

        if (_inputHandler == null)
        {
            Debug.LogError("CarCameraInput: assign CarInputHandler.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (!_isGameplayActive)
        {
            ClearInput();
            return;
        }

        IsLooking = _inputHandler.FreeLookInput;
        LookInput = IsLooking ? new Vector2(_inputHandler.LookX, _inputHandler.LookY) : Vector2.zero;

        // Only the wheel direction matters, because one click has a different size on different systems.
        float scroll = _inputHandler.Zoom;
        ZoomInput = Mathf.Abs(scroll) > 0.01f ? Mathf.Sign(scroll) : 0f;
    }

    // true = playing (cursor hidden and locked), false = pause or menu (cursor free).
    public void SetGameplayActive(bool active)
    {
        _isGameplayActive = active;

        Cursor.visible = !active;
        Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;

        ClearInput();
    }

    private void ClearInput()
    {
        IsLooking = false;
        LookInput = Vector2.zero;
        ZoomInput = 0f;
    }
}
