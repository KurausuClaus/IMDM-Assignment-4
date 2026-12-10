using UnityEngine;

public class MusicGoalSpawner : MonoBehaviour
{
    [Header("Music")]
    public AudioSource musicSource;

    [Header("Goal Orb")]
    public GameObject goalOrbPrefab;
    public Transform spawnPoint;
    public Transform destination;

    [Header("Movement")]
    public float travelSpeed = 5f;
    public bool despawnOnArrival = false;

    private bool songStarted = false;
    private bool goalSpawned = false;
    private GameObject activeOrb;

    private void Update()
    {
        if (musicSource == null)
            return;

        // Detect whether the song has started.
        if (musicSource.isPlaying)
            songStarted = true;

        // Spawn the goal once playback ends.
        if (songStarted && !musicSource.isPlaying && !goalSpawned)
        {
            SpawnGoal();
        }

        // Move the goal toward the platform.
        if (activeOrb != null)
        {
            activeOrb.transform.position = Vector3.MoveTowards(
                activeOrb.transform.position,
                destination.position,
                travelSpeed * Time.deltaTime
            );

            if (despawnOnArrival &&
                activeOrb.transform.position == destination.position)
            {
                Destroy(activeOrb);
            }
        }
    }

    private void SpawnGoal()
    {
        goalSpawned = true;

        if (goalOrbPrefab == null ||
            spawnPoint == null ||
            destination == null)
        {
            Debug.LogError("MusicGoalSpawner: Missing Inspector references!");
            return;
        }

        activeOrb = Instantiate(
            goalOrbPrefab,
            spawnPoint.position,
            spawnPoint.rotation
        );

        activeOrb.SetActive(true);

        Debug.Log("MusicGoalSpawner: Goal successfully spawned!");
    }
}