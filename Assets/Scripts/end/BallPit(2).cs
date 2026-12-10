using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class BallPit : MonoBehaviour
{
    [Header("Pit placement (world space)")]
    public Vector3 pitPosition = new Vector3(5f, 0.25f, 0f);
    public Transform pitLocation;
    [Min(1f)] public float pitSize = 4f;
    [Min(0.2f)] public float wallHeight = 0.85f;
    [Min(0.05f)] public float wallThickness = 0.2f;
    [Min(0.05f)] public float floorThickness = 0.2f;

    [Header("Balls")]
    [Min(1)] public int ballCount = 60;
    [Min(0.1f)] public float ballDiameter = 0.5f;
    [Min(0.01f)] public float ballMass = 0.25f;
    [Range(0f, 1f)] public float bounciness = 0.35f;
    [Min(0f)] public float pushSpeed = 4f;
    [Header("Gentle Hopping")]
    [Min(0f)] public float touchHopSpeed = 1.8f;
    [Min(0.02f)] public float touchHopCooldown = 0.25f;
    public bool idleHopping = true;
    [Min(0f)] public float idleHopSpeed = 1.4f;
    [Min(0.05f)] public float idleHopInterval = 0.3f;

    [Header("Appearance")]
    public Material materialTemplate;
    public Color wallColor = new Color(0.83f, 0.65f, 0.92f);
    public Color[] ballColors = {
        new Color(1f, 0.50f, 0.70f),
        new Color(0.65f, 0.78f, 1f),
        new Color(0.76f, 0.60f, 1f),
        new Color(1f, 0.86f, 0.60f),
        new Color(0.65f, 0.94f, 0.86f),
        new Color(1f, 0.95f, 0.98f)
    };

    private GameObject pit;
    private PhysicsMaterial ballPhysics;
    private readonly HashSet<Rigidbody> balls = new HashSet<Rigidbody>();
    private readonly List<Rigidbody> ballList = new List<Rigidbody>();
    private readonly Dictionary<Rigidbody, float> nextTouchHop = new Dictionary<Rigidbody, float>();
    private float nextIdleHop;
    private readonly List<Material> materials = new List<Material>();

    private void Start()
    {
        BuildPit();
    }

    private void BuildPit()
    {
        Shader shader = materialTemplate != null ? materialTemplate.shader :
            Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("BallPit: Assign a Material Template.", this);
            return;
        }

        pit = new GameObject("Generated Ball Pit");
        pit.transform.position = pitLocation != null ? pitLocation.position : pitPosition;
        if (pitLocation != null)
            pit.transform.rotation = Quaternion.Euler(0f, pitLocation.eulerAngles.y, 0f);

        Material wallMaterial = MakeMaterial(shader, wallColor);
        var palette = new List<Material>();
        if (ballColors != null)
            foreach (Color color in ballColors) palette.Add(MakeMaterial(shader, color));
        if (palette.Count == 0) palette.Add(MakeMaterial(shader, Color.magenta));

        float half = pitSize / 2f;
        float edge = half + wallThickness / 2f;
        float outside = pitSize + 2f * wallThickness;
        float midY = wallHeight / 2f;

        MakeCube("Floor", new Vector3(0f, -floorThickness / 2f, 0f),
            new Vector3(outside, floorThickness, outside), wallMaterial);
        MakeCube("North", new Vector3(0f, midY, edge),
            new Vector3(outside, wallHeight, wallThickness), wallMaterial);
        MakeCube("South", new Vector3(0f, midY, -edge),
            new Vector3(outside, wallHeight, wallThickness), wallMaterial);
        MakeCube("East", new Vector3(edge, midY, 0f),
            new Vector3(wallThickness, wallHeight, pitSize), wallMaterial);
        MakeCube("West", new Vector3(-edge, midY, 0f),
            new Vector3(wallThickness, wallHeight, pitSize), wallMaterial);

        ballPhysics = new PhysicsMaterial("Ball Pit Physics");
        ballPhysics.dynamicFriction = 0.25f;
        ballPhysics.staticFriction = 0.25f;
        ballPhysics.bounciness = bounciness;
        ballPhysics.bounceCombine = PhysicsMaterialCombine.Maximum;

        float diameter = Mathf.Min(ballDiameter, pitSize * 0.9f);
        float spacing = diameter * 1.08f;
        int columns = Mathf.Max(1, Mathf.FloorToInt((pitSize - diameter) / spacing) + 1);
        int perLayer = columns * columns;
        float start = -(columns - 1) * spacing / 2f;

        for (int i = 0; i < ballCount; i++)
        {
            int layer = i / perLayer;
            int slot = i % perLayer;
            int x = slot % columns;
            int z = slot / columns;
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Ball " + (i + 1);
            ball.transform.SetParent(pit.transform, false);
            ball.transform.localPosition = new Vector3(
                start + x * spacing,
                diameter / 2f + 0.05f + layer * spacing,
                start + z * spacing);
            ball.transform.localScale = Vector3.one * diameter;
            ball.GetComponent<Renderer>().sharedMaterial = palette[(i + z) % palette.Count];
            ball.GetComponent<SphereCollider>().sharedMaterial = ballPhysics;
            Rigidbody body = ball.AddComponent<Rigidbody>();
            body.mass = ballMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            balls.Add(body);
            ballList.Add(body);
        }
    }

    private void FixedUpdate()
    {
        if (!idleHopping || pit == null || ballList.Count == 0 ||
            Time.fixedTime < nextIdleHop)
            return;

        nextIdleHop = Time.fixedTime + Mathf.Max(0.05f, idleHopInterval);

        // Occasionally lift a random, nearly stationary ball inside the pit.
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Rigidbody body = ballList[Random.Range(0, ballList.Count)];
            if (body == null) continue;

            Vector3 local = pit.transform.InverseTransformPoint(body.position);
            float half = pitSize * 0.5f;
            if (Mathf.Abs(local.x) >= half || Mathf.Abs(local.z) >= half ||
                local.y < 0f || local.y > wallHeight ||
                body.linearVelocity.sqrMagnitude > 0.25f)
                continue;

            Hop(body, idleHopSpeed);
            break;
        }
    }

    private void Hop(Rigidbody body, float speed)
    {
        if (speed <= 0f) return;
        float lift = Mathf.Clamp(speed - body.linearVelocity.y, 0f, speed);
        if (lift > 0f)
            body.AddForce(Vector3.up * lift, ForceMode.VelocityChange);
    }

    private Material MakeMaterial(Shader shader, Color color)
    {
        Material material = materialTemplate != null ? new Material(materialTemplate) : new Material(shader);
        material.color = color;
        materials.Add(material);
        return material;
    }

    private void MakeCube(string objectName, Vector3 localPosition, Vector3 size, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objectName;
        cube.transform.SetParent(pit.transform, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localScale = size;
        cube.GetComponent<Renderer>().sharedMaterial = material;
    }

    // CharacterControllers do not automatically push rigidbodies.
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody body = hit.collider.attachedRigidbody;
        if (body == null || !balls.Contains(body)) return;
        // A small upward hop on contact, including when the player lands on a ball.
        if (touchHopSpeed > 0f &&
            (!nextTouchHop.TryGetValue(body, out float next) || Time.time >= next))
        {
            nextTouchHop[body] = Time.time + Mathf.Max(0.02f, touchHopCooldown);
            Hop(body, touchHopSpeed);
        }

        if (hit.moveDirection.y < -0.3f) return;

        Vector3 direction = hit.moveDirection;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();

        float currentSpeed = Vector3.Dot(body.linearVelocity, direction);
        float change = Mathf.Clamp(pushSpeed - currentSpeed, 0f, pushSpeed);
        body.AddForce(direction * change, ForceMode.VelocityChange);
    }

    private void OnDestroy()
    {
        if (pit != null) Destroy(pit);
        foreach (Material material in materials)
            if (material != null) Destroy(material);
        if (ballPhysics != null) Destroy(ballPhysics);
    }
}
