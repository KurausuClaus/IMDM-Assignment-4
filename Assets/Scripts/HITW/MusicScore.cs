using UnityEngine;

public class MusicScore : MonoBehaviour
{
    [Header("Scoring Settings")]

    public int perfectPoints = 1000;

    [Min(0f)]
    public float perfectWindow = 0.035f;

    [Min(0.001f)]
    public float accuracyFalloff = 0.105f;

    [Min(0f)]
    public float lateWindow = 0.2f;

    [Range(0f, 1f)]
    public float minimumReadiness = 0.5f;

    [Header("Display")]

    public bool showScore = true;
    public bool showHitFeedback = true;
    public float feedbackDuration = 0.8f;

    public int Score { get; private set; }

    private int lastPoints;
    private float lastError;
    private float lastHitTime = -999f;

    public void RegisterHit(
        double songTime,
        double intendedTime,
        float ringDuration)
    {
        float error = (float)(songTime - intendedTime);

        lastPoints = CalculatePoints(error, ringDuration);
        lastError = error;
        lastHitTime = Time.unscaledTime;

        Score += lastPoints;
    }

    public int CalculatePoints(
        float signedError,
        float ringDuration)
    {
        float error = Mathf.Abs(signedError);

        // Negative error means the shot was early.
        float earlyWindow =
            ringDuration * (1f - minimumReadiness);

        float limit = signedError < 0f
            ? earlyWindow
            : lateWindow;

        // Too early or too late.
        if (limit <= 0f || error >= limit)
            return 0;

        // Perfect timing.
        if (error <= perfectWindow)
            return perfectPoints;

        // Rapidly decrease score with timing error.
        float distance =
            (error - perfectWindow) / accuracyFalloff;

        float accuracy =
            Mathf.Exp(-distance * distance);

        // Smoothly approach zero near the cutoff.
        float edge = Mathf.Clamp01(
            (limit - error) / 0.05f
        );

        return Mathf.RoundToInt(
            perfectPoints * accuracy * edge
        );
    }

    private void OnGUI()
    {
        if (!showScore)
            return;

        GUIStyle style = new GUIStyle(GUI.skin.label);

        style.fontSize = 30;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleRight;
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(Screen.width - 320, 15, 300, 45),
            $"SCORE: {Score:N0}",
            style
        );

        if (!showHitFeedback ||
            Time.unscaledTime - lastHitTime >
            feedbackDuration)
        {
            return;
        }

        style.fontSize = 22;

        string feedback;

        if (lastPoints == perfectPoints)
        {
            feedback = $"PERFECT TIMING! +{lastPoints}";
            style.normal.textColor = Color.yellow;
        }
        else if (lastPoints > 0)
        {
            feedback = $"+{lastPoints}";
            style.normal.textColor = Color.green;
        }
        else
        {
            feedback = "Barely hanging on... +0...";
            style.normal.textColor = Color.red;
        }

        GUI.Label(
            new Rect(Screen.width - 320, 60, 300, 35),
            feedback,
            style
        );

        style.fontSize = 16;
        style.normal.textColor = Color.white;

        GUI.Label(
            new Rect(Screen.width - 320, 95, 300, 30),
            $"{lastError * 1000f:+0;-0;0} ms",
            style
        );
    }
}