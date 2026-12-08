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

    [Min(0)]
    public float arrivalTime = 5;

    [Min(.01f)]
    public float travelTime = 3;

    public float horizontalOffset;
    public float verticalOffset;
}

[CreateAssetMenu(
    fileName = "NewMusicLevel",
    menuName = "Music Level/Level Data")]
public class MusicLevelData : ScriptableObject
{
    public AudioClip song;
    public WallEvent[] walls = new WallEvent[0];
}