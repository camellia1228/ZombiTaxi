using UnityEngine;
using UnityEngine.InputSystem;

// Chase camera. Only the yaw is smoothed, so the taxi swings across the frame while drifting.
// Holding the right mouse button orbits around the taxi; releasing it eases back behind.
public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 8.5f;
    public float height = 3.6f;
    public float lookHeight = 1.2f;
    public float yawSmoothing = 4f;

    [Header("Mouse Look")]
    public float orbitSensitivity = 0.2f;
    public float minOrbitPitch = -20f;
    public float maxOrbitPitch = 50f;
    public float returnSpeed = 6f;

    float yaw;
    float orbitYaw;
    float orbitPitch;
    bool orbiting;

    void Start()
    {
        if (target != null)
            yaw = target.eulerAngles.y;
    }

    void LateUpdate()
    {
        if (target == null)
            return;

        float blend = 1f - Mathf.Exp(-yawSmoothing * Time.deltaTime);
        yaw = Mathf.LerpAngle(yaw, target.eulerAngles.y, blend);

        UpdateOrbit();

        Vector3 offset = Quaternion.Euler(orbitPitch, yaw + orbitYaw, 0f) * new Vector3(0f, height, -distance);
        transform.position = target.position + offset;
        transform.LookAt(target.position + Vector3.up * lookHeight);
    }

    void UpdateOrbit()
    {
        var mouse = Mouse.current;
        bool held = mouse != null && mouse.rightButton.isPressed;
        SetOrbiting(held);

        if (held)
        {
            Vector2 delta = mouse.delta.ReadValue();
            orbitYaw += delta.x * orbitSensitivity;
            orbitPitch = Mathf.Clamp(orbitPitch - delta.y * orbitSensitivity, minOrbitPitch, maxOrbitPitch);
            return;
        }

        float back = 1f - Mathf.Exp(-returnSpeed * Time.deltaTime);
        orbitYaw = Mathf.LerpAngle(orbitYaw, 0f, back);
        orbitPitch = Mathf.Lerp(orbitPitch, 0f, back);
    }

    void SetOrbiting(bool value)
    {
        if (value == orbiting)
            return;

        orbiting = value;
        Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !value;
    }

    void OnDisable()
    {
        SetOrbiting(false);
    }
}
