using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class MusicLevelManager : MonoBehaviour
{
    public MusicLevelData levelData;

    [Min(0.1f)]
    public float startDelay = 3f;

    private AudioSource music;
    private double songStartTime;

    public bool Initialized { get; private set; }

    public double SongTime
    {
        get
        {
            return AudioSettings.dspTime - songStartTime;
        }
    }

    void Start()
    {
        if (levelData == null)
        {
            Debug.LogError("No music level data assigned!");
            return;
        }

        music = GetComponent<AudioSource>();

        music.clip = levelData.song;
        music.playOnAwake = false;
        music.loop = false;
        music.pitch = 1f;

        float leadIn = startDelay;

        // Ensure even the earliest walls have time to spawn.
        foreach (WallEvent wall in levelData.walls)
        {
            leadIn = Mathf.Max(
                leadIn,
                wall.travelTime - wall.arrivalTime + 0.1f
            );
        }

        songStartTime = AudioSettings.dspTime + leadIn;

        if (music.clip != null)
        {
            music.PlayScheduled(songStartTime);
        }

        Initialized = true;
    }
}