using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MusicWall : MonoBehaviour
{
    private MusicLevelManager musicManager;
    private Rigidbody rb;

    private Vector3 startPosition;
    private Vector3 hitPosition;
    private Vector3 endPosition;

    private double arrivalTime;
    private double spawnTime;
    private double travelTime;
    private double endTime;

    private bool initialized;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        rb.isKinematic = true;
        rb.useGravity = false;
    }

    public void Initialize(
        MusicLevelManager manager,
        Vector3 start,
        Vector3 hit,
        Vector3 end,
        float arrival,
        float duration)
    {
        musicManager = manager;

        startPosition = start;
        hitPosition = hit;
        endPosition = end;

        arrivalTime = arrival;
        travelTime = Mathf.Max(0.01f, duration);
        spawnTime = arrivalTime - travelTime;

        // Calculate the speed needed to reach the hit point.
        float distance = Vector3.Distance(
            startPosition, hitPosition
        );

        double speed = distance / travelTime;

        if (speed <= 0)
        {
            Debug.LogError("Wall has an invalid travel path!");
            Destroy(gameObject);
            return;
        }

        // Continue past the player at the same speed.
        float exitDistance = Vector3.Distance(
            hitPosition, endPosition
        );

        endTime = arrivalTime + exitDistance / speed;

        initialized = true;

        // Immediately synchronize the wall with the song.
        rb.position = CalculatePosition(musicManager.SongTime);
    }

    void FixedUpdate()
    {
        if (!initialized)
            return;

        double songTime = musicManager.SongTime;

        if (songTime >= endTime)
        {
            Destroy(gameObject);
            return;
        }

        rb.MovePosition(CalculatePosition(songTime));
    }

    private Vector3 CalculatePosition(double songTime)
    {
        if (songTime <= arrivalTime)
        {
            float progress = (float)(
                (songTime - spawnTime) / travelTime
            );

            return Vector3.Lerp(
                startPosition,
                hitPosition,
                progress
            );
        }
        else
        {
            float progress = (float)(
                (songTime - arrivalTime) /
                (endTime - arrivalTime)
            );

            return Vector3.Lerp(
                hitPosition,
                endPosition,
                progress
            );
        }
    }
}