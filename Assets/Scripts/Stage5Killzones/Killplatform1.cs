
using UnityEngine;

public class TriggeredPlatform : MonoBehaviour
{
    public float speed = 3f;
    public float distance = 10f;

    private Vector3 startPosition;
    private Vector3 endPosition;

    private bool isMoving = false;

    void Start()
    {
        startPosition = transform.position;

        // Move sideways to the left
        endPosition = startPosition + new Vector3(-distance, 0, 0);
    }

    void Update()
    {
        if (isMoving)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                endPosition,
                speed * Time.deltaTime
            );

            // Stop when the platform reaches its destination
            if (transform.position == endPosition)
            {
                isMoving = false;
            }
        }
    }

    public void Activate()
    {
        isMoving = true;
    }
}
