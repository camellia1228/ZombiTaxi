using System.Collections.Generic;
using UnityEngine;

// Zombie hit gore: a burst of dark red and murky green cubes, plus splats that stick to the
// taxi body. The amount and reach scale with how fast the taxi was going.
public class TaxiBlood : MonoBehaviour
{
    public ParticleSystem spray;
    public Material redStain;
    public Material greenStain;
    public Color red = new Color(0.30f, 0.06f, 0.05f);
    public Color green = new Color(0.33f, 0.40f, 0.14f);
    [Range(0f, 1f)] public float greenShare = 0.45f;

    [Header("Speed Scaling")]
    [Tooltip("Taxi speed in m/s that gives the full amount and reach. 30 m/s is 108 km/h, the taxi's top speed.")]
    public float referenceSpeed = 30f;
    [Range(0f, 1f)] public float survivedHitAmount = 0.5f;

    [Header("Spray")]
    public int minBurstDrops = 6;
    public int maxBurstDrops = 80;
    [Tooltip("Speed of the impact burst relative to the taxi. Above 1 the blood shoots ahead of the car.")]
    public Vector2 burstSpeed = new Vector2(0.9f, 1.35f);
    [Tooltip("Sideways and upward spray at reference speed; slow hits spread less.")]
    public float sideSpray = 6f;
    public float upSpray = 5f;
    [Range(0f, 1f)] public float slowHitSpread = 0.25f;
    [Tooltip("After a killing hit, the flying zombie keeps leaking a trail for this long.")]
    public float trailTime = 0.35f;
    public int maxTrailDropsPerFrame = 4;
    public float dropSize = 0.14f;

    [Header("Stains")]
    public int maxStainsPerHit = 9;
    public int maxStains = 160;
    [Range(0f, 1f)] public float hoodShare = 0.4f;
    public Vector2 stainSize = new Vector2(0.12f, 0.38f);
    public Vector3 bodyCenter = new Vector3(0f, 0.75f, 0f);
    public Vector3 bodySize = new Vector3(1.9f, 0.7f, 4.2f);

    readonly Queue<GameObject> stains = new Queue<GameObject>();
    Transform stainRoot;

    void Awake()
    {
        stainRoot = new GameObject("BloodStains").transform;
        stainRoot.SetParent(transform, false);
        spray.Play();
    }

    // source is the zombie's torso; after a killing hit it keeps trailing blood while it flies.
    public void Splash(Rigidbody source, Vector3 taxiVelocity, bool lethal)
    {
        float power = Mathf.Clamp01(taxiVelocity.magnitude / referenceSpeed);
        float amount = lethal ? power : power * survivedHitAmount;

        EmitBurst(source.position, taxiVelocity, power, amount);
        if (lethal)
            StartCoroutine(Trail(source, Mathf.Max(1, Mathf.RoundToInt(maxTrailDropsPerFrame * power))));

        Vector3 localHit = transform.InverseTransformPoint(source.position);
        int stainCount = Mathf.Max(1, Mathf.RoundToInt(maxStainsPerHit * amount));
        for (int i = 0; i < stainCount; i++)
            AddStain(localHit);
    }

    // Blood is thrown forward with the impact and fanned out to the sides and up,
    // so it visibly leaves the hit point instead of appearing beside it. The forward
    // reach already grows with taxi speed; power widens the fan as well.
    void EmitBurst(Vector3 point, Vector3 taxiVelocity, float power, float amount)
    {
        Vector3 forward = taxiVelocity.sqrMagnitude > 0.01f ? taxiVelocity.normalized : transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        float spread = Mathf.Lerp(slowHitSpread, 1f, power);
        int drops = Mathf.RoundToInt(Mathf.Lerp(minBurstDrops, maxBurstDrops, amount));

        for (int i = 0; i < drops; i++)
        {
            Vector3 velocity = taxiVelocity * Random.Range(burstSpeed.x, burstSpeed.y)
                + side * (Random.Range(-sideSpray, sideSpray) * spread)
                + Vector3.up * (Random.Range(upSpray * 0.3f, upSpray) * spread)
                + Random.insideUnitSphere * 1.5f;
            EmitDrop(point + Random.insideUnitSphere * 0.2f, velocity);
        }
    }

    System.Collections.IEnumerator Trail(Rigidbody source, int dropsPerFrame)
    {
        // Start a frame late, once the ragdoll has its launch velocity.
        float end = Time.time + trailTime;
        yield return null;
        while (Time.time < end && source != null)
        {
            for (int i = 0; i < dropsPerFrame; i++)
                EmitDrop(source.position, source.linearVelocity * 0.8f + Random.insideUnitSphere * 2.5f);
            yield return null;
        }
    }

    void EmitDrop(Vector3 position, Vector3 velocity)
    {
        var drop = new ParticleSystem.EmitParams
        {
            applyShapeToPosition = false,
            position = position,
            velocity = velocity,
            startColor = Random.value < greenShare ? green : red,
            startSize = dropSize * Random.Range(0.6f, 1.4f),
            rotation3D = Random.insideUnitSphere * 180f,
        };
        spray.Emit(drop, 1);
    }

    // Projects the hit onto the nearest face of the taxi body box and lays a thin splat there.
    void AddStain(Vector3 localHit)
    {
        Vector3 half = bodySize * 0.5f;
        Vector3 offset = localHit - bodyCenter;
        Vector3 ratio = new Vector3(
            Mathf.Abs(offset.x) / half.x,
            Mathf.Abs(offset.y) / half.y,
            Mathf.Abs(offset.z) / half.z);

        int axis = ratio.x > ratio.y ? (ratio.x > ratio.z ? 0 : 2) : (ratio.y > ratio.z ? 1 : 2);
        float side = Mathf.Sign(offset[axis]);

        // Front and back hits also splash across the hood or trunk.
        if (axis == 2 && Random.value < hoodShare)
        {
            offset.z = side * Random.Range(half.z * 0.55f, half.z * 0.95f);
            axis = 1;
            side = 1f;
        }

        Vector3 spread = Random.insideUnitSphere * 0.5f;
        spread[axis] = 0f;
        Vector3 position = offset + spread;
        for (int i = 0; i < 3; i++)
            position[i] = Mathf.Clamp(position[i], -half[i], half[i]);
        position[axis] = side * (half[axis] + 0.01f);

        Vector3 normal = Vector3.zero;
        normal[axis] = side;
        Vector3 scale = Vector3.one * Random.Range(stainSize.x, stainSize.y);
        scale[(axis + 1) % 3] *= Random.Range(0.6f, 1.6f);
        scale[axis] = 0.02f;

        var stain = GameObject.CreatePrimitive(PrimitiveType.Cube);
        stain.name = "Stain";
        Destroy(stain.GetComponent<Collider>());
        stain.GetComponent<MeshRenderer>().sharedMaterial = Random.value < greenShare ? greenStain : redStain;
        stain.transform.SetParent(stainRoot, false);
        stain.transform.localPosition = bodyCenter + position;
        stain.transform.localRotation = Quaternion.AngleAxis(Random.Range(0f, 90f), normal);
        stain.transform.localScale = scale;

        stains.Enqueue(stain);
        while (stains.Count > maxStains)
            Destroy(stains.Dequeue());
    }
}
