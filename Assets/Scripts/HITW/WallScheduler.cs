using UnityEngine;
using System.Collections.Generic;

public class WallScheduler : MonoBehaviour
{
    public MusicLevelManager musicManager;

    public Transform hitPoint;

    [Min(0.01f)]
    public float spawnDistance = 30f;

    [Min(0.01f)]
    public float exitDistance = 15f;

    private List<WallEvent> walls;
    private int nextWallIndex = 0;

    void Start()
    {
        if (musicManager == null ||
            musicManager.levelData == null ||
            hitPoint == null)
        {
            Debug.LogError("WallScheduler is missing references!");
            enabled = false;
            return;
        }

        walls = new List<WallEvent>(
            musicManager.levelData.walls
        );

        // Sort walls by their calculated spawn times.
        walls.Sort((a, b) =>
        {
            float spawnA = a.arrivalTime - a.travelTime;
            float spawnB = b.arrivalTime - b.travelTime;

            return spawnA.CompareTo(spawnB);
        });
    }

    void Update()
    {
        if (!musicManager.Initialized)
            return;

        double songTime = musicManager.SongTime;

        while (nextWallIndex < walls.Count)
        {
            WallEvent wall = walls[nextWallIndex];

            float spawnTime =
                wall.arrivalTime - wall.travelTime;

            if (songTime < spawnTime)
                break;

            SpawnWall(wall);

            nextWallIndex++;
        }
    }

    private Vector3 GetDirection(WallDirection direction)
    {
        switch (direction)
        {
            case WallDirection.North:
                return Vector3.forward;

            case WallDirection.East:
                return Vector3.right;

            case WallDirection.South:
                return Vector3.back;

            case WallDirection.West:
                return Vector3.left;

            default:
                return Vector3.forward;
        }
    }

    private void SpawnWall(WallEvent wallEvent)
    {
        if (wallEvent.wallPrefab == null)
        {
            Debug.LogWarning("Wall event has no prefab!");
            return;
        }

        // Direction from the platform toward the spawn point.
        Vector3 direction = GetDirection(wallEvent.direction);

        Vector3 hit = hitPoint.position;

        Vector3 start = hit + direction * spawnDistance;
        Vector3 end = hit - direction * exitDistance;

        // Rotate the wall to face toward the platform.
        Quaternion rotation = Quaternion.LookRotation(-direction);

        GameObject wallObject = Instantiate(
            wallEvent.wallPrefab,
            start,
            rotation
        );

        MusicWall wall = wallObject.GetComponent<MusicWall>();

        if (wall == null)
        {
            Debug.LogError("Prefab is missing MusicWall!");
            Destroy(wallObject);
            return;
        }

        wall.Initialize(
            musicManager,
            start,
            hit,
            end,
            wallEvent.arrivalTime,
            wallEvent.travelTime
        );
    }
}