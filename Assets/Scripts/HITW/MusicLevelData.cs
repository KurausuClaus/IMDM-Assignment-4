using UnityEngine;

public enum WallDirection
{
    North,
    East,
    South,
    West
}

[System.Serializable]
public class WallEvent
{
    public GameObject wallPrefab;

    public WallDirection direction;

    [Min(0f)]
    public float arrivalTime = 5f;

    [Min(0.01f)]
    public float travelTime = 3f;
}

[CreateAssetMenu(
    fileName = "NewMusicLevel",
    menuName = "Music Level/Level Data")]
public class MusicLevelData : ScriptableObject
{
    public AudioClip song;

    public WallEvent[] walls;
}