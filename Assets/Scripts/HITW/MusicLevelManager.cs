using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Events;

[RequireComponent(typeof(AudioSource))]
public class MusicLevelManager : MonoBehaviour
{
    public MusicLevelData levelData;

    [Min(.1f)]
    public float startDelay = 3;

    public UnityEvent onVictory;

    [Header("Debug")]
    public bool useDebugStart = false;

    [Min(0f)]
    public float debugStartTime = 0f;

    public float StartOffset { get; private set; }

    private AudioSource music;
    private double songStartTime;

    private int activeObstacles;

    private bool failed;
    private bool finished;

    public bool Initialized { get; private set; }

    public bool Ended => failed || finished;

    public double SongTime =>
        AudioSettings.dspTime - songStartTime;

    void Start()
    {
        if (!levelData)
        {
            Debug.LogError("Assign level data", this);
            return;
        }

        music = GetComponent<AudioSource>();

        music.clip = levelData.song;
        music.playOnAwake = false;
        music.loop = false;
        music.pitch = 1;

        double lead = Mathf.Max(.1f, startDelay);

        foreach (var w in levelData.walls ?? new WallEvent[0])
        {
            if (w != null)
            {
                lead = System.Math.Max(
                    lead,
                    w.travelTime - w.arrivalTime + .1
                );
            }
        }

        StartOffset = 0f;

#if UNITY_EDITOR
        if (useDebugStart && music.clip)
        {
            StartOffset = Mathf.Clamp(
                debugStartTime,
                0f,
                Mathf.Max(0f, music.clip.length - .1f)
            );

            if (StartOffset > 0f)
                lead = .25f;
        }
#endif

        double playbackStart =
            AudioSettings.dspTime + lead;

        songStartTime = playbackStart - StartOffset;

        if (music.clip)
        {
            music.timeSamples = Mathf.Clamp(
                Mathf.RoundToInt(
                    StartOffset * music.clip.frequency
                ),
                0,
                music.clip.samples - 1
            );

            music.PlayScheduled(playbackStart);
        }

        Initialized = true;
    }

    public void ObstacleAdded()
    {
        activeObstacles++;
    }

    public void ObstacleRemoved()
    {
        activeObstacles = Mathf.Max(
            0, activeObstacles - 1
        );
    }

    public void Fail()
    {
        if (Ended)
            return;

        failed = true;

        music.Stop();

        SceneManager.LoadScene(
            SceneManager.GetActiveScene().buildIndex
        );
    }

    public void CheckVictory(bool allSpawned)
    {
        if (!Initialized ||
            Ended ||
            !allSpawned ||
            activeObstacles != 0 ||
            !music.clip ||
            SongTime < music.clip.length)
        {
            return;
        }

        finished = true;

        onVictory?.Invoke();
    }

    public void LoadNextScene(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
    }

    public bool DebugMode
{
    get
    {
#if UNITY_EDITOR
        return useDebugStart;
#else
        return false;
#endif
    }
}
}