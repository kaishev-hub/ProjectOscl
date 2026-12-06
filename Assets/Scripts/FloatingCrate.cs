using UnityEngine;

[DefaultExecutionOrder(-250)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class FloatingCrate : MonoBehaviour
{
    [SerializeField] private LakeTravellingWave lake;
    [SerializeField, Min(0.01f)] private float draftMetres = 0.25f;
    [SerializeField, Min(0f)] private float verticalWaterDamping = 6f;
    [SerializeField, Min(0f)] private float horizontalWaterDamping = 3f;

    private Rigidbody body;
    private BoxCollider hull;

    public float SupportNewtons { get; private set; }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        hull = GetComponent<BoxCollider>();
    }

    public void SetLake(LakeTravellingWave surface)
    {
        lake = surface;
    }

    private void FixedUpdate()
    {
        SupportNewtons = 0f;
        Vector3 position = body.worldCenterOfMass;
        if (lake == null || !lake.TrySampleSurface(position, Time.fixedTimeAsDouble, 0f,
                out float surfaceY, out float waterVerticalSpeed))
            return;

        // Spawned crate roots have unit scale and a centered BoxCollider.
        Vector3 halfSize = hull.size * 0.5f;
        Vector3 localUp = Quaternion.Inverse(body.rotation) * Vector3.up;
        float halfHeight = Mathf.Abs(localUp.x) * halfSize.x
            + Mathf.Abs(localUp.y) * halfSize.y + Mathf.Abs(localUp.z) * halfSize.z;
        float depth = surfaceY - (position.y - halfHeight);
        if (depth <= 0f)
            return;

        float floatRatio = Mathf.Min(depth, 2f * halfHeight) / draftMetres;
        float dampingRatio = Mathf.Clamp01(floatRatio);
        Vector3 velocity = body.linearVelocity;
        float weightPerKg = Mathf.Max(0f, -Physics.gravity.y);
        float upwardAcceleration = Mathf.Clamp(weightPerKg * floatRatio
            - verticalWaterDamping * dampingRatio * (velocity.y - waterVerticalSpeed),
            0f, 3f * weightPerKg);
        SupportNewtons = body.mass * upwardAcceleration;

        Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
        Vector3 drag = -body.mass * horizontalWaterDamping * dampingRatio * horizontalVelocity;
        body.AddForce(Vector3.up * SupportNewtons + drag, ForceMode.Force);
    }
}
