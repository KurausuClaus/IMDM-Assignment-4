
using UnityEngine;

public class ForwardKillBox : MonoBehaviour
{
    public float speed = 3f;
    public float distance = 60f;

    private Vector3 startPosition;
    private Vector3 endPosition;

    void Start()
    {
        // Record the starting position
        startPosition = transform.position;

        // Calculate the ending position (sideways)
        endPosition = startPosition + new Vector3(-distance, 0, 0);
    }

    void Update()
    {
        // Move toward the ending position
        transform.position = Vector3.MoveTowards(
            transform.position,
            endPosition,
            speed * Time.deltaTime
        );
    }
}
