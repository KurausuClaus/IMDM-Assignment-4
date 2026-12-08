using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MusicWall : MonoBehaviour
{
    private MusicLevelManager manager;
    private Rigidbody rb;

    private Vector3 startPosition;
    private Vector3 hitPosition;
    private Vector3 endPosition;

    private double spawnTime;
    private double arrivalTime;
    private double travelTime;
    private double endTime;

    private bool initialized;

    public double ArrivalTime => arrivalTime;
    public double EndTime => endTime;
    public MusicLevelManager Manager => manager;
    public bool Initialized => initialized;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        rb.isKinematic = true;
        rb.useGravity = false;
    }

    public void Initialize(
        MusicLevelManager m,
        Vector3 start,
        Vector3 hit,
        Vector3 end,
        float arrival,
        float duration)
    {
        manager = m;

        startPosition = start;
        hitPosition = hit;
        endPosition = end;

        arrivalTime = arrival;
        travelTime = Mathf.Max(.01f, duration);
        spawnTime = arrivalTime - travelTime;

        double speed =
            Vector3.Distance(start, hit) / travelTime;

        if (speed <= 0)
        {
            Debug.LogError("Invalid obstacle path", this);
            Destroy(gameObject);
            return;
        }

        endTime = arrivalTime +
            Vector3.Distance(hit, end) / speed;

        initialized = true;

        manager.ObstacleAdded();

        rb.position = PositionAt(manager.SongTime);
    }

    private Vector3 PositionAt(double t)
    {
        if (t <= arrivalTime)
        {
            float progress = (float)(
                (t - spawnTime) / travelTime
            );

            return Vector3.Lerp(
                startPosition,
                hitPosition,
                progress
            );
        }

        float exitProgress = (float)(
            (t - arrivalTime) /
            System.Math.Max(.0001, endTime - arrivalTime)
        );

        return Vector3.Lerp(
            hitPosition,
            endPosition,
            exitProgress
        );
    }

    void FixedUpdate()
    {
        if (!initialized || manager.Ended)
            return;

        double t = manager.SongTime;

        // Check all mandatory targets, including disabled children.
        foreach (var target in
            GetComponentsInChildren<MandatoryTarget>(true))
        {
            if (target.CheckDeadline(t))
                return;
        }

        if (t >= endTime)
        {
            Destroy(gameObject);
            return;
        }

        rb.MovePosition(PositionAt(t));
    }

    void OnDestroy()
    {
        if (initialized && manager)
        {
            manager.ObstacleRemoved();
        }
    }
}