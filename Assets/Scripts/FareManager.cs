using UnityEngine;

// Runs the fare loop: stop at the passenger, drive to the destination, stop, get paid, repeat.
public class FareManager : MonoBehaviour
{
    enum Stage { Pickup, Delivering }

    public TaxiController taxi;
    public Transform pickupMarker;
    public Transform dropoffMarker;
    public Transform passenger;
    public Transform arrow;

    [Header("Rules")]
    public float zoneHalfSize = 4f;
    public float stopSpeed = 1.5f;
    public int baseFare = 3000;
    public int farePerMeter = 15;
    public float minPickupDistance = 60f;
    public float minTripDistance = 120f;

    [Header("Map")]
    [Tooltip("When set, stops are picked on the open world's roads instead of the old test grid.")]
    public OpenWorld world;
    public float maxPickupDistance = 450f;
    public float maxTripDistance = 1500f;
    public float streetPitch = 54f;
    public float curbOffset = 4f;
    public float passengerOffset = 8f;

    public int Money { get; private set; }

    Stage stage;
    int currentFare;
    float messageUntil;
    string message;
    GUIStyle hudStyle;

    void Start()
    {
        StartPickup();
    }

    void Update()
    {
        var target = stage == Stage.Pickup ? pickupMarker : dropoffMarker;
        PointArrowAt(target.position);

        if (!IsStoppedAt(target.position))
            return;

        if (stage == Stage.Pickup)
            StartDelivery();
        else
            FinishFare();
    }

    void StartPickup()
    {
        stage = Stage.Pickup;
        PlaceMarker(pickupMarker, taxi.transform.position, minPickupDistance, maxPickupDistance, out Vector3 curb);
        passenger.position = pickupMarker.position + curb * (passengerOffset - curbOffset);
        passenger.rotation = Quaternion.LookRotation(-curb);
        passenger.gameObject.SetActive(true);
        pickupMarker.gameObject.SetActive(true);
        dropoffMarker.gameObject.SetActive(false);
    }

    void StartDelivery()
    {
        stage = Stage.Delivering;
        passenger.gameObject.SetActive(false);
        pickupMarker.gameObject.SetActive(false);

        PlaceMarker(dropoffMarker, taxi.transform.position, minTripDistance, maxTripDistance, out _);
        dropoffMarker.gameObject.SetActive(true);

        float distance = Vector3.Distance(taxi.transform.position, dropoffMarker.position);
        currentFare = Mathf.RoundToInt((baseFare + distance * farePerMeter) / 100f) * 100;
    }

    void FinishFare()
    {
        Money += currentFare;
        message = $"+{currentFare:N0}원";
        messageUntil = Time.time + 3f;
        StartPickup();
    }

    bool IsStoppedAt(Vector3 point)
    {
        Vector3 offset = taxi.transform.position - point;
        bool inside = Mathf.Abs(offset.x) <= zoneHalfSize && Mathf.Abs(offset.z) <= zoneHalfSize;
        float speed = new Vector2(taxi.ForwardSpeed, taxi.SlipSpeed).magnitude;
        return inside && speed <= stopSpeed;
    }

    void PointArrowAt(Vector3 point)
    {
        arrow.position = taxi.transform.position + Vector3.up * 3f;
        Vector3 direction = point - arrow.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
            arrow.rotation = Quaternion.LookRotation(direction);
    }

    // Picks a mid-block curb spot, far enough from "from" when the random tries allow it.
    void PlaceMarker(Transform marker, Vector3 from, float minDistance, float maxDistance, out Vector3 curb)
    {
        if (world != null && world.RandomCurbSpot(from, minDistance, maxDistance, out Vector3 worldSpot, out curb))
        {
            marker.position = worldSpot;
            return;
        }

        Vector3 spot = Vector3.zero;
        curb = Vector3.right;

        for (int attempt = 0; attempt < 20; attempt++)
        {
            float road = Random.Range(-2, 3) * streetPitch;
            float block = (Random.Range(-3, 3) + 0.5f) * streetPitch;
            float side = Random.value < 0.5f ? -1f : 1f;
            bool roadRunsAlongZ = Random.value < 0.5f;

            curb = roadRunsAlongZ ? new Vector3(side, 0f, 0f) : new Vector3(0f, 0f, side);
            Vector3 roadPoint = roadRunsAlongZ ? new Vector3(road, 0f, block) : new Vector3(block, 0f, road);
            spot = roadPoint + curb * curbOffset;

            if (Vector3.Distance(spot, from) >= minDistance)
                break;
        }

        marker.position = spot;
    }

    void OnGUI()
    {
        if (hudStyle == null)
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };

        float width = Screen.width - 32f;
        GUI.Label(new Rect(16, 44, width, 36), $"소지금 {Money:N0}원", hudStyle);
        GUI.Label(new Rect(16, 80, width, 36), ObjectiveText(), hudStyle);

        if (Time.time < messageUntil)
            GUI.Label(new Rect(16, 116, width, 36), message, hudStyle);
    }

    string ObjectiveText()
    {
        var target = stage == Stage.Pickup ? pickupMarker : dropoffMarker;
        int meters = Mathf.RoundToInt(Vector3.Distance(taxi.transform.position, target.position));

        return stage == Stage.Pickup
            ? $"손님에게 가서 초록 구역에 멈추세요 ({meters}m)"
            : $"파란 구역에 멈추세요 ({meters}m) · 요금 {currentFare:N0}원";
    }
}
