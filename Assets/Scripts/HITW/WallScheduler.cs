using UnityEngine;
using System.Collections.Generic;

public class WallScheduler : MonoBehaviour
{
    public MusicLevelManager musicManager;
    public Transform hitPoint;

    [Min(.01f)]
    public float spawnDistance = 30;

    [Min(.01f)]
    public float exitDistance = 15;

    private readonly List<WallEvent> walls =
        new List<WallEvent>();

    private int nextWallIndex;

    void Start()
    {
        if (!musicManager ||
            !musicManager.levelData ||
            !hitPoint)
        {
            Debug.LogError(
                "WallScheduler missing references",
                this
            );

            enabled = false;
            return;
        }

        foreach (
            var w in musicManager.levelData.walls
            ?? new WallEvent[0]
        )
        {
            if (w != null)
                walls.Add(w);
        }

        walls.Sort(
            (a, b) => SpawnTime(a).CompareTo(SpawnTime(b))
        );
    }

    static double SpawnTime(WallEvent w)
    {
        return w.arrivalTime -
            Mathf.Max(.01f, w.travelTime);
    }

    void Update()
    {
        if (!musicManager.Initialized ||
            musicManager.Ended)
        {
            return;
        }

        while (
            nextWallIndex < walls.Count &&
            musicManager.SongTime >=
                SpawnTime(walls[nextWallIndex])
        )
        {
            WallEvent w = walls[nextWallIndex];

            nextWallIndex++;

            // Skip obstacles that have already passed
            // the arena before the debug starting time.
            if (musicManager.StartOffset > 0f &&
                w.arrivalTime <= musicManager.StartOffset)
            {
                continue;
            }

            SpawnWall(w);
        }

        musicManager.CheckVictory(
            nextWallIndex == walls.Count
        );
    }

    void SpawnWall(WallEvent w)
    {
        if (!w.wallPrefab ||
            !w.wallPrefab.GetComponent<MusicWall>())
        {
            Debug.LogError(
                "Missing prefab or root MusicWall",
                this
            );

            return;
        }

        Vector3 direction;

        switch (w.direction)
        {
            case WallDirection.East:
                direction = Vector3.right;
                break;

            case WallDirection.South:
                direction = Vector3.back;
                break;

            case WallDirection.West:
                direction = Vector3.left;
                break;

            default:
                direction = Vector3.forward;
                break;
        }

        Quaternion rotation =
            Quaternion.LookRotation(-direction);

        Vector3 hit =
            hitPoint.position +
            rotation * new Vector3(
                w.horizontalOffset,
                w.verticalOffset,
                0
            );

        Vector3 start =
            hit + direction *
            Mathf.Max(.01f, spawnDistance);

        Vector3 end =
            hit - direction *
            Mathf.Max(.01f, exitDistance);

        var obj = Instantiate(
            w.wallPrefab,
            start,
            rotation
        );

        obj.GetComponent<MusicWall>().Initialize(
            musicManager,
            start,
            hit,
            end,
            w.arrivalTime,
            w.travelTime
        );
    }
}