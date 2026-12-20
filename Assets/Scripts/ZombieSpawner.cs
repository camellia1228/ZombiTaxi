using System.Collections.Generic;
using UnityEngine;

// Keeps a fixed number of zombies alive in a ring around the taxi, the way GTA and
// Minecraft manage crowds: zombies that are off screen and far away are removed, and
// replacements appear on roads the camera can't see.
public class ZombieSpawner : MonoBehaviour
{
    public ZombieController zombiePrefab;
    public Transform taxi;
    [Tooltip("When set, zombies spawn on the open world's roads instead of the old test grid.")]
    public OpenWorld world;
    public int count = 70;

    [Header("Ring Around The Taxi")]
    public float minSpawnDistance = 35f;
    public float maxSpawnDistance = 90f;
    public float despawnDistance = 100f;
    public int spawnsPerFrame = 4;

    [Header("Bodies")]
    public float bodyLifetime = 12f;
    [Tooltip("Off-screen bodies farther than this are cleared before their lifetime runs out.")]
    public float bodyCleanupDistance = 35f;

    [Header("Map")]
    public float streetPitch = 54f;
    public int roadsPerSide = 3;
    public float roadHalfWidth = 5.5f;

    readonly List<ZombieController> zombies = new List<ZombieController>();
    readonly Plane[] frustum = new Plane[6];
    Camera view;

    void Start()
    {
        view = Camera.main;
        UpdateFrustum();

        // The first crowd may be on screen so the street isn't empty at the start.
        for (int attempt = 0; zombies.Count < count && attempt < count * 10; attempt++)
            TrySpawn(minSpawnDistance * 0.7f, allowVisible: true);
    }

    void Update()
    {
        UpdateFrustum();
        Vector3 center = taxi.position;

        for (int i = zombies.Count - 1; i >= 0; i--)
        {
            var zombie = zombies[i];
            if (ShouldRemove(zombie, center))
            {
                Destroy(zombie.gameObject);
                zombies.RemoveAt(i);
            }
        }

        for (int spawned = 0; spawned < spawnsPerFrame && zombies.Count < count; spawned++)
        {
            if (!TrySpawn(minSpawnDistance, allowVisible: false))
                break;
        }
    }

    bool ShouldRemove(ZombieController zombie, Vector3 center)
    {
        float distance = FlatDistance(zombie.transform.position, center);
        bool visible = IsVisible(zombie.transform.position);

        if (zombie.IsDead)
            return Time.time - zombie.DeathTime > bodyLifetime || (!visible && distance > bodyCleanupDistance);

        return !visible && distance > despawnDistance;
    }

    bool TrySpawn(float minDistance, bool allowVisible)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector3 point;
            if (world != null)
            {
                if (!world.RandomRoadPoint(taxi.position, minDistance, maxSpawnDistance, out point))
                    continue;
            }
            else
            {
                point = RoadPointNear(taxi.position, minDistance);
                if (!InsideMap(point) || FlatDistance(point, taxi.position) < minDistance)
                    continue;
            }
            if (!allowVisible && IsVisible(point))
                continue;

            var rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var zombie = Instantiate(zombiePrefab, point, rotation, transform);
            zombie.SetTarget(taxi);
            zombies.Add(zombie);
            return true;
        }
        return false;
    }

    // A random point in the ring, snapped onto the nearest road running along one axis.
    Vector3 RoadPointNear(Vector3 center, float minDistance)
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float distance = Random.Range(minDistance, maxSpawnDistance);
        Vector3 point = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;

        float across = Random.Range(-roadHalfWidth, roadHalfWidth);
        if (Random.value < 0.5f)
            point.x = Mathf.Round(point.x / streetPitch) * streetPitch + across;
        else
            point.z = Mathf.Round(point.z / streetPitch) * streetPitch + across;

        point.y = 0f;
        return point;
    }

    bool InsideMap(Vector3 point)
    {
        float limit = roadsPerSide * streetPitch + roadHalfWidth;
        return Mathf.Abs(point.x) <= limit && Mathf.Abs(point.z) <= limit;
    }

    bool IsVisible(Vector3 feet)
    {
        var bounds = new Bounds(feet + Vector3.up * 1f, new Vector3(1.5f, 2.2f, 1.5f));
        return GeometryUtility.TestPlanesAABB(frustum, bounds);
    }

    void UpdateFrustum()
    {
        GeometryUtility.CalculateFrustumPlanes(view, frustum);
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
