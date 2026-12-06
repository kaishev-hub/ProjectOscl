using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class DroneFlightController : MonoBehaviour
{
    [Header("Tilt")]
    [SerializeField, Range(0f, 60f)] private float singleAxisTiltDegrees = 20f;
    [SerializeField, Range(0f, 60f)] private float maxTiltDegrees = 30f;
    [SerializeField, Min(1f)] private float tiltRateDegreesPerSecond = 100f;

    [Header("Vertical control")]
    [SerializeField, Min(0f)] private float manualAcceleration = 3f;
    [SerializeField, Min(0f)] private float altitudeGain = 4f;
    [SerializeField, Min(0f)] private float verticalSpeedGain = 4f;
    [SerializeField, Min(0f)] private float maxThrustNewtons = 30f;

    [SerializeField] private bool compensateRopeLoad;
    [SerializeField, Min(0.01f)] private float ropeLoadResponseSeconds = 0.06f;

    [Header("Evidence")]
    [SerializeField] private bool recordCsv;
    [SerializeField] private RopeMagnet ropeMagnet;

    private Rigidbody body;
    private Quaternion heading;
    private Vector3 commandedUp = Vector3.up;
    private float pitchInput;
    private float rollInput;
    private float thrustInput;
    private bool wasManual;
    private float targetAltitude;
    private float compensatedLoad;

    private StreamWriter csv;
    private Vector3 previousVelocity;
    private bool hasPreviousVelocity;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        Vector3 flatForward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
        heading = flatForward.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(flatForward, Vector3.up)
            : Quaternion.identity;
        commandedUp = Vector3.up;
        pitchInput = rollInput = thrustInput = 0f;
        wasManual = false;
        targetAltitude = body.position.y;
        compensatedLoad = 0f;
        hasPreviousVelocity = false;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        pitchInput = Axis(keyboard?.upArrowKey.isPressed == true, keyboard?.downArrowKey.isPressed == true);
        rollInput = Axis(keyboard?.rightArrowKey.isPressed == true, keyboard?.leftArrowKey.isPressed == true);
        thrustInput = Axis(keyboard?.wKey.isPressed == true, keyboard?.sKey.isPressed == true);
    }

    private static float Axis(bool positive, bool negative)
    {
        return (positive ? 1f : 0f) - (negative ? 1f : 0f);
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        float altitude = body.position.y;
        Vector3 velocity = body.linearVelocity;
        Vector3 droneUp = body.rotation * Vector3.up;

        bool manual = thrustInput != 0f;
        if (manual || wasManual)
            targetAltitude = altitude;
        wasManual = manual;

        float verticalAcceleration = manual
            ? thrustInput * manualAcceleration
            : altitudeGain * (targetAltitude - altitude) - verticalSpeedGain * velocity.y;

        float upDot = Vector3.Dot(droneUp, Vector3.up);
        // Normal flight stays at or above cos(60 degrees). Guard the division after contacts.
        float safeUpDot = Mathf.Max(0.25f, upDot);
        float weight = body.mass * -Physics.gravity.y;
        ElasticRope rope = ropeMagnet != null ? ropeMagnet.Rope : null;
        // React to a change in load over several physics steps so a pickup can cause a dip.
        float weightAtMount = rope != null && rope.isActiveAndEnabled ? -rope.MountReaction.y : 0f;
        float loadBlend = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, ropeLoadResponseSeconds));
        compensatedLoad = compensateRopeLoad ? Mathf.Lerp(compensatedLoad, weightAtMount, loadBlend) : 0f;
        float baselineThrust = (weight + compensatedLoad) / safeUpDot;
        float thrust = Mathf.Clamp(
            baselineThrust + body.mass * verticalAcceleration / safeUpDot, 0f, maxThrustNewtons);

        // AddForce takes a world vector. This is the current Rigidbody pose's local +Y.
        body.AddForce(droneUp * thrust, ForceMode.Force);

        // Positive pitch rotates +Y toward +Z. Negative roll rotates +Y toward +X.
        Vector3 tiltAxis = new Vector3(pitchInput, 0f, -rollInput);
        float tiltDegrees = Mathf.Min(
            tiltAxis.magnitude * singleAxisTiltDegrees, Mathf.Clamp(maxTiltDegrees, 0f, 60f));
        Vector3 desiredUp = tiltDegrees > 0f
            ? Quaternion.AngleAxis(tiltDegrees, tiltAxis.normalized) * Vector3.up
            : Vector3.up;
        commandedUp = Vector3.RotateTowards(
            commandedUp, desiredUp, tiltRateDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
        body.MoveRotation(heading * Quaternion.FromToRotation(Vector3.up, commandedUp));

        if (recordCsv)
        {
            if (csv == null)
                OpenCsv();
            if (csv != null)
                RecordSample(dt, altitude, velocity, upDot, weight, baselineThrust, thrust);
        }
        else if (csv != null)
        {
            CloseCsv();
        }
    }

    private void OpenCsv()
    {
        string filename = $"drone-flight-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.csv";
        string path = Path.Combine(Application.persistentDataPath, filename);
        try
        {
            csv = new StreamWriter(path, false);
            const string flightColumns =
                "time_s,pitch_input,roll_input,thrust_input,altitude_m,target_y_m,vy_mps,vx_mps,vz_mps," +
                "ax_prev_mps2,az_prev_mps2,tilt_deg,up_dot,mass_kg,weight_n,baseline_n,applied_n,vertical_thrust_n,ay_prev_mps2,compensated_load_n";
            const string loadColumns =
                ",magnet_armed,pulling_count,attached_count,chain_count,payload_kg,mount_fy_n,top_stretch_m";
            csv.WriteLine(ropeMagnet != null ? flightColumns + loadColumns : flightColumns);
            Debug.Log($"Recording drone flight CSV. Turning recording off or leaving the scene closes the file.\n{path}", this);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            StopRecording(exception);
        }
    }

    private void RecordSample(float dt, float altitude, Vector3 velocity, float upDot,
        float weight, float baselineThrust, float thrust)
    {
        // Acceleration measures the just-completed step. Applied thrust is for the upcoming step.
        Vector3 acceleration = hasPreviousVelocity ? (velocity - previousVelocity) / dt : Vector3.zero;
        previousVelocity = velocity;
        hasPreviousVelocity = true;

        float tiltDegrees = Mathf.Acos(Mathf.Clamp(upDot, -1f, 1f)) * Mathf.Rad2Deg;
        string row = FormattableString.Invariant(
            $"{Time.fixedTime:F3},{pitchInput:F0},{rollInput:F0},{thrustInput:F0},{altitude:F5},{targetAltitude:F5},") +
            FormattableString.Invariant(
                $"{velocity.y:F5},{velocity.x:F5},{velocity.z:F5},{acceleration.x:F5},{acceleration.z:F5},") +
            FormattableString.Invariant(
                $"{tiltDegrees:F4},{upDot:F6},{body.mass:F4},{weight:F5},{baselineThrust:F5},{thrust:F5},{thrust * upDot:F5},") +
            FormattableString.Invariant($"{acceleration.y:F5},{compensatedLoad:F5}");

        if (ropeMagnet != null)
        {
            ElasticRope rope = ropeMagnet.Rope;
            float mountForceY = rope != null ? rope.MountReaction.y : 0f;
            float topStretch = rope != null ? rope.TopStretch : 0f;
            row += FormattableString.Invariant(
                $",{(ropeMagnet.Armed ? 1 : 0)},{ropeMagnet.PullingCount},") +
                FormattableString.Invariant(
                    $"{ropeMagnet.AttachedCount},{ropeMagnet.ChainCount},{ropeMagnet.PayloadMass:F4},") +
                FormattableString.Invariant($"{mountForceY:F5},{topStretch:F5}");
        }

        try
        {
            csv.WriteLine(row);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            StopRecording(exception);
        }
    }

    private void StopRecording(Exception exception)
    {
        recordCsv = false;
        Debug.LogWarning($"Drone flight CSV stopped. {exception.Message}", this);
        CloseCsv();
    }

    private void OnDisable() => CloseCsv();

    private void CloseCsv()
    {
        try
        {
            csv?.Dispose();
        }
        catch (IOException exception)
        {
            Debug.LogWarning($"Could not close the drone flight CSV. {exception.Message}", this);
        }
        finally
        {
            csv = null;
            hasPreviousVelocity = false;
        }
    }
}
