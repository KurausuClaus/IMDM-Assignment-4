using UnityEngine;

public class SongTimer : MonoBehaviour
{
    public AudioSource musicSource;
    public bool showSongTime = false;

    private void OnGUI()
    {
        if (!showSongTime || musicSource == null)
            return;

        float time = musicSource.time;

        int minutes = Mathf.FloorToInt(time / 60f);
        float seconds = time % 60f;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 28;
        style.normal.textColor = Color.white;
        style.fontStyle = FontStyle.Bold;

        GUI.Label(
            new Rect(20, 20, 400, 50),
            $"{minutes:00}:{seconds:00.000}",
            style
        );
    }
}