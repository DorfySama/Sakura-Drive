using System.Collections.Generic;
using UnityEngine;

// Reset (R): moves the car back to a safe place on the road from a few seconds ago.
// While you drive, it saves safe spots (all wheels on the ground, car upright and moving).
// Press R again quickly and it goes even further back.
// If no safe spot is saved yet, the car goes back to where the game started.
[RequireComponent(typeof(Rigidbody))]
public class CarReset : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CarInputHandler _inputHandler;

    [Header("Safe Spots")]
    [Tooltip("How often a safe spot is saved, in seconds.")]
    [SerializeField] private float _saveInterval = 0.5f;

    [Tooltip("How many seconds back the reset goes. Bigger = farther from the place where you got stuck.")]
    [SerializeField] private float _rewindTime = 2f;

    [Tooltip("The car must move faster than this (km/h) for a spot to be saved. A stuck car is not moving, so stuck places are never saved.")]
    [SerializeField] private float _minSaveSpeed = 5f;

    [Tooltip("Max tilt in degrees for a spot to count as safe.")]
    [SerializeField] private float _maxSafeTilt = 15f;

    [Tooltip("A spot is safe only above these layers. Leave Everything, or pick only your Road layer.")]
    [SerializeField] private LayerMask _safeGroundLayers = ~0;

    [Header("Reset")]
    [Tooltip("How high above the saved spot the car appears, in meters.")]
    [SerializeField] private float _spawnLift = 0.5f;

    [Tooltip("Presses within this time (seconds) count as 'again', and the car goes even further back.")]
    [SerializeField] private float _repeatWindow = 4f;

    [Tooltip("Minimum time between two resets, in seconds.")]
    [SerializeField] private float _cooldown = 0.5f;

    private struct SafeSpot
    {
        public Vector3 Position;
        public float Yaw;
        public float Time;
    }

    private const int MaxSpots = 60;

    private readonly List<SafeSpot> _spots = new List<SafeSpot>();
    private Rigidbody _rigidbody;
    private WheelCollider[] _wheels;
    private SafeSpot _startSpot;
    private float _saveTimer;
    private float _lastResetTime = -999f;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        _wheels = GetComponentsInChildren<WheelCollider>();
        _startSpot = new SafeSpot { Position = transform.position, Yaw = transform.eulerAngles.y, Time = 0f };

        if (_inputHandler == null)
        {
            Debug.LogError("CarReset: assign CarInputHandler.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (_inputHandler != null) _inputHandler.ResetPressed += ResetCar;
    }

    private void OnDisable()
    {
        if (_inputHandler != null) _inputHandler.ResetPressed -= ResetCar;
    }

    private void FixedUpdate()
    {
        _saveTimer += Time.fixedDeltaTime;
        if (_saveTimer < _saveInterval) return;

        _saveTimer = 0f;

        if (!IsSafeNow()) return;

        _spots.Add(new SafeSpot { Position = transform.position, Yaw = transform.eulerAngles.y, Time = Time.time });

        if (_spots.Count > MaxSpots) _spots.RemoveAt(0);
    }

    private bool IsSafeNow()
    {
        if (_rigidbody.linearVelocity.magnitude * 3.6f < _minSaveSpeed) return false;
        if (Vector3.Angle(transform.up, Vector3.up) > _maxSafeTilt) return false;

        foreach (WheelCollider wheel in _wheels)
        {
            if (!wheel.isGrounded) return false;
        }

        // Ground check: there must be road (or allowed ground) right under the car.
        return Physics.Raycast(transform.position + Vector3.up, Vector3.down, 3f, _safeGroundLayers, QueryTriggerInteraction.Ignore);
    }

    public void ResetCar()
    {
        if (Time.time - _lastResetTime < _cooldown) return;

        bool isRepeat = Time.time - _lastResetTime < _repeatWindow;
        _lastResetTime = Time.time;

        SafeSpot spot = PickSpot(isRepeat);
        MoveCarTo(spot);
    }

    // First press: the newest spot that is at least _rewindTime old.
    // Repeat press: the spot before the one used last time.
    private SafeSpot PickSpot(bool isRepeat)
    {
        if (_spots.Count == 0) return _startSpot;

        int index = _spots.Count - 1;

        if (!isRepeat)
        {
            float limit = Time.time - _rewindTime;
            while (index > 0 && _spots[index].Time > limit) index--;
        }

        SafeSpot chosen = _spots[index];

        // Forget this spot and everything after it, so the next quick press goes further back.
        _spots.RemoveRange(index, _spots.Count - index);

        return chosen;
    }

    private void MoveCarTo(SafeSpot spot)
    {
        Vector3 position = spot.Position + Vector3.up * _spawnLift;
        Quaternion rotation = Quaternion.Euler(0f, spot.Yaw, 0f);

        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;

        transform.SetPositionAndRotation(position, rotation);
        _rigidbody.position = position;
        _rigidbody.rotation = rotation;

        Physics.SyncTransforms();
    }
}