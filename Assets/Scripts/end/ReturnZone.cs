using UnityEngine;

public class ReturnZone : MonoBehaviour
{
    public Vector3 returnPosition = new Vector3(0f, 3f, 0f);

    private PlayerMovement pendingPlayer;

    private void OnTriggerEnter(Collider other)
    {
        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player != null)
            pendingPlayer = player;
    }

    private void LateUpdate()
    {
        if (pendingPlayer == null)
            return;

        PlayerMovement player = pendingPlayer;
        pendingPlayer = null;

        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller == null)
            return;

        controller.enabled = false;
        player.transform.position = returnPosition;
        controller.enabled = true;

        // Clear falling and inherited launch velocity on the next movement update.
        player.Launch(Vector3.zero);
    }
}
