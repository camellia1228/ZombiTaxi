using UnityEngine;
using UnityEngine.InputSystem;

// Arcade taxi. Velocity is split into forward and sideways parts each physics step,
// and drifting works by lowering how fast the sideways part is removed.
[RequireComponent(typeof(Rigidbody))]
public class TaxiController : MonoBehaviour
{
    [Header("Engine")]
    public float acceleration = 7f;
    public float brakeForce = 28f;
    public float handbrakeForce = 14f;
    public float reverseAcceleration = 9f;
    public float coastDrag = 2f;
    public float maxSpeed = 30f;
    public float maxReverseSpeed = 10f;

    [Header("Steering")]
    public float turnRate = 105f;
    public float driftTurnRate = 180f;
    public float fullSteerSpeed = 7f;
    [Range(0f, 1f)] public float topSpeedSteering = 0.65f;

    [Header("Grip")]
    public float grip = 5f;
    public float driftGrip = 0.6f;
    public float gripRecovery = 3f;
    [Range(0f, 1f)] public float slideSpeedKept = 0.75f;
    public float driftMinSlip = 2.5f;

    public float ForwardSpeed { get; private set; }
    public float SlipSpeed { get; private set; }
    public bool IsDrifting => Mathf.Abs(SlipSpeed) > driftMinSlip;

    Rigidbody body;
    Vector3 spawnPosition;
    Quaternion spawnRotation;
    float currentGrip;
    float throttleInput;
    float steerInput;
    bool handbrakeInput;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        currentGrip = grip;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        throttleInput = Axis(keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed,
            keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed);
        steerInput = Axis(keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed,
            keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed);
        handbrakeInput = keyboard.spaceKey.isPressed;

        if (keyboard.rKey.wasPressedThisFrame)
            ResetTaxi();
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 velocity = body.linearVelocity;
        float forwardSpeed = Vector3.Dot(velocity, transform.forward);
        float slipSpeed = Vector3.Dot(velocity, transform.right);

        forwardSpeed = ApplyThrottle(forwardSpeed, dt);

        float targetGrip = handbrakeInput ? driftGrip : grip;
        currentGrip = Mathf.MoveTowards(currentGrip, targetGrip, gripRecovery * dt);

        // Removed sideways speed partly becomes forward speed, so corners don't kill momentum.
        float keptSlip = slipSpeed * Mathf.Exp(-currentGrip * dt);
        float removedSlip = Mathf.Abs(slipSpeed - keptSlip);
        if (!handbrakeInput)
            forwardSpeed += Mathf.Sign(forwardSpeed) * removedSlip * slideSpeedKept;
        forwardSpeed = Mathf.Clamp(forwardSpeed, -maxReverseSpeed, maxSpeed);

        // Grip alone fades slowly near a stop, so braking also bleeds off the slide.
        // It stays weak at speed to leave drifts intact.
        if (handbrakeInput || throttleInput < 0f)
        {
            float slowFactor = 1f - Mathf.Abs(forwardSpeed) / maxSpeed;
            keptSlip = Mathf.MoveTowards(keptSlip, 0f, handbrakeForce * slowFactor * dt);
        }

        ForwardSpeed = forwardSpeed;
        SlipSpeed = keptSlip;

        body.linearVelocity = transform.forward * forwardSpeed
            + transform.right * keptSlip
            + Vector3.up * velocity.y;

        body.angularVelocity = Vector3.up * (TurnRate(forwardSpeed) * Mathf.Deg2Rad);
    }

    float ApplyThrottle(float forwardSpeed, float dt)
    {
        // The handbrake cuts the engine, so holding W can't cancel it out.
        if (handbrakeInput)
            return Mathf.MoveTowards(forwardSpeed, 0f, handbrakeForce * dt);

        if (throttleInput > 0f)
        {
            float rate = forwardSpeed < 0f ? brakeForce : acceleration;
            return Mathf.MoveTowards(forwardSpeed, maxSpeed, rate * dt);
        }

        if (throttleInput < 0f)
        {
            float rate = forwardSpeed > 0f ? brakeForce : reverseAcceleration;
            return Mathf.MoveTowards(forwardSpeed, -maxReverseSpeed, rate * dt);
        }

        return Mathf.MoveTowards(forwardSpeed, 0f, coastDrag * dt);
    }

    float TurnRate(float forwardSpeed)
    {
        float speed = Mathf.Abs(forwardSpeed);
        float lowSpeedFactor = Mathf.Clamp01(speed / fullSteerSpeed);
        float highSpeedFactor = Mathf.Lerp(1f, topSpeedSteering, speed / maxSpeed);
        float rate = handbrakeInput ? driftTurnRate : turnRate;

        // Reversing steers the other way, like a real car.
        return steerInput * rate * lowSpeedFactor * highSpeedFactor * Mathf.Sign(forwardSpeed);
    }

    void ResetTaxi()
    {
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = spawnPosition;
        body.rotation = spawnRotation;
        currentGrip = grip;
    }

    static float Axis(bool positive, bool negative)
    {
        return (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }

    void OnGUI()
    {
        int kmh = Mathf.RoundToInt(Mathf.Abs(ForwardSpeed) * 3.6f);
        GUI.Label(new Rect(16, 16, 240, 24), $"{kmh} km/h{(IsDrifting ? "   DRIFT" : "")}");
    }
}
