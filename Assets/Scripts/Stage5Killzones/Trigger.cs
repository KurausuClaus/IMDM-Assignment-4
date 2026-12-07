
using UnityEngine;

public class PlatformTrigger : MonoBehaviour
{
    public TriggeredPlatform platformToActivate;

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            platformToActivate.Activate();
        }
    }
}
