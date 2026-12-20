using UnityEngine;

// A blocky zombie that shambles toward the taxi. Each hit takes health in proportion to the
// taxi's speed: a hit that doesn't kill shoves it aside, a killing hit turns it into a ragdoll.
// While alive its limb colliders are off and the limbs are posed by code, so the taxi
// only touches the trigger on the root.
public class ZombieController : MonoBehaviour
{
    public Rigidbody body;
    public Rigidbody head;
    public Rigidbody leftArm;
    public Rigidbody rightArm;
    public Rigidbody leftLeg;
    public Rigidbody rightLeg;

    [Header("Shamble")]
    public float walkSpeed = 1.1f;
    public float chaseRange = 22f;
    public float turnSpeed = 90f;
    public float stepRate = 5f;

    [Header("Health")]
    public float maxHealth = 100f;
    [Tooltip("Damage per km/h of taxi speed. At 1.2, about 85 km/h kills in one hit.")]
    public float damagePerKmh = 1.2f;
    public float hitCooldown = 0.4f;

    [Header("Survived Hit")]
    public float staggerTime = 0.6f;
    [Range(0f, 1f)] public float shoveFromTaxiSpeed = 0.45f;
    public float shoveDamping = 6f;

    [Header("Killing Hit")]
    public float launchMultiplier = 0.7f;
    public float launchUpward = 1.2f;
    public float launchUpwardPerSpeed = 0.04f;
    public float launchSpin = 3f;
    [Tooltip("Gravity added on top of normal gravity while ragdolled, in g. Makes bodies drop like they weigh something.")]
    public float extraGravity = 1.2f;
    [Range(0f, 1f)] public float taxiSpeedLoss = 0.12f;
    public float ignoreTaxiTime = 0.25f;

    public bool IsDead { get; private set; }
    public float DeathTime { get; private set; }

    Rigidbody[] parts;
    Collider[] partColliders;
    Collider trigger;
    Transform target;
    float phase;
    float health;
    float lastHitTime = -1f;
    float staggerUntil;
    Vector3 shoveVelocity;

    void Awake()
    {
        parts = new[] { body, head, leftArm, rightArm, leftLeg, rightLeg };
        partColliders = body.transform.parent.GetComponentsInChildren<Collider>();
        trigger = GetComponent<Collider>();
        phase = Random.value * 10f;
        health = maxHealth;
        SetRagdoll(false);
    }

    public void SetTarget(Transform taxi)
    {
        target = taxi;
    }

    void Update()
    {
        if (IsDead)
            return;

        if (Time.time < staggerUntil)
        {
            Stagger();
            return;
        }

        bool chasing = target != null
            && (target.position - transform.position).sqrMagnitude < chaseRange * chaseRange;

        if (chasing)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                var facing = Quaternion.LookRotation(toTarget);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
            }
            transform.position += transform.forward * (walkSpeed * Time.deltaTime);
        }

        Animate(chasing ? 1f : 0.25f);
    }

    void Animate(float amount)
    {
        phase += Time.deltaTime * stepRate * amount;
        float swing = Mathf.Sin(phase) * 28f * amount;
        float sway = Mathf.Sin(phase * 0.5f) * 6f;

        leftLeg.transform.localRotation = Quaternion.Euler(swing, 0f, 0f);
        rightLeg.transform.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        leftArm.transform.localRotation = Quaternion.Euler(-80f + swing * 0.3f, 0f, 0f);
        rightArm.transform.localRotation = Quaternion.Euler(-85f - swing * 0.3f, 0f, 0f);
        body.transform.localRotation = Quaternion.Euler(8f, 0f, sway);
        head.transform.localRotation = Quaternion.Euler(10f, 0f, -sway * 1.5f);
    }

    // Slides away from the hit with arms flung up, then goes back to shambling.
    void Stagger()
    {
        transform.position += shoveVelocity * Time.deltaTime;
        shoveVelocity *= Mathf.Exp(-shoveDamping * Time.deltaTime);

        leftArm.transform.localRotation = Quaternion.Euler(-150f, 0f, -20f);
        rightArm.transform.localRotation = Quaternion.Euler(-150f, 0f, 20f);
        body.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        head.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsDead || other.attachedRigidbody == null || Time.time - lastHitTime < hitCooldown)
            return;

        if (other.attachedRigidbody.GetComponent<TaxiController>() == null)
            return;

        var taxiBody = other.attachedRigidbody;
        Vector3 taxiVelocity = taxiBody.linearVelocity;
        lastHitTime = Time.time;
        health -= taxiVelocity.magnitude * 3.6f * damagePerKmh;
        bool lethal = health <= 0f;

        if (taxiBody.TryGetComponent(out TaxiBlood blood))
            blood.Splash(body, taxiVelocity, lethal);

        if (lethal)
        {
            Knock(taxiVelocity, other);
            taxiBody.linearVelocity *= 1f - taxiSpeedLoss;
        }
        else
        {
            Shove(taxiVelocity, taxiBody.transform);
            taxiBody.linearVelocity *= 1f - taxiSpeedLoss * 0.5f;
        }
    }

    // The taxi passes through living zombies, so a survived hit pushes them out of its path:
    // mostly to whichever side they were on, partly forward.
    void Shove(Vector3 taxiVelocity, Transform taxi)
    {
        Vector3 forward = taxiVelocity.sqrMagnitude > 0.01f ? taxiVelocity.normalized : taxi.forward;
        forward.y = 0f;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float side = Vector3.Dot(transform.position - taxi.position, right) >= 0f ? 1f : -1f;

        Vector3 direction = (right * side * 0.8f + forward * 0.6f).normalized;
        shoveVelocity = direction * (taxiVelocity.magnitude * shoveFromTaxiSpeed + 2f);
        staggerUntil = Time.time + staggerTime;
        transform.rotation = Quaternion.LookRotation(-direction);
    }

    void FixedUpdate()
    {
        if (!IsDead)
            return;

        foreach (var part in parts)
            part.AddForce(Physics.gravity * extraGravity, ForceMode.Acceleration);
    }

    void Knock(Vector3 taxiVelocity, Collider taxiCollider)
    {
        IsDead = true;
        DeathTime = Time.time;
        SetRagdoll(true);

        // Brief grace period so the limbs fly off instead of being shoved out of the taxi.
        foreach (var part in partColliders)
            Physics.IgnoreCollision(part, taxiCollider, true);
        StartCoroutine(RestoreTaxiCollision(taxiCollider));

        Vector3 launch = taxiVelocity * launchMultiplier
            + Vector3.up * (launchUpward + taxiVelocity.magnitude * launchUpwardPerSpeed);
        foreach (var part in parts)
        {
            part.linearVelocity = launch;
            part.angularVelocity = Random.insideUnitSphere * launchSpin;
        }
    }

    System.Collections.IEnumerator RestoreTaxiCollision(Collider taxiCollider)
    {
        yield return new WaitForSeconds(ignoreTaxiTime);
        if (taxiCollider == null)
            yield break;

        foreach (var part in partColliders)
        {
            if (part != null)
                Physics.IgnoreCollision(part, taxiCollider, false);
        }
    }

    void SetRagdoll(bool ragdoll)
    {
        trigger.enabled = !ragdoll;
        // Interpolation stays off while alive because the limbs are posed through their transforms.
        foreach (var part in parts)
        {
            part.isKinematic = !ragdoll;
            part.interpolation = ragdoll ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        }
        foreach (var part in partColliders)
            part.enabled = ragdoll;
    }
}
