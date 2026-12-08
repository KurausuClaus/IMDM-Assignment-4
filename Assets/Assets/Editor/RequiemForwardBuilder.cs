using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Assets/Editor/RequiemForwardBuilder.cs
public class RequiemForwardBuilder : EditorWindow
{
    const float Beat = 60f / 140f;
    const float Repeat = 84.857142f;
    const float ShotLead = 3f * Beat;
    [SerializeField] MusicLevelData source;
    [SerializeField] MusicLevelManager manager;
    [SerializeField] WallScheduler scheduler;
    [SerializeField] BoxCollider arena;
    [SerializeField] float width = 16f, depth = 4f;
    [SerializeField] float wallSpeed = 10f, targetSpeed = 12f;
    [SerializeField] float chartOffset = 0f;
    [SerializeField] bool assignToScene = true;
    [SerializeField] bool resizeArena = false;
    Vector2 scroll;
    string folder;
    Material solid, locked, red;
    Dictionary<string, GameObject> prefabs;

    struct Cue
    {
        public float t, x, y;
        public string kind;
        public Cue(float t, string kind, float x, float y)
        { this.t = t; this.kind = kind; this.x = x; this.y = y; }
    }
    // Times selected from bass or midrange spectral flux in the supplied MP3.
    // Target times are selected from measured spectral-flux peaks; heights use spectral brightness, not pitch transcription.
    static readonly Cue[] First = {
        new Cue(1.995f, "Slit", 0f, 0f),
        new Cue(3.342f, "Slit", -2f, 0f),
        new Cue(4.560f, "Slit", -4f, 0f),
        new Cue(5.807f, "Slit", -2f, 0f),
        new Cue(7.094f, "Slit", 0f, 0f),
        new Cue(8.391f, "Slit", 2f, 0f),
        new Cue(9.658f, "Slit", 4f, 0f),
        new Cue(10.945f, "Slit", 2f, 0f),
        new Cue(12.262f, "Slit", 0f, 0f),
        new Cue(15.001f, "Target", -6.00f, 3.88f),
        new Cue(15.430f, "Target", -4.28f, 3.95f),
        new Cue(15.859f, "Target", -0.05f, 3.87f),
        new Cue(16.073f, "Target", 2.26f, 4.00f),
        new Cue(16.502f, "Target", 5.53f, 3.81f),
        new Cue(16.932f, "Target", 5.56f, 3.79f),
        new Cue(17.351f, "Target", 2.42f, 3.87f),
        new Cue(17.570f, "Target", 0.08f, 3.90f),
        new Cue(17.790f, "Target", -2.27f, 3.82f),
        new Cue(18.219f, "Target", -5.54f, 3.84f),
        new Cue(18.433f, "Target", -6.00f, 3.88f),
        new Cue(18.857f, "Target", -4.29f, 3.77f),
        new Cue(19.082f, "Target", -2.25f, 3.77f),
        new Cue(19.501f, "Target", 2.24f, 3.91f),
        new Cue(19.930f, "Target", 5.52f, 3.90f),
        new Cue(20.149f, "Target", 6.00f, 3.83f),
        new Cue(20.364f, "Target", 5.54f, 3.84f),
        new Cue(20.783f, "Target", 2.39f, 3.97f),
        new Cue(21.002f, "Target", 0.04f, 3.75f),
        new Cue(21.217f, "Target", -2.26f, 3.81f),
        new Cue(21.431f, "Target", -4.22f, 3.84f),
        new Cue(21.646f, "Target", -5.53f, 3.90f),
        new Cue(24.045f, "Slit", 0f, 0f),
        new Cue(25.402f, "Slit", 2f, 0f),
        new Cue(26.679f, "Hurdle", 0f, 0f),
        new Cue(27.867f, "Slit", 2f, 0f),
        new Cue(29.204f, "Slit", 0f, 0f),
        new Cue(30.471f, "Slit", -2f, 0f),
        new Cue(31.828f, "Hurdle", 0f, 0f),
        new Cue(33.105f, "Slit", -2f, 0f),
        new Cue(34.252f, "Slit", 0f, 0f),
        new Cue(35.619f, "Slit", 2f, 0f),
        new Cue(37.929f, "Target", -6.00f, 3.71f),
        new Cue(38.358f, "Target", -4.28f, 3.76f),
        new Cue(38.787f, "Target", -0.05f, 3.61f),
        new Cue(39.141f, "Target", 3.59f, 3.81f),
        new Cue(39.645f, "Target", 6.00f, 3.67f),
        new Cue(40.074f, "Target", 4.27f, 3.70f),
        new Cue(40.293f, "Target", 2.27f, 3.68f),
        new Cue(40.717f, "Target", -2.27f, 3.65f),
        new Cue(41.141f, "Target", -5.51f, 3.70f),
        new Cue(41.356f, "Target", -6.00f, 3.71f),
        new Cue(41.790f, "Target", -4.25f, 3.75f),
        new Cue(42.219f, "Target", -0.01f, 3.86f),
        new Cue(42.434f, "Target", 2.29f, 3.75f),
        new Cue(42.863f, "Target", 5.54f, 3.66f),
        new Cue(43.287f, "Target", 5.56f, 3.63f),
        new Cue(43.501f, "Target", 4.28f, 3.63f),
        new Cue(43.840f, "Target", 1.02f, 3.67f),
        new Cue(44.145f, "Target", -2.26f, 3.49f),
        new Cue(44.574f, "Target", -5.53f, 3.73f),
        new Cue(44.793f, "Target", -6.00f, 3.86f),
        new Cue(45.013f, "Target", -5.51f, 3.71f),
        new Cue(45.422f, "Target", -2.42f, 3.71f),
        new Cue(45.646f, "Target", -0.02f, 3.81f),
        new Cue(45.861f, "Target", 2.28f, 3.44f),
        new Cue(46.290f, "Target", 5.54f, 3.90f),
        new Cue(46.509f, "Target", 6.00f, 3.70f),
        new Cue(48.929f, "Slit", 0f, 0f),
        new Cue(50.356f, "Slit", -2f, 0f),
        new Cue(51.443f, "RaisedGate", -4f, 0f),
        new Cue(52.740f, "Slit", -2f, 0f),
        new Cue(54.237f, "Slit", 0f, 0f),
        new Cue(55.504f, "Slit", 2f, 0f),
        new Cue(56.791f, "RaisedGate", 4f, 0f),
        new Cue(57.878f, "Slit", 2f, 0f),
        new Cue(59.225f, "Slit", 0f, 0f),
        new Cue(61.929f, "Target", -6.00f, 3.62f),
        new Cue(62.578f, "Target", -2.24f, 3.50f),
        new Cue(63.007f, "Target", 2.36f, 3.74f),
        new Cue(63.226f, "Target", 4.33f, 3.68f),
        new Cue(63.441f, "Target", 5.59f, 3.57f),
        new Cue(63.655f, "Target", 6.00f, 3.54f),
        new Cue(63.870f, "Target", 5.49f, 3.74f),
        new Cue(64.214f, "Target", 3.01f, 3.77f),
        new Cue(64.483f, "Target", 0.19f, 3.82f),
        new Cue(64.718f, "Target", -2.33f, 3.69f),
        new Cue(64.932f, "Target", -4.27f, 3.79f),
        new Cue(65.152f, "Target", -5.58f, 3.83f),
        new Cue(65.571f, "Target", -5.55f, 3.69f),
        new Cue(65.900f, "Target", -3.27f, 3.71f),
        new Cue(66.439f, "Target", 2.40f, 3.74f),
        new Cue(66.868f, "Target", 5.59f, 3.74f),
        new Cue(67.088f, "Target", 6.00f, 3.51f),
        new Cue(69.981f, "Slit", 0f, 0f),
        new Cue(71.168f, "Slit", 2f, 0f),
        new Cue(72.665f, "TwinGate", 0f, 0f),
        new Cue(73.952f, "Slit", 2f, 0f),
        new Cue(75.139f, "LockedGate", 0f, 0f),
        new Cue(76.317f, "Slit", -2f, 0f),
        new Cue(77.594f, "TwinGate", 0f, 0f),
        new Cue(79.000f, "Slit", -2f, 0f),
        new Cue(80.268f, "Slit", 0f, 0f),
        new Cue(81.455f, "Slit", 2f, 0f),
        new Cue(82.812f, "Slit", 4f, 0f),
    };

    [MenuItem("Tools/Build Forward Requiem Level")]
    static void Open() => GetWindow<RequiemForwardBuilder>("Forward Requiem");

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("Creates a new prefab library and fixed chart for the supplied 198.16-second Requiem recording. Every obstacle arrives from North (+Z). Existing assets are untouched.", MessageType.Info);
        source = (MusicLevelData)EditorGUILayout.ObjectField("Source level (song)",source,typeof(MusicLevelData),false);
        manager = (MusicLevelManager)EditorGUILayout.ObjectField("Scene music manager",manager,typeof(MusicLevelManager),true);
        scheduler = (WallScheduler)EditorGUILayout.ObjectField("Scene wall scheduler",scheduler,typeof(WallScheduler),true);
        if (GUILayout.Button("Find scene manager and scheduler"))
        {
            manager = FindObjectOfType<MusicLevelManager>();
            scheduler = FindObjectOfType<WallScheduler>();
            if (!source && manager) source = manager.levelData;
        }
        wallSpeed = EditorGUILayout.FloatField("Wall speed (units/s)",wallSpeed);
        targetSpeed = EditorGUILayout.FloatField("Target speed (units/s)",targetSpeed);
        chartOffset = EditorGUILayout.FloatField("Global timing correction (s)",chartOffset);
        assignToScene = EditorGUILayout.Toggle("Assign new chart to manager",assignToScene);
        resizeArena = EditorGUILayout.Toggle("Resize platform in this scene",resizeArena);
        if (resizeArena)
        {
            arena = (BoxCollider)EditorGUILayout.ObjectField("Platform BoxCollider",arena,typeof(BoxCollider),true);
            width = EditorGUILayout.FloatField("Platform width (X)",width);
            depth = EditorGUILayout.FloatField("Platform depth (Z)",depth);
            EditorGUILayout.HelpBox("Use an axis-aligned cube platform, not a prefab asset. Preserves height and center of the collider, and moves the hit point to its top center. Scene changes support Undo; save scene after reviewing.",MessageType.Warning);
        }
        if (GUILayout.Button("Build prefabs + generate chart",GUILayout.Height(36)))
        {
            try { Build(); }
            catch(Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("Build failed",ex.Message,"OK"); }
        }
        EditorGUILayout.EndScrollView();
    }

    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Exit Play Mode first.");
        if (!source || !source.song) throw new Exception("Assign a MusicLevelData asset containing Requiem.");
        if (Mathf.Abs(source.song.length - 198.165f) > 1f) throw new Exception("This chart is for the uploaded 198.16-second recording.");
        if (!scheduler || scheduler.spawnDistance <= 0 || scheduler.exitDistance <= 0) throw new Exception("Assign the scene WallScheduler with positive spawn and exit distances.");
        if (wallSpeed <= 0 || targetSpeed <= 0 || scheduler.spawnDistance / targetSpeed <= ShotLead) throw new Exception("Invalid speeds: targets must spawn before their intended shot time.");
        if (assignToScene && !manager) throw new Exception("Assign the scene music manager or disable automatic assignment.");
        if (assignToScene && scheduler.musicManager != manager) throw new Exception("Scheduler and selected manager must reference the same manager.");
        if (resizeArena) ValidateArena();
        // Check timing ring API before generating anything.
        var probe = new GameObject("Temporary ring validation");
        try {
            var mt = probe.AddComponent<MandatoryTarget>();
            if (new SerializedObject(mt).FindProperty("intendedShotLeadTime") == null)
                throw new Exception("Install the MandatoryTarget.cs version with the timing ring first.");
        } finally { DestroyImmediate(probe); }
        folder = AssetDatabase.GenerateUniqueAssetPath("Assets/RequiemForward");
        AssetDatabase.CreateFolder("Assets",folder.Substring("Assets/".Length));
        prefabs = new Dictionary<string,GameObject>();
        solid = Mat("Wall",new Color(.16f,.33f,.55f));
        locked = Mat("Locked",new Color(.95f,.40f,.12f));
        red = Mat("Target",new Color(1f,.15f,.2f));
        BuildPrefabs();
        var events = new List<WallEvent>();
        for(int loop=0;loop<2;loop++)
        {
            foreach(var c in First)
            {
                string kind = c.kind;
                float x = loop==0 ? c.x : -c.x;
                // Preserve timing and recognizable patterns; vary the second pass.
                if(loop==1 && kind=="Slit" && Mathf.Abs(x)<.01f && c.t>24 && c.t<36) kind="Doorway";
                if(loop==1 && kind=="TwinGate") kind="ThreeGate";
                Add(events,kind,c.t + loop*Repeat,x,c.y);
            }
        }
        Add(events,"Slit",171.43f,-2,0);
        Add(events,"Doorway",174.86f,0,0);
        Add(events,"Slit",178.29f,2,0);
        Add(events,"Target",181.71f,-4,1);
        Add(events,"Target",183.43f,4,1);
        events.Sort((a,b)=>a.arrivalTime.CompareTo(b.arrivalTime));
        var result = CreateInstance<MusicLevelData>();
        result.song=source.song; result.walls=events.ToArray();
        AssetDatabase.CreateAsset(result,folder+"/Requiem_Forward.asset");
        AssetDatabase.SaveAssets();
        if(resizeArena) ResizeArena();
        if(assignToScene)
        {
            Undo.RecordObject(manager,"Assign forward Requiem chart");
            manager.levelData=result;
            PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }
        Selection.activeObject=result; EditorGUIUtility.PingObject(result);
        EditorUtility.DisplayDialog("Forward Requiem built",events.Count+" events and "+prefabs.Count+" prefabs created in "+folder+". Review the arena and hit point, then Play. Save the scene if you want to keep scene changes.","OK");
    }

    void ValidateArena()
    {
        if(!arena || !arena.gameObject.scene.IsValid() || EditorUtility.IsPersistent(arena)) throw new Exception("Assign the platform BoxCollider from the scene.");
        if(width<=0 || width>16 || depth<=0 || !scheduler.hitPoint) throw new Exception("Use positive dimensions, width at most 16, and an assigned hit point.");
        if(Quaternion.Angle(arena.transform.rotation,Quaternion.identity)>.1f) throw new Exception("Automatic resize requires a world-axis-aligned platform.");
        if(arena.bounds.size.x<.001f || arena.bounds.size.z<.001f) throw new Exception("Platform collider is disabled or has invalid dimensions.");
        if(scheduler.hitPoint.IsChildOf(arena.transform)) throw new Exception("Move the hit point outside the platform hierarchy before automatic resize.");
    }
    void ResizeArena()
    {
        Transform tr=arena.transform;
        Vector3 oldCenter=arena.bounds.center;
        Undo.RecordObject(tr,"Resize music arena");
        Vector3 s=tr.localScale;
        s.x*=width/arena.bounds.size.x; s.z*=depth/arena.bounds.size.z;
        tr.localScale=s;
        tr.position += oldCenter-tr.TransformPoint(arena.center);
        PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
        Undo.RecordObject(scheduler.hitPoint,"Center music hit point");
        scheduler.hitPoint.position=tr.TransformPoint(arena.center)+Vector3.up*(Mathf.Abs(tr.lossyScale.y)*arena.size.y*.5f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(scheduler.hitPoint);
        EditorSceneManager.MarkSceneDirty(tr.gameObject.scene);
        EditorSceneManager.MarkSceneDirty(scheduler.hitPoint.gameObject.scene);
    }

    void Add(List<WallEvent> events,string kind,float time,float x,float y)
    {
        bool shot=kind=="Target";
        float arrival=time+chartOffset+(shot?ShotLead:0);
        if(arrival<0 || arrival>=source.song.length) return;
        events.Add(new WallEvent { wallPrefab=prefabs[kind], direction=WallDirection.North,
            arrivalTime=arrival, travelTime=scheduler.spawnDistance/(shot?targetSpeed:wallSpeed),
            // North travels toward -Z, so local +X is world -X.
            horizontalOffset=-x, verticalOffset=y });
    }

    void BuildPrefabs()
    {
        Save("Slit",r=>Gate(r,0,3,0,10));
        Save("Doorway",r=>Gate(r,0,3.2f,0,3.8f));
        Save("RaisedGate",r=>Gate(r,0,3.8f,1.8f,6.5f));
        Save("Hurdle",r=>Block(r,"Hurdle",0,1.1f,0,28,2.2f,1));
        Save("TwinGate",r=>MultiGate(r,new[]{-3f,3f},3.2f));
        Save("ThreeGate",r=>MultiGate(r,new[]{-5f,0f,5f},3f));
        Save("LeftGate",r=>Gate(r,-5,3.2f,0,10));
        Save("RightGate",r=>Gate(r,5,3.2f,0,10));
        Save("LowCeiling",r=>Block(r,"Ceiling",0,6.5f,0,28,7,1));
        Save("DoubleHurdle",r=> {Block(r,"First",0,1,5,28,2,1);Block(r,"Second",0,1,0,28,2,1);});
        Save("LockedGate",r=> {
            Gate(r,0,3.5f,0,10);
            var g=Block(r,"Lock",0,5,0,3.5f,10,1,locked);
            var m=Ball(r,"Switch",new Vector3(0,2.5f,1.3f),1.2f,false,false);
            m.deactivateOnHit=new[]{g};
        });
        Save("DestructibleWall",r=> {
            Block(r,"Wall",0,5,0,28,10,1,locked);
            Ball(r,"Switch",new Vector3(0,2.5f,1.3f),1.3f,false,true);
        });
        Save("Target",r=>Ball(r,"Target",new Vector3(0,2,0),1.25f,true,true));
        // Extra manually placeable set piece, omitted from default chart until tested.
        Save("Stairs",r=> {
            Block(r,"Step1",0,1.5f,14,28,3,5.5f);
            Block(r,"Step2",0,3,8.5f,28,6,5.5f);
            Block(r,"Step3",0,4.5f,3.75f,28,9,4);
            Block(r,"Final",0,6,0,28,12,1);
        });
    }
    void Gate(GameObject r,float x,float w,float bottom,float top)
    {
        float l=x-w/2,h=x+w/2;
        Block(r,"Left",(-14+l)/2,5,0,l+14,10,1);
        Block(r,"Right",(h+14)/2,5,0,14-h,10,1);
        if(bottom>0) Block(r,"Sill",x,bottom/2,0,w,bottom,1);
        if(top<10) Block(r,"Lintel",x,(top+10)/2,0,w,10-top,1);
    }
    void MultiGate(GameObject r,float[] centers,float gap)
    {
        float left=-14;
        for(int i=0;i<=centers.Length;i++)
        {
            float right=i==centers.Length?14:centers[i]-gap/2;
            if(right>left) Block(r,"Pillar"+i,(left+right)/2,5,0,right-left,10,1);
            if(i<centers.Length) left=centers[i]+gap/2;
        }
    }
    GameObject Block(GameObject root,string name,float x,float y,float z,float w,float h,float d,Material m=null)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube); g.name=name;
        g.transform.SetParent(root.transform,false); g.transform.localPosition=new Vector3(x,y,z);
        g.transform.localScale=new Vector3(w,h,d); g.GetComponent<Renderer>().sharedMaterial=m?m:solid;
        return g;
    }
    MandatoryTarget Ball(GameObject root,string name,Vector3 p,float diameter,bool required,bool destroy)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name=name;
        g.transform.SetParent(root.transform,false); g.transform.localPosition=p; g.transform.localScale=Vector3.one*diameter;
        g.GetComponent<Collider>().isTrigger=true; g.GetComponent<Renderer>().sharedMaterial=red;
        var m=g.AddComponent<MandatoryTarget>(); m.required=required; m.destroyObstacle=destroy;
        m.deadlineMode=MandatoryTarget.DeadlineMode.Arrival;
        var so=new SerializedObject(m);
        SetFloat(so,"intendedShotLeadTime",ShotLead);
        SetFloat(so,"ringDuration",(destroy ? 2f : 4f)*Beat);
        SetFloat(so,"ringBaseRadius",.55f); // local radius, relative to sphere's scale
        SetFloat(so,"ringStartScale",2.4f);
        SetFloat(so,"ringEndScale",1f);
        SetFloat(so,"ringLateGrace",.2f);
        SetFloat(so,"ringLineWidth",.045f);
        var visible=so.FindProperty("showTimingRing"); if(visible!=null) visible.boolValue=true;
        so.ApplyModifiedPropertiesWithoutUndo();
        return m;
    }
    static void SetFloat(SerializedObject so,string name,float value)
    { var p=so.FindProperty(name); if(p!=null) p.floatValue=value; }
    void Save(string name,Action<GameObject> builder)
    {
        var root=new GameObject(name);
        try {
            var rb=root.AddComponent<Rigidbody>(); rb.isKinematic=true; rb.useGravity=false;
            root.AddComponent<MusicWall>(); builder(root);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,folder+"/"+name+".prefab");
            if(!prefab) throw new Exception("Could not save "+name);
            prefabs.Add(name,prefab);
        } finally { DestroyImmediate(root); }
    }
    Material Mat(string name,Color color)
    {
        Shader shader=null;
        var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        if(pipeline!=null) {
            string type=pipeline.GetType().Name;
            if(type.Contains("Universal")) shader=Shader.Find("Universal Render Pipeline/Lit");
            else if(type.Contains("HD")) shader=Shader.Find("HDRP/Lit");
        }
        if(!shader) shader=Shader.Find("Standard");
        if(!shader) throw new Exception("No compatible material shader found.");
        var m=new Material(shader);
        if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
        if(m.HasProperty("_Color")) m.SetColor("_Color",color);
        AssetDatabase.CreateAsset(m,folder+"/"+name+".mat"); return m;
    }
}
