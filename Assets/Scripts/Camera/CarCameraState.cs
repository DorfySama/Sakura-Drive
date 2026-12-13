using UnityEngine;

// Reads the car physics for the camera: speed, forward speed, reversing, drift angle and nitro.
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Rigidbody))]
public class CarCameraState : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CarNitro _carNitro;

    [Header("Movement Settings")]
    [SerializeField] private float _movingThreshold = 1f;
    [SerializeField] private float _minimumDriftSpeed = 10f;

    [Header("Drift Settings")]
    [SerializeField] private float _minimumDriftAngle = 8f;

    private Rigidbody _rigidbody;
    private Vector3 _flatVelocity;
    private Vector3 _flatForward;

    public float Speed { get; private set; }
    public float ForwardSpeed { get; private set; }
    public bool IsMoving { get; private set; }
    public bool IsReversing { get; private set; }
    public float DriftAngle { get; private set; }
    public bool IsDrifting { get; private set; }
    public bool IsNitroActive => _carNitro != null && _carNitro.IsActive;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();

        if (_carNitro == null) _carNitro = GetComponent<CarNitro>();
    }

    private void FixedUpdate()
    {
        UpdateMovementState();
        UpdateDriftState();
    }

    private void UpdateMovementState()
    {
        _flatVelocity = Vector3.ProjectOnPlane(_rigidbody.linearVelocity, Vector3.up);
        _flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        Speed = _flatVelocity.magnitude * 3.6f;
        ForwardSpeed = Vector3.Dot(_flatVelocity, _flatForward) * 3.6f;

        IsMoving = Speed >= _movingThreshold;
        IsReversing = ForwardSpeed < -_movingThreshold;
    }

    private void UpdateDriftState()
    {
        if (Speed < _minimumDriftSpeed || ForwardSpeed <= 0f)
        {
            DriftAngle = 0f;
            IsDrifting = false;
            return;
        }

        DriftAngle = Vector3.SignedAngle(_flatForward, _flatVelocity.normalized, Vector3.up);
        IsDrifting = Mathf.Abs(DriftAngle) >= _minimumDriftAngle;
    }
}
