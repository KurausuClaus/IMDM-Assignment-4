using UnityEngine;

public class MandatoryTarget : MonoBehaviour
{
    public enum DeadlineMode
    {
        Exit,
        Arrival,
        ArrivalOffset
    }

    [Header("Gameplay")]
    public DeadlineMode deadlineMode = DeadlineMode.Exit;

    public float deadlineOffset;

    public bool required = true;

    [Tooltip("Destroy the whole moving obstacle when hit.")]
    public bool destroyObstacle = true;

    [Tooltip("Optional geometry to disable on a successful hit.")]
    public GameObject[] deactivateOnHit;

    [Header("Timing Ring")]
    public bool showTimingRing = true;

    [Tooltip("How long before the obstacle's arrival the target is intended to be shot. For Requiem at 140 BPM, one beat is about 0.428571.")]
    public float intendedShotLeadTime = 0.857143f;

    [Tooltip("How long the ring is visible before the intended shot time.")]
    public float ringDuration = 1.714286f;

    [Tooltip("Base radius of the ring in local units around the target.")]
    public float ringBaseRadius = 0.55f;

    [Tooltip("Ring scale at the start of the timing window.")]
    public float ringStartScale = 3f;

    [Tooltip("Ring scale at the intended shot moment.")]
    public float ringEndScale = 1.05f;

    [Tooltip("Width of the ring line.")]
    public float ringLineWidth = 0.045f;

    [Range(12, 128)]
    public int ringSegments = 48;

    public Color ringColor = new Color(1f, 1f, 1f, 0.9f);

    [Tooltip("How long the ring lingers after the intended shot moment.")]
    public float ringLateGrace = 0.2f;

    [Tooltip("Face the ring toward the camera.")]
    public bool billboardRingToCamera = true;

    private bool wasShot;

    private MusicWall wall;

    private GameObject ringObject;
    private LineRenderer ring;

    void Awake()
    {
        wall = GetComponentInParent<MusicWall>();

        if (showTimingRing)
        {
            CreateRing();
        }
    }

    void LateUpdate()
    {
        UpdateTimingRing();
    }

    private double Deadline =>
        deadlineMode == DeadlineMode.Exit
            ? wall.EndTime
            : System.Math.Min(
                wall.EndTime,
                wall.ArrivalTime +
                (deadlineMode == DeadlineMode.ArrivalOffset
                    ? deadlineOffset
                    : 0)
            );

    public bool CheckDeadline(double time)
{
    if (wasShot || !required || !wall || !wall.Initialized || time < Deadline)
        return false;

    // Ignore missed mandatory targets in debug mode.
    if (wall.Manager.DebugMode)
        return false;

    wall.Manager.Fail();
    return true;
}

    public void RegisterHit()
    {
        if (wasShot ||
            !wall ||
            !wall.Initialized ||
            wall.Manager.Ended)
        {
            return;
        }

        if (CheckDeadline(wall.Manager.SongTime))
            return;

        wasShot = true;

        MusicScore score =
    wall.Manager.GetComponent<MusicScore>();

        if (score != null)
        {
            score.RegisterHit(
                wall.Manager.SongTime,
                wall.ArrivalTime - intendedShotLeadTime,
                ringDuration
            );
        }

        HideRing();

        if (deactivateOnHit != null)
        {
            foreach (var obj in deactivateOnHit)
            {
                if (obj && obj != wall.gameObject)
                {
                    obj.SetActive(false);
                }
            }
        }

        if (destroyObstacle)
        {
            // Do not destroy an obstacle containing another
            // unshot mandatory target.
            foreach (var target in
                wall.GetComponentsInChildren<MandatoryTarget>(true))
            {
                if (target != this &&
                    target.required &&
                    !target.wasShot)
                {
                    gameObject.SetActive(false);
                    return;
                }
            }

            Destroy(wall.gameObject);
        }
        else if (gameObject != wall.gameObject)
        {
            gameObject.SetActive(false);
        }
    }

    private void CreateRing()
    {
        ringObject = new GameObject("TimingRing");
        ringObject.transform.SetParent(transform, false);
        ringObject.transform.localPosition = Vector3.zero;
        ringObject.transform.localRotation = Quaternion.identity;
        ringObject.transform.localScale = Vector3.one;

        ring = ringObject.AddComponent<LineRenderer>();

        ring.useWorldSpace = false;
        ring.loop = false;
        ring.positionCount = ringSegments + 1;
        ring.startWidth = ringLineWidth;
        ring.endWidth = ringLineWidth;
        ring.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.alignment = LineAlignment.View;
        ring.textureMode = LineTextureMode.Stretch;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            ring.material = new Material(shader);
        }

        ring.startColor = ringColor;
        ring.endColor = ringColor;
        ring.enabled = false;
    }

    private void UpdateTimingRing()
    {
        if (!showTimingRing ||
            ring == null ||
            wasShot ||
            wall == null ||
            !wall.Initialized ||
            wall.Manager == null ||
            wall.Manager.Ended)
        {
            HideRing();
            return;
        }

        double now = wall.Manager.SongTime;
        double shotTime = wall.ArrivalTime - intendedShotLeadTime;

        double visibleStart = shotTime - ringDuration;
        double visibleEnd = shotTime + ringLateGrace;

        if (now < visibleStart || now > visibleEnd)
        {
            HideRing();
            return;
        }

        if (billboardRingToCamera && Camera.main != null)
        {
            ringObject.transform.rotation = Quaternion.LookRotation(
                Camera.main.transform.forward,
                Camera.main.transform.up
            );
        }
        else
        {
            ringObject.transform.localRotation = Quaternion.identity;
        }

        ring.enabled = true;

        float progress = Mathf.InverseLerp(
            (float)visibleStart,
            (float)shotTime,
            (float)now
        );

        progress = Mathf.Clamp01(progress);

        float scale = Mathf.Lerp(
            ringStartScale,
            ringEndScale,
            progress
        );

        float radius = ringBaseRadius * scale;

        // Fade out slightly after the intended shot moment.
        float alpha = ringColor.a;
        if (now > shotTime)
        {
            float lateProgress = Mathf.InverseLerp(
                (float)shotTime,
                (float)visibleEnd,
                (float)now
            );

            alpha *= 1f - lateProgress;
        }

        Color c = new Color(
            ringColor.r,
            ringColor.g,
            ringColor.b,
            alpha
        );

        ring.startColor = c;
        ring.endColor = c;

        DrawRing(radius);
    }

    private void DrawRing(float radius)
    {
        if (ring == null)
            return;

        int segments = Mathf.Max(12, ringSegments);

        if (ring.positionCount != segments + 1)
        {
            ring.positionCount = segments + 1;
        }

        for (int i = 0; i <= segments; i++)
        {
            float angle =
                (i / (float)segments) * Mathf.PI * 2f;

            float x = Mathf.Cos(angle) * radius;
            float y = Mathf.Sin(angle) * radius;

            ring.SetPosition(i, new Vector3(x, y, 0f));
        }
    }

    private void HideRing()
    {
        if (ring != null)
        {
            ring.enabled = false;
        }
    }
}