using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShooting : MonoBehaviour
{
    // =====================================================
    // SHOOTING SETTINGS
    // =====================================================

    [Header("Shooting Settings")]

    [SerializeField, Min(0.1f)]
    [Tooltip("Maximum distance a shot can travel.")]
    private float shootingRange = 100f;

    [SerializeField]
    [Tooltip("Camera from which shots originate.")]
    private Camera playerCamera;

    public LayerMask shootableLayers = ~0;


    // =====================================================
    // INPUT SETTINGS
    // =====================================================

    [Header("Input Actions")]

    [SerializeField]
    private InputActionReference shootAction;


    // =====================================================
    // UNITY LIFECYCLE
    // =====================================================

    private void OnEnable()
    {
        if (shootAction != null)
            shootAction.action.Enable();
    }

    private void OnDisable()
    {
        if (shootAction != null)
            shootAction.action.Disable();
    }

    private void Update()
    {
        if (shootAction == null || playerCamera == null)
            return;

        // Only allow shooting while the mouse is captured.
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        if (shootAction.action.WasPressedThisFrame())
        {
            Shoot();
        }
    }


    // =====================================================
    // SHOOTING LOGIC
    // =====================================================

    private void Shoot()
    {
        // Create a ray from the player's camera.
        Ray ray = new Ray(
            playerCamera.transform.position,
            playerCamera.transform.forward
        );

        // Detect all colliders, including triggers.
        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            shootingRange,
            shootableLayers,
            QueryTriggerInteraction.Collide
        );

        // Process hits from nearest to farthest.
        System.Array.Sort(
            hits,
            (a, b) => a.distance.CompareTo(b.distance)
        );

        foreach (RaycastHit hit in hits)
        {
            // Check for both types of targets.
            MandatoryTarget mandatory =
                hit.collider.GetComponentInParent<MandatoryTarget>();

            Target target =
                hit.collider.GetComponentInParent<Target>();

            bool isNormalTarget =
                target != null && target.CompareTag("Target");

            // Ignore triggers that are not shootable targets.
            if (hit.collider.isTrigger &&
                mandatory == null &&
                !isNormalTarget)
            {
                continue;
            }

            // Report the object that was hit.
            Debug.Log(
                $"Hit: {hit.collider.gameObject.name}"
            );

            Debug.DrawRay(
                ray.origin,
                ray.direction * hit.distance,
                Color.green,
                1f
            );


            // =================================================
            // MANDATORY TARGET DETECTION
            // =================================================

            if (mandatory != null)
            {
                mandatory.RegisterHit();
                return;
            }


            // =================================================
            // NORMAL TARGET DETECTION
            // =================================================

            if (isNormalTarget)
            {
                target.Hit();
                return;
            }

            // A solid, non-target collider blocks the shot.
            return;
        }

        // No valid collider was hit.
        Debug.Log("Shot missed!");

        Debug.DrawRay(
            ray.origin,
            ray.direction * shootingRange,
            Color.red,
            1f
        );
    }
}