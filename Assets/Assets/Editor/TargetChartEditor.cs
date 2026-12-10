using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public class TargetChartEditor : EditorWindow
{
    [SerializeField] MusicLevelData data;
    [SerializeField] GameObject targetPrefab;
    [SerializeField] GameObject wallPrefab;

    [SerializeField] float bpm = 140f;
    [SerializeField] float beatOffset = 0f;
    [SerializeField] float shotLeadBeats = 3f;

    [SerializeField] float targetTravelTime = 3.333333f;
    [SerializeField] float wallTravelTime = 4f;

    [SerializeField] float targetX = 0f;
    [SerializeField] float targetY = 2f;

    [SerializeField] float wallX = 0f;
    [SerializeField] float wallY = 0f;

    [SerializeField]
    WallDirection wallDirection =
        WallDirection.North;

    [SerializeField] float wallExitRatio = .5f;

    [SerializeField] float repeatOffset = 84.857142f;
    [SerializeField] bool mirrorRepeat = true;

    [SerializeField] bool snap = false;
    [SerializeField] bool includeTargets = true;
    [SerializeField] bool includeWalls = false;

    [SerializeField] bool looping;
    [SerializeField] bool followPlayhead = true;

    [SerializeField] float loopStart = 14f;
    [SerializeField] float loopEnd = 23f;

    [SerializeField] float recordingCorrection = 0f;

    float cursor;
    float viewStart;
    float zoom = 160f;

    bool playing;
    bool wallBrushActive;

    double started;
    float startedAt;

    string status = "";

    Vector2 scroll;

    AudioClip waveformClip;
    float[] waveform;

    readonly HashSet<int> selected =
        new HashSet<int>();

    readonly List<WallEvent> clipboard =
        new List<WallEvent>();

    readonly Dictionary<GameObject, bool> targetCache =
        new Dictionary<GameObject, bool>();

    readonly Dictionary<int, Rect> markerRects =
        new Dictionary<int, Rect>();

    int dragging = -1;
    float dragOffset;

    float Beat => 60f / Mathf.Max(1f, bpm);
    float Step => Beat / 2f;
    float Lead => Beat * shotLeadBeats;

    float Length =>
        data && data.song
            ? data.song.length
            : 180f;

    WallEvent[] Events =>
        data && data.walls != null
            ? data.walls
            : Array.Empty<WallEvent>();

    const float AudioHeight = 80f;

    const float TargetLaneTop = 100f;
    const float TargetLaneBottom = 140f;

    const float WallLaneTop = 165f;
    const float WallRowHeight = 30f;

    const int WallRows = 5;

    const float TimelineHeight =
        WallLaneTop + WallRows * WallRowHeight + 5f;

    [MenuItem("Tools/Target Chart Editor")]
    static void Open()
    {
        GetWindow<TargetChartEditor>(
            "Music Chart Editor"
        );
    }

    void OnEnable()
    {
        minSize = new Vector2(650, 580);

        EditorApplication.update += Tick;
        Undo.undoRedoPerformed += OnUndo;
    }

    void OnDisable()
    {
        Stop();

        EditorApplication.update -= Tick;
        Undo.undoRedoPerformed -= OnUndo;
    }

    void OnUndo()
    {
        selected.Clear();
        dragging = -1;

        Repaint();
    }

    // =====================================================
    // EVENT CLASSIFICATION
    // =====================================================

    bool IsTargetPrefab(GameObject prefab)
    {
        if (!prefab)
            return false;

        if (targetCache.TryGetValue(
            prefab, out bool cached))
        {
            return cached;
        }

        bool result = false;

        foreach (var target in prefab
            .GetComponentsInChildren<MandatoryTarget>(true))
        {
            if (target.destroyObstacle)
            {
                result = true;
                break;
            }
        }

        // Standalone targets use trigger colliders.
        // A prefab with solid geometry is treated as a wall.
        if (result)
        {
            foreach (var collider in prefab
                .GetComponentsInChildren<Collider>(true))
            {
                if (!collider.isTrigger)
                {
                    result = false;
                    break;
                }
            }
        }

        targetCache[prefab] = result;

        return result;
    }

    bool IsTarget(WallEvent w)
    {
        return w != null &&
            IsTargetPrefab(w.wallPrefab);
    }

    float EventLead(WallEvent w)
    {
        if (!IsTarget(w))
            return 0f;

        // Read the actual timing-ring lead from the prefab.
        // Fall back to the editor's configured lead.
        var target = w.wallPrefab
            .GetComponentInChildren<MandatoryTarget>(true);

        if (target)
            return target.intendedShotLeadTime;

        return Lead;
    }

    float EventTime(WallEvent w)
    {
        return w.arrivalTime - EventLead(w);
    }

    float SpawnTime(WallEvent w)
    {
        return w.arrivalTime - w.travelTime;
    }

    float ExitTime(WallEvent w)
    {
        return w.arrivalTime +
            w.travelTime * wallExitRatio;
    }

    bool CanSelect(WallEvent w)
    {
        if (w == null || !w.wallPrefab)
            return false;

        return IsTarget(w)
            ? includeTargets
            : includeWalls;
    }

    float Quantize(float time)
    {
        if (snap)
        {
            time = beatOffset +
                Mathf.Round(
                    (time - beatOffset) / Step
                ) * Step;
        }

        return Mathf.Clamp(time, 0f, Length);
    }

    float ClampEventTime(float time, WallEvent w)
    {
        return Mathf.Clamp(
            time,
            0f,
            Mathf.Max(0f, Length - EventLead(w))
        );
    }

    static WallEvent Copy(WallEvent w)
    {
        return new WallEvent
        {
            wallPrefab = w.wallPrefab,
            direction = w.direction,
            arrivalTime = w.arrivalTime,
            travelTime = w.travelTime,
            horizontalOffset = w.horizontalOffset,
            verticalOffset = w.verticalOffset
        };
    }

    void Save(string label, WallEvent[] events)
    {
        if (!data)
            return;

        Undo.RecordObject(data, label);

        data.walls = events;

        EditorUtility.SetDirty(data);

        Repaint();
    }

    void DetectPrefabs()
    {
        targetCache.Clear();

        targetPrefab = null;
        wallPrefab = null;

        foreach (var w in Events)
        {
            if (w == null || !w.wallPrefab)
                continue;

            if (IsTarget(w))
            {
                if (!targetPrefab)
                {
                    targetPrefab = w.wallPrefab;
                    targetTravelTime = w.travelTime;
                }
            }
            else
            {
                if (!wallPrefab)
                {
                    wallPrefab = w.wallPrefab;
                    wallTravelTime = w.travelTime;
                }
            }

            if (targetPrefab && wallPrefab)
                break;
        }
    }

    // =====================================================
    // AUDIO PLAYBACK
    // =====================================================

    static Type AudioUtilType =>
        typeof(AudioImporter).Assembly.GetType(
            "UnityEditor.AudioUtil"
        );

    const BindingFlags AudioFlags =
        BindingFlags.Static |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    bool Preview(float time)
    {
        if (!data || !data.song)
            return false;

        try
        {
            var method = AudioUtilType?.GetMethod(
                "PlayPreviewClip",
                AudioFlags,
                null,
                new[]
                {
                    typeof(AudioClip),
                    typeof(int),
                    typeof(bool)
                },
                null
            );

            if (method == null)
                return false;

            int sample = Mathf.Clamp(
                Mathf.RoundToInt(
                    time * data.song.frequency
                ),
                0,
                data.song.samples - 1
            );

            method.Invoke(
                null,
                new object[]
                {
                    data.song,
                    sample,
                    false
                }
            );

            return true;
        }
        catch
        {
            return false;
        }
    }

    void Play()
    {
        if (!data || !data.song)
            return;

        if (looping &&
            (cursor < loopStart ||
             cursor >= loopEnd))
        {
            cursor = loopStart;
        }

        if (cursor >= Length)
            cursor = 0f;

        if (!Preview(cursor))
        {
            status =
                "Audio preview is unavailable " +
                "in this Unity version.";

            playing = false;
            return;
        }

        status = "";

        startedAt = cursor;
        started = EditorApplication.timeSinceStartup;

        playing = true;
    }

    void Stop()
    {
        if (!playing)
            return;

        cursor = Mathf.Clamp(
            CurrentTime(),
            0f,
            Length
        );

        playing = false;

        try
        {
            AudioUtilType?.GetMethod(
                "StopAllPreviewClips",
                AudioFlags
            )?.Invoke(null, null);
        }
        catch { }
    }

    float CurrentTime()
    {
        if (!playing)
            return cursor;

        return startedAt + (float)(
            EditorApplication.timeSinceStartup - started
        );
    }

    void Tick()
    {
        if (!playing)
            return;

        cursor = CurrentTime();

        if (looping &&
            loopEnd > loopStart &&
            cursor >= loopEnd)
        {
            Stop();

            cursor = loopStart;

            Play();
        }
        else if (cursor >= Length)
        {
            Stop();

            cursor = Length;
        }

        float visible = Mathf.Max(
            .1f,
            (position.width - 40f) / zoom
        );

        if (followPlayhead)
        {
            if (cursor > viewStart + visible * .85f ||
                cursor < viewStart)
            {
                viewStart = Mathf.Max(
                    0f,
                    cursor - visible * .2f
                );
            }
        }

        Repaint();
    }

    void Seek(float time)
    {
        bool resume = playing;

        Stop();

        cursor = Mathf.Clamp(
            time, 0f, Length
        );

        if (resume)
            Play();

        Repaint();
    }

    // =====================================================
    // CREATING OBSTACLES
    // =====================================================

    void AddTarget(float time)
    {
        if (!targetPrefab)
        {
            status =
                "Assign a standalone target prefab.";

            return;
        }

        if (!targetPrefab.GetComponent<MusicWall>() ||
            !IsTargetPrefab(targetPrefab))
        {
            status =
                "The target brush must be a standalone " +
                "target prefab with a root MusicWall.";

            return;
        }

        var w = new WallEvent
        {
            wallPrefab = targetPrefab,

            direction = WallDirection.North,

            travelTime = Mathf.Max(
                .01f, targetTravelTime
            ),

            horizontalOffset = -targetX,
            verticalOffset = targetY
        };

        w.arrivalTime =
            ClampEventTime(Quantize(time), w) +
            EventLead(w);

        var list = new List<WallEvent>(Events);

        list.Add(w);

        Save("Add target", list.ToArray());

        selected.Clear();
        selected.Add(list.Count - 1);

        wallBrushActive = false;
        status = "";
    }

    void AddWall(float time)
    {
        if (!wallPrefab)
        {
            status = "Assign a wall prefab.";
            return;
        }

        if (!wallPrefab.GetComponent<MusicWall>())
        {
            status =
                "The wall prefab needs a root MusicWall.";

            return;
        }

        if (IsTargetPrefab(wallPrefab))
        {
            status =
                "Use the target lane for standalone targets.";

            return;
        }

        var w = new WallEvent
        {
            wallPrefab = wallPrefab,

            direction = wallDirection,

            arrivalTime = Quantize(time),

            travelTime = Mathf.Max(
                .01f, wallTravelTime
            ),

            horizontalOffset = -wallX,
            verticalOffset = wallY
        };

        var list = new List<WallEvent>(Events);

        list.Add(w);

        Save("Add wall", list.ToArray());

        selected.Clear();
        selected.Add(list.Count - 1);

        wallBrushActive = true;
        status = "";
    }

    // =====================================================
    // SELECTION AND DELETION
    // =====================================================

    void DeleteSelected()
    {
        if (selected.Count == 0)
            return;

        var list = new List<WallEvent>();

        for (int i = 0; i < Events.Length; i++)
        {
            if (!selected.Contains(i))
                list.Add(Events[i]);
        }

        Save(
            "Delete selected obstacles",
            list.ToArray()
        );

        selected.Clear();
        dragging = -1;
    }

    void SelectAll()
    {
        selected.Clear();

        for (int i = 0; i < Events.Length; i++)
        {
            if (CanSelect(Events[i]))
                selected.Add(i);
        }

        Repaint();
    }

    void SelectLoop()
    {
        selected.Clear();

        for (int i = 0; i < Events.Length; i++)
        {
            var w = Events[i];

            if (!CanSelect(w))
                continue;

            float time = EventTime(w);

            if (time >= loopStart &&
                time < loopEnd)
            {
                selected.Add(i);
            }
        }

        Repaint();
    }

    void Nudge(float seconds)
    {
        if (selected.Count == 0)
            return;

        var list = (WallEvent[])Events.Clone();

        foreach (int i in selected)
        {
            if (i < 0 ||
                i >= list.Length ||
                list[i] == null)
            {
                continue;
            }

            var w = Copy(list[i]);

            float time =
                EventTime(w) + seconds;

            w.arrivalTime =
                ClampEventTime(time, w) +
                EventLead(w);

            list[i] = w;
        }

        Save("Nudge obstacles", list);
    }

    void SnapSelectedToHalfBeat()
    {
        if (selected.Count == 0)
            return;

        var list = (WallEvent[])Events.Clone();

        double step = Step;
        double offset = beatOffset;

        int snapped = 0;
        int skipped = 0;

        foreach (int i in selected)
        {
            if (i < 0 ||
                i >= list.Length ||
                list[i] == null ||
                !list[i].wallPrefab)
            {
                skipped++;
                continue;
            }

            var w = Copy(list[i]);

            float lead = EventLead(w);
            double maxTime = (double)Length - lead;

            // Find the first and last grid points within the song.
            double first = Math.Ceiling(-offset / step);
            double last = Math.Floor((maxTime - offset) / step);

            if (first > last)
            {
                skipped++;
                continue;
            }

            // Snap each event independently, regardless of the snap toggle.
            double index = Math.Round(
                ((double)EventTime(w) - offset) / step
            );

            index = Math.Max(first, Math.Min(last, index));

            float snappedTime = (float)(offset + index * step);

            // Targets use intended shooting time; walls use arrival time.
            w.arrivalTime = ClampEventTime(snappedTime, w) + lead;

            list[i] = w;
            snapped++;
        }

        if (snapped > 0)
            Save("Snap selected to half-beat", list);

        status = "Snapped " + snapped + " selected obstacles to half-beats.";

        if (skipped > 0)
            status += " Skipped " + skipped + " invalid or out-of-range obstacles.";

        Repaint();
    }

    // =====================================================
    // COPY AND PASTE
    // =====================================================

    void CopySelected()
    {
        clipboard.Clear();

        float earliest = float.PositiveInfinity;

        foreach (int i in selected)
        {
            if (i < 0 ||
                i >= Events.Length ||
                Events[i] == null)
            {
                continue;
            }

            earliest = Mathf.Min(
                earliest,
                EventTime(Events[i])
            );
        }

        foreach (int i in selected)
        {
            if (i < 0 ||
                i >= Events.Length ||
                Events[i] == null)
            {
                continue;
            }

            var w = Copy(Events[i]);

            w.arrivalTime =
                EventTime(w) - earliest;

            clipboard.Add(w);
        }

        status =
            "Copied " + clipboard.Count +
            " obstacles.";
    }

    void Paste()
    {
        if (clipboard.Count == 0)
            return;

        var list = new List<WallEvent>(Events);

        selected.Clear();

        float pasteTime = Quantize(cursor);

        foreach (var item in clipboard)
        {
            var w = Copy(item);

            w.arrivalTime =
                pasteTime +
                item.arrivalTime +
                EventLead(w);

            if (w.arrivalTime > Length ||
                EventTime(w) < 0f)
            {
                continue;
            }

            selected.Add(list.Count);
            list.Add(w);
        }

        Save("Paste obstacles", list.ToArray());
    }

    void DuplicateRepeat()
    {
        var list = new List<WallEvent>(Events);

        var newSelection = new List<int>();

        foreach (int i in selected)
        {
            if (i < 0 ||
                i >= Events.Length ||
                Events[i] == null)
            {
                continue;
            }

            var w = Copy(Events[i]);

            w.arrivalTime += repeatOffset;

            if (mirrorRepeat)
                w.horizontalOffset *= -1f;

            if (w.arrivalTime > Length ||
                EventTime(w) < 0f)
            {
                continue;
            }

            newSelection.Add(list.Count);
            list.Add(w);
        }

        Save(
            "Duplicate obstacles to repeat",
            list.ToArray()
        );

        selected.Clear();

        foreach (int i in newSelection)
            selected.Add(i);
    }

    // =====================================================
    // AUDIO WAVEFORM
    // =====================================================

    void BuildWaveform()
    {
        if (!data || !data.song)
            return;

        if (waveformClip == data.song)
            return;

        waveformClip = data.song;
        waveform = null;

        try
        {
            const int bins = 12000;

            int frames = Mathf.Min(
                512,
                waveformClip.samples
            );

            if (frames <= 0)
                return;

            float[] buffer =
                new float[
                    frames * waveformClip.channels
                ];

            float[] result = new float[bins];

            for (int i = 0; i < bins; i++)
            {
                int start = Mathf.RoundToInt(
                    (waveformClip.samples - frames) *
                    (i / (float)(bins - 1))
                );

                if (!waveformClip.GetData(
                    buffer, start))
                {
                    return;
                }

                float peak = 0f;

                foreach (float sample in buffer)
                {
                    peak = Mathf.Max(
                        peak,
                        Mathf.Abs(sample)
                    );
                }

                result[i] = peak;
            }

            waveform = result;
        }
        catch
        {
            waveform = null;
        }
    }

    // =====================================================
    // MAIN EDITOR WINDOW
    // =====================================================

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(
            scroll
        );

        EditorGUILayout.LabelField(
            "Music Chart Editor",
            EditorStyles.boldLabel
        );

        var newData = (MusicLevelData)
            EditorGUILayout.ObjectField(
                "Level data",
                data,
                typeof(MusicLevelData),
                false
            );

        if (newData != data)
        {
            Stop();

            data = newData;

            cursor = 0f;
            viewStart = 0f;

            selected.Clear();

            waveformClip = null;

            DetectPrefabs();
        }

        if (!data || !data.song)
        {
            EditorGUILayout.HelpBox(
                "Assign your generated MusicLevelData asset.",
                MessageType.Info
            );

            EditorGUILayout.EndScrollView();
            return;
        }

        DrawTimingSettings();

        DrawPlaybackControls();

        DrawLoopControls();

        DrawBrushes();

        DrawTimelineControls();

        DrawTimeline();

        DrawSelectionControls();

        DrawSpatialEditor();

        DrawSelectedProperties();

        if (!string.IsNullOrEmpty(status))
        {
            EditorGUILayout.HelpBox(
                status,
                MessageType.Info
            );
        }

        EditorGUILayout.HelpBox(
            "F: record target | G: record wall | " +
            "Space: play/pause\n" +
            "Click: add/select | Drag: move | " +
            "Right-click: delete\n" +
            "Shift-click: multi-select | " +
            "Arrows: nudge by 10 ms",
            MessageType.None
        );

        EditorGUILayout.EndScrollView();

        HandleKeys();
    }

    // =====================================================
    // SETTINGS
    // =====================================================

    void DrawTimingSettings()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            bpm = Mathf.Max(
                1f,
                EditorGUILayout.FloatField(
                    "BPM", bpm
                )
            );

            shotLeadBeats = Mathf.Max(
                0f,
                EditorGUILayout.FloatField(
                    "Fallback lead (beats)",
                    shotLeadBeats
                )
            );
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            snap = GUILayout.Toggle(
                snap,
                "Half-beat snap"
            );

            followPlayhead = GUILayout.Toggle(
                followPlayhead,
                "Follow playhead"
            );

            beatOffset = EditorGUILayout.FloatField(
                "Grid offset",
                beatOffset
            );
        }

        wallExitRatio = Mathf.Max(
            0f,
            EditorGUILayout.FloatField(
                "Exit / spawn distance",
                wallExitRatio
            )
        );
    }

    // =====================================================
    // PLAYBACK CONTROLS
    // =====================================================

    void DrawPlaybackControls()
    {
        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(
                playing ? "Pause" : "Play",
                GUILayout.Width(65)))
            {
                if (playing)
                    Stop();
                else
                    Play();
            }

            if (GUILayout.Button(
                "Restart",
                GUILayout.Width(65)))
            {
                Stop();

                cursor = 0f;
                viewStart = 0f;
            }

            if (GUILayout.Button(
                "Locate",
                GUILayout.Width(65)))
            {
                viewStart = Mathf.Max(
                    0f, cursor - 1f
                );
            }

            GUILayout.Label(
                cursor.ToString("F3") + " s"
            );

            if (GUILayout.Button("Save asset"))
            {
                AssetDatabase.SaveAssets();

                status = "Level asset saved.";
            }
        }

        float seek = EditorGUILayout.Slider(
            "Playhead",
            cursor,
            0f,
            Length
        );

        if (!Mathf.Approximately(seek, cursor))
            Seek(seek);

        recordingCorrection =
            EditorGUILayout.FloatField(
                "Recording correction (s)",
                recordingCorrection
            );
    }

    void DrawLoopControls()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            looping = GUILayout.Toggle(
                looping,
                "Loop section",
                GUILayout.Width(105)
            );

            loopStart =
                EditorGUILayout.FloatField(loopStart);

            loopEnd =
                EditorGUILayout.FloatField(loopEnd);

            loopStart = Mathf.Clamp(
                loopStart,
                0f,
                Mathf.Max(0f, Length - .1f)
            );

            loopEnd = Mathf.Clamp(
                loopEnd,
                loopStart + .1f,
                Length
            );
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Set start here"))
                loopStart = cursor;

            if (GUILayout.Button("Set end here"))
                loopEnd = cursor;

            if (GUILayout.Button("Go to loop"))
            {
                Seek(loopStart);

                viewStart = Mathf.Max(
                    0f, loopStart - .5f
                );
            }
        }
    }

    // =====================================================
    // PREFAB BRUSHES
    // =====================================================

    void DrawBrushes()
    {
        EditorGUILayout.Space();

        EditorGUILayout.LabelField(
            "Target brush — F",
            EditorStyles.boldLabel
        );

        targetPrefab = (GameObject)
            EditorGUILayout.ObjectField(
                "Target prefab",
                targetPrefab,
                typeof(GameObject),
                false
            );

        using (new EditorGUILayout.HorizontalScope())
        {
            targetX = EditorGUILayout.FloatField(
                "X", targetX
            );

            targetY = EditorGUILayout.FloatField(
                "Y", targetY
            );

            targetTravelTime = Mathf.Max(
                .01f,
                EditorGUILayout.FloatField(
                    "Travel",
                    targetTravelTime
                )
            );
        }

        EditorGUILayout.Space();

        EditorGUILayout.LabelField(
            "Wall brush — G",
            EditorStyles.boldLabel
        );

        wallPrefab = (GameObject)
            EditorGUILayout.ObjectField(
                "Wall prefab",
                wallPrefab,
                typeof(GameObject),
                false
            );

        DrawWallPalette();

        wallDirection = (WallDirection)
            EditorGUILayout.EnumPopup(
                "Direction",
                wallDirection
            );

        using (new EditorGUILayout.HorizontalScope())
        {
            wallX = EditorGUILayout.FloatField(
                "X", wallX
            );

            wallY = EditorGUILayout.FloatField(
                "Y", wallY
            );

            wallTravelTime = Mathf.Max(
                .01f,
                EditorGUILayout.FloatField(
                    "Travel",
                    wallTravelTime
                )
            );
        }
    }

    void DrawWallPalette()
    {
        var unique = new HashSet<GameObject>();

        var prefabs = new List<GameObject>();

        foreach (var w in Events)
        {
            if (w == null ||
                !w.wallPrefab ||
                IsTarget(w))
            {
                continue;
            }

            if (unique.Add(w.wallPrefab))
                prefabs.Add(w.wallPrefab);
        }

        prefabs.Sort(
            (a, b) =>
                string.Compare(
                    a.name,
                    b.name,
                    StringComparison.Ordinal
                )
        );

        const int columns = 4;

        for (
            int start = 0;
            start < prefabs.Count;
            start += columns
        )
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (
                    int i = start;
                    i < Mathf.Min(
                        start + columns,
                        prefabs.Count
                    );
                    i++
                )
                {
                    GameObject prefab = prefabs[i];

                    if (GUILayout.Toggle(
                        wallPrefab == prefab,
                        prefab.name,
                        EditorStyles.miniButton))
                    {
                        wallPrefab = prefab;
                    }
                }
            }
        }
    }

    // =====================================================
    // TIMELINE CONTROLS
    // =====================================================

    void DrawTimelineControls()
    {
        EditorGUILayout.Space();

        zoom = EditorGUILayout.Slider(
            "Timeline zoom",
            zoom,
            20f,
            1200f
        );

        float visible = Mathf.Max(
            .1f,
            (position.width - 40f) / zoom
        );

        viewStart = GUILayout.HorizontalScrollbar(
            Mathf.Clamp(
                viewStart,
                0f,
                Mathf.Max(0f, Length - visible)
            ),
            Mathf.Min(visible, Length),
            0f,
            Mathf.Max(Length, visible)
        );

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(
                "Red: targets",
                EditorStyles.miniLabel
            );

            GUILayout.Label(
                "Blue: walls",
                EditorStyles.miniLabel
            );

            GUILayout.Label(
                "Green: selected",
                EditorStyles.miniLabel
            );
        }
    }

    // =====================================================
    // TIMELINE
    // =====================================================

    void DrawTimeline()
    {
        BuildWaveform();

        markerRects.Clear();

        Rect area = GUILayoutUtility.GetRect(
            100f,
            TimelineHeight,
            GUILayout.ExpandWidth(true)
        );

        EditorGUI.DrawRect(
            area,
            new Color(.11f, .11f, .13f)
        );

        float end =
            viewStart + area.width / zoom;

        GUI.BeginClip(area);

        // Loop highlight.
        EditorGUI.DrawRect(
            new Rect(
                (loopStart - viewStart) * zoom,
                0,
                (loopEnd - loopStart) * zoom,
                area.height
            ),
            new Color(.2f, .4f, .7f, .12f)
        );

        // Target lane.
        EditorGUI.DrawRect(
            new Rect(
                0,
                TargetLaneTop,
                area.width,
                TargetLaneBottom - TargetLaneTop
            ),
            new Color(.4f, .1f, .1f, .12f)
        );

        // Wall lane.
        EditorGUI.DrawRect(
            new Rect(
                0,
                WallLaneTop,
                area.width,
                WallRows * WallRowHeight
            ),
            new Color(.1f, .2f, .4f, .15f)
        );

        DrawBeatGrid(area, end);

        DrawWaveform(area);

        GUI.Label(
            new Rect(5, 80, 200, 20),
            "TARGETS — SHOOTING TIMES",
            EditorStyles.boldLabel
        );

        GUI.Label(
            new Rect(5, 145, 200, 20),
            "WALLS — ARRIVAL TIMES",
            EditorStyles.boldLabel
        );

        DrawTargetMarkers(area);

        DrawWallMarkers(area, end);

        // Playhead.
        EditorGUI.DrawRect(
            new Rect(
                (cursor - viewStart) * zoom,
                0,
                2f,
                area.height
            ),
            Color.green
        );

        GUI.EndClip();

        HandleTimelineInput(area);
    }

    void DrawBeatGrid(Rect area, float end)
    {
        float grid = Step;

        while (grid * zoom < 10f)
            grid *= 2f;

        float first = beatOffset +
            Mathf.Ceil(
                (viewStart - beatOffset) / grid
            ) * grid;

        for (
            float time = first;
            time < end;
            time += grid
        )
        {
            float x =
                (time - viewStart) * zoom;

            float beatNumber =
                (time - beatOffset) / Beat;

            bool wholeBeat =
                Mathf.Abs(
                    beatNumber -
                    Mathf.Round(beatNumber)
                ) < .01f;

            EditorGUI.DrawRect(
                new Rect(x, 0, 1, area.height),
                new Color(
                    1f,
                    1f,
                    1f,
                    wholeBeat ? .25f : .1f
                )
            );

            if (wholeBeat && Beat * zoom >= 30f)
            {
                GUI.Label(
                    new Rect(x + 2, 0, 70, 18),
                    time.ToString("F2"),
                    EditorStyles.miniLabel
                );
            }
        }
    }

    void DrawWaveform(Rect area)
    {
        if (waveform == null)
            return;

        for (int x = 0; x < area.width; x++)
        {
            float time =
                viewStart + x / zoom;

            if (time > Length)
                break;

            int bin = Mathf.Clamp(
                (int)(
                    time / Length *
                    (waveform.Length - 1)
                ),
                0,
                waveform.Length - 1
            );

            float h = waveform[bin] * 24f;

            EditorGUI.DrawRect(
                new Rect(
                    x,
                    44f - h,
                    1f,
                    h * 2f
                ),
                new Color(.35f, .65f, .9f)
            );
        }
    }

    // =====================================================
    // TARGET MARKERS
    // =====================================================

    void DrawTargetMarkers(Rect area)
    {
        for (int i = 0; i < Events.Length; i++)
        {
            var w = Events[i];

            if (!IsTarget(w))
                continue;

            float time = EventTime(w);

            float x =
                (time - viewStart) * zoom;

            if (x < -10f ||
                x > area.width + 10f)
            {
                continue;
            }

            Rect marker = new Rect(
                x - 4f,
                TargetLaneTop + 4f,
                8f,
                32f
            );

            Color color = selected.Contains(i)
                ? new Color(.3f, 1f, .65f)
                : new Color(.95f, .25f, .3f);

            EditorGUI.DrawRect(marker, color);

            markerRects[i] = marker;

            GUI.Label(
                marker,
                new GUIContent(
                    "",
                    w.wallPrefab.name +
                    "\nShoot: " +
                    time.ToString("F3") +
                    "\nArrival: " +
                    w.arrivalTime.ToString("F3") +
                    "\nX: " +
                    (-w.horizontalOffset).ToString("F2") +
                    "\nY: " +
                    w.verticalOffset.ToString("F2")
                )
            );
        }
    }

    // =====================================================
    // WALL MARKERS
    // =====================================================

    void DrawWallMarkers(Rect area, float end)
    {
        var visible = new List<int>();

        for (int i = 0; i < Events.Length; i++)
        {
            var w = Events[i];

            if (w == null ||
                !w.wallPrefab ||
                IsTarget(w))
            {
                continue;
            }

            if (ExitTime(w) < viewStart ||
                SpawnTime(w) > end)
            {
                continue;
            }

            visible.Add(i);
        }

        visible.Sort(
            (a, b) =>
                SpawnTime(Events[a]).CompareTo(
                    SpawnTime(Events[b])
                )
        );

        float[] rowEnds = new float[WallRows];

        for (int r = 0; r < WallRows; r++)
            rowEnds[r] = float.NegativeInfinity;

        foreach (int i in visible)
        {
            var w = Events[i];

            float spawn = SpawnTime(w);
            float arrival = w.arrivalTime;
            float exit = ExitTime(w);

            int row = 0;

            for (int r = 1; r < WallRows; r++)
            {
                if (rowEnds[r] < rowEnds[row])
                    row = r;
            }

            rowEnds[row] = Mathf.Max(
                rowEnds[row],
                exit
            );

            float y =
                WallLaneTop +
                row * WallRowHeight;

            float spawnX =
                (spawn - viewStart) * zoom;

            float arrivalX =
                (arrival - viewStart) * zoom;

            float exitX =
                (exit - viewStart) * zoom;

            // Approaching portion.
            EditorGUI.DrawRect(
                new Rect(
                    spawnX,
                    y,
                    Mathf.Max(0f, arrivalX - spawnX),
                    25f
                ),
                new Color(.25f, .45f, .8f, .27f)
            );

            // Departing portion.
            EditorGUI.DrawRect(
                new Rect(
                    arrivalX,
                    y,
                    Mathf.Max(0f, exitX - arrivalX),
                    25f
                ),
                new Color(.25f, .45f, .8f, .12f)
            );

            Rect marker = new Rect(
                arrivalX - 4f,
                y,
                8f,
                25f
            );

            EditorGUI.DrawRect(
                marker,
                selected.Contains(i)
                    ? new Color(.3f, 1f, .65f)
                    : new Color(.35f, .65f, 1f)
            );

            markerRects[i] = marker;

            float labelX = Mathf.Max(
                2f, spawnX + 3f
            );

            Rect labelRect = new Rect(
                labelX,
                y + 2f,
                Mathf.Max(0f, exitX - labelX),
                22f
            );

            GUI.Label(
                labelRect,
                new GUIContent(
                    w.wallPrefab.name,
                    w.wallPrefab.name +
                    "\nSpawn: " +
                    spawn.ToString("F3") +
                    "\nArrival: " +
                    arrival.ToString("F3") +
                    "\nExit: " +
                    exit.ToString("F3") +
                    "\nDirection: " +
                    w.direction +
                    "\nHorizontal offset: " +
                    w.horizontalOffset.ToString("F2")
                ),
                EditorStyles.miniLabel
            );
        }
    }

    // =====================================================
    // TIMELINE INTERACTION
    // =====================================================

    void HandleTimelineInput(Rect area)
    {
        Event e = Event.current;

        if (e.type == EventType.MouseUp &&
            dragging >= 0)
        {
            dragging = -1;

            e.Use();
            return;
        }

        if (e.type == EventType.MouseDrag &&
            dragging >= 0 &&
            dragging < Events.Length)
        {
            float time =
                viewStart +
                (e.mousePosition.x - area.x) / zoom +
                dragOffset;

            var list =
                (WallEvent[])Events.Clone();

            var w = Copy(list[dragging]);

            w.arrivalTime =
                ClampEventTime(
                    Quantize(time), w
                ) + EventLead(w);

            list[dragging] = w;

            Save("Drag obstacle", list);

            e.Use();
            return;
        }

        if (e.type != EventType.MouseDown ||
            !area.Contains(e.mousePosition))
        {
            return;
        }

        GUI.FocusControl(null);

        Vector2 local =
            e.mousePosition - area.position;

        float timeAtMouse =
            viewStart + local.x / zoom;

        // Audio lane: seek.
        if (local.y < AudioHeight)
        {
            Seek(timeAtMouse);

            e.Use();
            return;
        }

        bool targetLane =
            local.y >= TargetLaneTop &&
            local.y <= TargetLaneBottom;

        bool wallLane =
            local.y >= WallLaneTop &&
            local.y <= TimelineHeight;

        if (!targetLane && !wallLane)
            return;

        int hit = -1;
        float closest = float.PositiveInfinity;

        // Use both X and Y to distinguish wall rows.
        foreach (var item in markerRects)
        {
            int index = item.Key;
            Rect marker = item.Value;

            Rect expanded = new Rect(
                marker.x - 4f,
                marker.y - 2f,
                marker.width + 8f,
                marker.height + 4f
            );

            if (!expanded.Contains(local))
                continue;

            float distance =
                Vector2.Distance(
                    marker.center,
                    local
                );

            if (distance < closest)
            {
                closest = distance;
                hit = index;
            }
        }

        if (hit >= 0)
        {
            if (e.button == 1)
            {
                selected.Clear();
                selected.Add(hit);

                DeleteSelected();
            }
            else if (e.button == 0)
            {
                if (!e.shift)
                {
                    selected.Clear();
                    selected.Add(hit);
                }
                else
                {
                    if (!selected.Add(hit))
                        selected.Remove(hit);
                }

                wallBrushActive =
                    !IsTarget(Events[hit]);

                if (!e.shift)
                {
                    dragging = hit;

                    dragOffset =
                        EventTime(Events[hit]) -
                        timeAtMouse;
                }
            }
        }
        else if (e.button == 0)
        {
            if (targetLane)
                AddTarget(timeAtMouse);
            else
                AddWall(timeAtMouse);
        }

        e.Use();
        Repaint();
    }

    // =====================================================
    // SELECTION CONTROLS
    // =====================================================

    void DrawSelectionControls()
    {
        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("Bulk selection:");

            includeTargets = GUILayout.Toggle(
                includeTargets,
                "Targets"
            );

            includeWalls = GUILayout.Toggle(
                includeWalls,
                "Walls"
            );
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Select all"))
                SelectAll();

            if (GUILayout.Button("Select loop"))
                SelectLoop();

            if (GUILayout.Button("Deselect"))
                selected.Clear();

            if (GUILayout.Button("Delete"))
                DeleteSelected();

            if (GUILayout.Button("Copy"))
                CopySelected();

            if (GUILayout.Button("Paste"))
                Paste();

            GUILayout.Label(
                selected.Count + " selected"
            );
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("-10 ms"))
                Nudge(-.01f);

            if (GUILayout.Button("+10 ms"))
                Nudge(.01f);

            if (GUILayout.Button("-1/2 beat"))
                Nudge(-Step);

            if (GUILayout.Button("+1/2 beat"))
                Nudge(Step);
        }

        using (new EditorGUI.DisabledScope(selected.Count == 0))
        {
            if (GUILayout.Button("Snap selected to nearest 1/2 beat"))
                SnapSelectedToHalfBeat();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            repeatOffset =
                EditorGUILayout.FloatField(
                    "Repeat offset",
                    repeatOffset
                );

            mirrorRepeat = GUILayout.Toggle(
                mirrorRepeat,
                "Mirror"
            );

            if (GUILayout.Button("Duplicate to repeat"))
                DuplicateRepeat();
        }
    }

    // =====================================================
    // SPATIAL EDITOR
    // =====================================================

    void DrawSpatialEditor()
    {
        EditorGUILayout.Space();

        EditorGUILayout.LabelField(
            "Spatial positioning",
            EditorStyles.boldLabel
        );

        wallBrushActive =
            GUILayout.Toolbar(
                wallBrushActive ? 1 : 0,
                new[] { "Target brush", "Wall brush" }
            ) == 1;

        Rect area = GUILayoutUtility.GetRect(
            200f,
            180f,
            GUILayout.ExpandWidth(true)
        );

        EditorGUI.DrawRect(
            area,
            new Color(.12f, .13f, .16f)
        );

        const float maxX = 8f;
        const float maxY = 10f;

        // Vertical grid.
        for (int x = -8; x <= 8; x++)
        {
            float px =
                area.x +
                (x + maxX) /
                (2f * maxX) * area.width;

            EditorGUI.DrawRect(
                new Rect(
                    px,
                    area.y,
                    1f,
                    area.height
                ),
                new Color(
                    1f, 1f, 1f,
                    x == 0 ? .35f : .07f
                )
            );
        }

        // Horizontal grid.
        for (int y = 0; y <= 10; y++)
        {
            float py =
                area.yMax -
                y / maxY * area.height;

            EditorGUI.DrawRect(
                new Rect(
                    area.x,
                    py,
                    area.width,
                    1f
                ),
                new Color(1f, 1f, 1f, .1f)
            );
        }

        // Nearby and selected obstacles.
        for (int i = 0; i < Events.Length; i++)
        {
            var w = Events[i];

            if (w == null || !w.wallPrefab)
                continue;

            bool isSelected = selected.Contains(i);

            if (!isSelected &&
                Mathf.Abs(
                    EventTime(w) - cursor
                ) > 1f)
            {
                continue;
            }

            float x = area.x +
                (-w.horizontalOffset + maxX) /
                (2f * maxX) * area.width;

            float y = area.yMax -
                w.verticalOffset /
                maxY * area.height;

            Color color = isSelected
                ? Color.green
                : IsTarget(w)
                    ? new Color(.9f, .2f, .3f, .6f)
                    : new Color(.3f, .6f, 1f, .6f);

            float size = IsTarget(w) ? 10f : 14f;

            EditorGUI.DrawRect(
                new Rect(
                    x - size / 2f,
                    y - size / 2f,
                    size,
                    size
                ),
                color
            );
        }

        float brushX =
            wallBrushActive ? wallX : targetX;

        float brushY =
            wallBrushActive ? wallY : targetY;

        float bx = area.x +
            (brushX + maxX) /
            (2f * maxX) * area.width;

        float by = area.yMax -
            brushY / maxY * area.height;

        EditorGUI.DrawRect(
            new Rect(bx - 7f, by - 1f, 14f, 2f),
            Color.white
        );

        EditorGUI.DrawRect(
            new Rect(bx - 1f, by - 7f, 2f, 14f),
            Color.white
        );

        Event e = Event.current;

        if (e.type == EventType.MouseDown &&
            e.button == 0 &&
            area.Contains(e.mousePosition))
        {
            float newX =
                (e.mousePosition.x - area.x) /
                area.width * 16f - 8f;

            float newY =
                (area.yMax - e.mousePosition.y) /
                area.height * maxY;

            if (wallBrushActive)
            {
                wallX = newX;
                wallY = newY;
            }
            else
            {
                targetX = newX;
                targetY = newY;
            }

            if (selected.Count == 1)
            {
                foreach (int i in selected)
                {
                    if (i < 0 ||
                        i >= Events.Length ||
                        Events[i] == null)
                    {
                        continue;
                    }

                    var list =
                        (WallEvent[])Events.Clone();

                    var w = Copy(list[i]);

                    w.horizontalOffset = -newX;
                    w.verticalOffset = newY;

                    list[i] = w;

                    Save(
                        "Position obstacle",
                        list
                    );
                }
            }

            e.Use();
            Repaint();
        }

        EditorGUILayout.HelpBox(
            "Click the grid to position the selected " +
            "obstacle, or set the active brush position. " +
            "Blue markers represent wall offsets, not " +
            "their complete geometry.",
            MessageType.None
        );
    }

    // =====================================================
    // INDIVIDUAL OBSTACLE PROPERTIES
    // =====================================================

    void DrawSelectedProperties()
    {
        if (selected.Count != 1)
            return;

        foreach (int i in selected)
        {
            if (i < 0 ||
                i >= Events.Length ||
                Events[i] == null)
            {
                return;
            }

            var w = Copy(Events[i]);

            bool isTarget = IsTarget(w);

            EditorGUILayout.Space();

            EditorGUILayout.LabelField(
                isTarget
                    ? "Selected target"
                    : "Selected wall",
                EditorStyles.boldLabel
            );

            EditorGUI.BeginChangeCheck();

            float time = EditorGUILayout.FloatField(
                isTarget
                    ? "Intended shooting time"
                    : "Wall arrival time",
                EventTime(w)
            );

            GameObject newPrefab = (GameObject)
                EditorGUILayout.ObjectField(
                    "Prefab",
                    w.wallPrefab,
                    typeof(GameObject),
                    false
                );

            if (newPrefab &&
                newPrefab.GetComponent<MusicWall>())
            {
                w.wallPrefab = newPrefab;
            }

            w.direction = (WallDirection)
                EditorGUILayout.EnumPopup(
                    "Direction",
                    w.direction
                );

            float x = EditorGUILayout.FloatField(
                "Horizontal position",
                -w.horizontalOffset
            );

            float y = EditorGUILayout.FloatField(
                "Vertical offset",
                w.verticalOffset
            );

            float travel = EditorGUILayout.FloatField(
                "Travel time",
                w.travelTime
            );

            if (EditorGUI.EndChangeCheck())
            {
                w.arrivalTime =
                    ClampEventTime(time, w) +
                    EventLead(w);

                w.horizontalOffset = -x;
                w.verticalOffset = y;

                w.travelTime =
                    Mathf.Max(.01f, travel);

                var list =
                    (WallEvent[])Events.Clone();

                list[i] = w;

                Save("Edit obstacle", list);
            }

            EditorGUILayout.LabelField(
                "Physical arrival",
                w.arrivalTime.ToString("F3") + " s"
            );

            EditorGUILayout.LabelField(
                "Spawn time",
                SpawnTime(w).ToString("F3") + " s"
            );

            EditorGUILayout.LabelField(
                "Exit time",
                ExitTime(w).ToString("F3") + " s"
            );

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Seek to obstacle"))
                {
                    Seek(EventTime(w));
                }

                if (GUILayout.Button("Use as brush"))
                {
                    if (IsTarget(w))
                    {
                        targetPrefab = w.wallPrefab;
                        targetTravelTime = w.travelTime;

                        targetX = -w.horizontalOffset;
                        targetY = w.verticalOffset;

                        wallBrushActive = false;
                    }
                    else
                    {
                        wallPrefab = w.wallPrefab;
                        wallTravelTime = w.travelTime;

                        wallX = -w.horizontalOffset;
                        wallY = w.verticalOffset;

                        wallDirection = w.direction;

                        wallBrushActive = true;
                    }
                }
            }

            break;
        }
    }

    // =====================================================
    // KEYBOARD SHORTCUTS
    // =====================================================

    void HandleKeys()
    {
        if (!data)
            return;

        Event e = Event.current;

        if (e.type != EventType.KeyDown ||
            EditorGUIUtility.editingTextField)
        {
            return;
        }

        bool modifier = e.control || e.command;

        if (modifier && e.keyCode == KeyCode.C)
        {
            CopySelected();
        }
        else if (modifier && e.keyCode == KeyCode.V)
        {
            Paste();
        }
        else if (modifier && e.keyCode == KeyCode.A)
        {
            SelectAll();
        }
        else if (modifier && e.keyCode == KeyCode.S)
        {
            AssetDatabase.SaveAssets();

            status = "Level asset saved.";
        }
        else if (e.keyCode == KeyCode.Space)
        {
            if (playing)
                Stop();
            else
                Play();
        }
        else if (e.keyCode == KeyCode.F)
        {
            AddTarget(
                CurrentTime() - recordingCorrection
            );
        }
        else if (e.keyCode == KeyCode.G)
        {
            AddWall(
                CurrentTime() - recordingCorrection
            );
        }
        else if (e.keyCode == KeyCode.Delete ||
                 e.keyCode == KeyCode.Backspace)
        {
            DeleteSelected();
        }
        else if (e.keyCode == KeyCode.LeftArrow)
        {
            Nudge(e.shift ? -Step : -.01f);
        }
        else if (e.keyCode == KeyCode.RightArrow)
        {
            Nudge(e.shift ? Step : .01f);
        }
        else if (e.keyCode == KeyCode.Escape)
        {
            selected.Clear();
        }
        else
        {
            return;
        }

        e.Use();
        Repaint();
    }
}