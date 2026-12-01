using UnityEngine;

public class SinkingPlatform : MonoBehaviour
{
    public float speed = 3f;
    public float distance = 300f;

    private Vector3 startPosition;
    private Vector3 endPosition;

    void Start()
    {
        startPosition = transform.position;

        endPosition = startPosition + new Vector3(0, -distance, 0);
    }

    void Update()
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            endPosition,
            speed * Time.deltaTime
        );
    }
}
