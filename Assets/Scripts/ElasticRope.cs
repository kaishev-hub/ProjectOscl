using System;
using System.Text;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class ElasticRope : MonoBehaviour
{
    [Header("Rope")]
    [SerializeField, Min(2)] private int nodeCount = 6;
    [SerializeField, Min(0.001f)] private float springStiffness = 60f;
    [SerializeField, Min(0.001f)] private float restLength = 0.60f;
    [SerializeField, Min(0.001f)] private float nodeMass = 0.50f;
    [SerializeField, Min(0f)] private float linearDamping = 2f;

    [Header("Drone mount (optional)")]
    [SerializeField] private Rigidbody droneBody;
    [SerializeField] private Transform droneMount;
    [SerializeField, Min(0f)] private float mountedLinkDamping = 1.5f;

    [Header("Load and failure")]
    [SerializeField] private bool breakableTensionOnly;
    [SerializeField, Min(0f)] private float breakingLimitNewtons = 1800f;

    [Header("Appearance")]
    [SerializeField] private Material ropeMaterial;
    [SerializeField, Min(0.001f)] private float nodeDiameter = 0.18f;
    [SerializeField, Min(0.001f)] private float lineWidth = 0.06f;

    private const float SettledSpeed = 0.005f;
    private const float SettledSeconds = 2f;
    private const float AnchorShiftMetres = 0.75f;
    private const float MinimumLinkLength = 0.000001f;

    private Transform[] nodes; // Index 0 is the fixed anchor.
    private Rigidbody[] bodies; // Index 0 has no Rigidbody.
    private Vector3[] displayPositions;
    private LineRenderer line;
    private LineRenderer[] linkLines;
    private bool[] broken;
    private bool[] brokeThisStep;
    private float[] sampledTension;
    private Vector3 previousPhysicsAnchor;
    private Vector3 anchorVelocity;
    private Vector3 previousAnchorPosition;
    private float lowSpeedSeconds;
    private bool loggedCurrentAnchor;
    private int captureNumber;
    private Vector3 mountOffset;
    private bool mounted;

    public Rigidbody BottomBody => bodies == null ? null : bodies[bodies.Length - 1];
    public Vector3 MountReaction { get; private set; }
    public float TopStretch { get; private set; }
    public bool BreakableTensionOnly => breakableTensionOnly;
    public bool TipConnected => LastBrokenLink == 0;
    public int LinkCount => sampledTension?.Length ?? 0;
    public float BreakingLimitNewtons => Mathf.Max(0f, breakingLimitNewtons);
    public float LargestActiveTension { get; private set; }
    public int LargestActiveLink { get; private set; }
    public int LastBrokenLink { get; private set; }
    public int FirstBrokenLink { get; private set; }
    public float FirstBreakTension { get; private set; }
    public float FirstBreakLimit { get; private set; }
    public float LastBreakTension { get; private set; }
    public float LastBreakLimit { get; private set; }
    public float MovableRopeMass { get; private set; }
    public float MaxNodeSpeed { get; private set; }

    // Public link numbers are 1-based, starting at the mount.
    public float LinkLength(int link) => Vector3.Distance(PhysicsPosition(link - 1), PhysicsPosition(link));
    public float SampledTension(int link) => sampledTension[link - 1];
    public bool IsLinkActive(int link) => !broken[link - 1];
    public bool BrokeThisStep(int link) => brokeThisStep[link - 1];

    private void Start()
    {
        if (ropeMaterial == null || nodeCount < 2 || springStiffness <= 0f || restLength <= 0f)
        {
            Debug.LogError("Elastic Rope needs a material, at least two nodes, and positive spring stiffness and rest length.", this);
            enabled = false;
            return;
        }

        mounted = droneBody != null && droneMount != null;
        if ((droneBody != null || droneMount != null) &&
            (!mounted || droneBody.isKinematic || !droneMount.IsChildOf(droneBody.transform) ||
             transform.IsChildOf(droneBody.transform)))
        {
            Debug.LogError("Use a mount under the dynamic Drone and keep the ElasticRope object outside the Drone hierarchy.", this);
            enabled = false;
            return;
        }

        if (mounted)
        {
            mountOffset = Quaternion.Inverse(droneBody.transform.rotation) *
                (droneMount.position - droneBody.transform.position);
        }

        Vector3 startPosition = mounted ? MountPhysicsPosition() : transform.position;
        nodes = new Transform[nodeCount];
        bodies = new Rigidbody[nodeCount];
        displayPositions = new Vector3[nodeCount];
        previousPhysicsAnchor = startPosition;
        if (breakableTensionOnly)
        {
            broken = new bool[nodeCount - 1];
            brokeThisStep = new bool[nodeCount - 1];
            sampledTension = new float[nodeCount - 1];
        }

        Vector3 down = Physics.gravity.sqrMagnitude > 0f ? Physics.gravity.normalized : Vector3.down;
        for (int i = 0; i < nodes.Length; i++)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = i == 0 ? "Node 00 (Anchor)" : $"Node {i:00}";
            sphere.transform.SetParent(transform, false);
            sphere.transform.position = startPosition + down * (restLength * i);
            sphere.transform.localScale = Vector3.one * nodeDiameter;
            sphere.GetComponent<Renderer>().sharedMaterial = ropeMaterial;

            // Isolate spring and gravity behavior from contact forces.
            Collider sphereCollider = sphere.GetComponent<Collider>();
            sphereCollider.enabled = false;
            Destroy(sphereCollider);

            nodes[i] = sphere.transform;
            if (i == 0)
            {
                if (mounted)
                {
                    sphere.transform.SetParent(droneMount, false);
                    sphere.transform.localPosition = Vector3.zero;
                }
                continue;
            }

            Rigidbody body = sphere.AddComponent<Rigidbody>();
            body.mass = nodeMass;
            body.useGravity = true;
            body.linearDamping = linearDamping;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            bodies[i] = body;
            MovableRopeMass += body.mass;
            if (breakableTensionOnly)
            {
                body.solverIterations = 16;
                body.solverVelocityIterations = 8;
            }
        }

        if (breakableTensionOnly)
        {
            linkLines = new LineRenderer[LinkCount];
            for (int i = 0; i < LinkCount; i++)
            {
                var visual = new GameObject($"Link {i + 1:00} Visual");
                visual.transform.SetParent(transform, false);
                linkLines[i] = CreateLine(visual, 2);
            }
        }
        else
        {
            line = CreateLine(gameObject, nodes.Length);
        }
        previousAnchorPosition = nodes[0].position;
        LateUpdate();
    }

    private LineRenderer CreateLine(GameObject owner, int positionCount)
    {
        LineRenderer renderer = owner.AddComponent<LineRenderer>();
        renderer.sharedMaterial = ropeMaterial;
        renderer.useWorldSpace = true;
        renderer.loop = false;
        renderer.startWidth = lineWidth;
        renderer.endWidth = lineWidth;
        renderer.positionCount = positionCount;
        return renderer;
    }

    private Vector3 MountPhysicsPosition()
    {
        return droneBody.position + droneBody.rotation * mountOffset;
    }

    private Vector3 PhysicsPosition(int i)
    {
        if (i > 0)
            return bodies[i].position;

        return mounted ? MountPhysicsPosition() : nodes[0].position;
    }

    private void OnDestroy()
    {
        // The visual anchor is the one node outside this object's hierarchy.
        if (mounted && nodes != null && nodes[0] != null)
            Destroy(nodes[0].gameObject);
    }

    private void FixedUpdate()
    {
        if (nodes == null)
            return;

        MountReaction = Vector3.zero;
        Vector3 upperPosition = PhysicsPosition(0);
        if (breakableTensionOnly)
        {
            LargestActiveTension = 0f;
            LargestActiveLink = 0;
            MaxNodeSpeed = 0f;
            MovableRopeMass = 0f;
            for (int i = 1; i < bodies.Length; i++)
            {
                MaxNodeSpeed = Mathf.Max(MaxNodeSpeed, bodies[i].linearVelocity.magnitude);
                MovableRopeMass += bodies[i].mass;
            }

            anchorVelocity = (upperPosition - previousPhysicsAnchor) / Time.fixedDeltaTime;
            previousPhysicsAnchor = upperPosition;
        }

        for (int i = 0; i < nodes.Length - 1; i++)
        {
            Vector3 lowerPosition = bodies[i + 1].position;
            Vector3 separation = lowerPosition - upperPosition;
            float length = separation.magnitude;
            float extension = length - restLength;
            if (i == 0)
                TopStretch = extension;

            if (breakableTensionOnly)
            {
                brokeThisStep[i] = false;
                sampledTension[i] = 0f;
            }

            if (length > MinimumLinkLength && (!breakableTensionOnly || !broken[i]))
                ApplyLink(i, upperPosition, separation / length, extension);

            upperPosition = lowerPosition;
        }

        if (!mounted && TipConnected)
            CheckSettled();
    }

    private void ApplyLink(int i, Vector3 upperPosition, Vector3 direction, float extension)
    {
        float axialForce = springStiffness * extension;
        if (mounted || breakableTensionOnly)
        {
            Vector3 upperVelocity = i > 0 ? bodies[i].linearVelocity
                : mounted ? droneBody.GetPointVelocity(upperPosition) : anchorVelocity;
            Vector3 relativeVelocity = bodies[i + 1].linearVelocity - upperVelocity;
            axialForce += mountedLinkDamping * Vector3.Dot(relativeVelocity, direction);
        }

        if (breakableTensionOnly)
        {
            // A slack rope cannot transmit either a push or a damping pull.
            axialForce = extension >= 0f ? Mathf.Max(0f, axialForce) : 0f;
            sampledTension[i] = axialForce;
            if (axialForce > BreakingLimitNewtons)
            {
                BreakLink(i, axialForce);
                return;
            }

            if (LargestActiveLink == 0 || axialForce > LargestActiveTension)
            {
                LargestActiveTension = axialForce;
                LargestActiveLink = i + 1;
            }
        }

        Vector3 forceOnUpper = direction * axialForce;
        if (i > 0)
            bodies[i].AddForce(forceOnUpper, ForceMode.Force);
        else if (mounted)
        {
            MountReaction = forceOnUpper;
            droneBody.AddForceAtPosition(forceOnUpper, upperPosition, ForceMode.Force);
        }

        bodies[i + 1].AddForce(-forceOnUpper, ForceMode.Force);
    }

    private void BreakLink(int i, float tension)
    {
        broken[i] = true;
        brokeThisStep[i] = true;
        linkLines[i].enabled = false;
        LastBrokenLink = i + 1;
        LastBreakTension = tension;
        LastBreakLimit = BreakingLimitNewtons;
        if (FirstBrokenLink == 0)
        {
            FirstBrokenLink = LastBrokenLink;
            FirstBreakTension = LastBreakTension;
            FirstBreakLimit = LastBreakLimit;
        }

        Debug.Log(FormattableString.Invariant(
            $"Rope break at t={Time.fixedTimeAsDouble:F3} s. Link {i + 1:00} (nodes {i:00}–{i + 1:00}), tension {tension:F2} N, limit {LastBreakLimit:F2} N."), this);
    }

    private void LateUpdate()
    {
        if (linkLines != null)
        {
            for (int i = 0; i < linkLines.Length; i++)
            {
                if (broken[i])
                    continue;

                linkLines[i].SetPosition(0, nodes[i].position);
                linkLines[i].SetPosition(1, nodes[i + 1].position);
            }
        }
        else if (line != null)
        {
            for (int i = 0; i < nodes.Length; i++)
                displayPositions[i] = nodes[i].position;

            line.SetPositions(displayPositions);
        }
    }

    private void CheckSettled()
    {
        Vector3 anchorPosition = nodes[0].position;
        if (!anchorPosition.Equals(previousAnchorPosition))
        {
            previousAnchorPosition = anchorPosition;
            lowSpeedSeconds = 0f;
            loggedCurrentAnchor = false;
            return;
        }

        if (loggedCurrentAnchor)
            return;

        float maxSpeed = 0f;
        for (int i = 1; i < bodies.Length; i++)
            maxSpeed = Mathf.Max(maxSpeed, bodies[i].linearVelocity.magnitude);

        if (maxSpeed >= SettledSpeed)
        {
            lowSpeedSeconds = 0f;
            return;
        }

        lowSpeedSeconds += Time.fixedDeltaTime;
        if (lowSpeedSeconds >= SettledSeconds)
        {
            LogLengths(maxSpeed);
            loggedCurrentAnchor = true;
        }
    }

    [ContextMenu("Shift Anchor +0.75 m Along X")]
    private void ShiftAnchor()
    {
        if (!Application.isPlaying || nodes == null || !isActiveAndEnabled || mounted)
            return;

        nodes[0].position += Vector3.right * AnchorShiftMetres;
    }

    private void LogLengths(float maxSpeed)
    {
        captureNumber++;
        float gravity = Physics.gravity.magnitude;
        Vector3 anchor = nodes[0].position;
        var report = new StringBuilder();

        report.AppendLine(FormattableString.Invariant(
            $"Elastic Rope settled #{captureNumber} at t={Time.fixedTimeAsDouble:F2} s. Anchor=({anchor.x:F3}, {anchor.y:F3}, {anchor.z:F3}) m. Max speed={maxSpeed:F5} m/s."));
        report.AppendLine(FormattableString.Invariant(
            $"N={nodes.Length}, m (Node 01)={bodies[1].mass:F3} kg, g={gravity:F3} m/s^2, k={springStiffness:F3} N/m, L0={restLength:F5} m, dt={Time.fixedDeltaTime:F3} s."));
        report.AppendLine("Link, Upper node, Lower node, Length (m), Stretch (m), Predicted stretch (m)");

        float supportedMass = 0f;
        for (int i = 1; i < bodies.Length; i++)
            supportedMass += bodies[i].mass;

        float topStretch = 0f;
        float predictedTopStretch = supportedMass * gravity / springStiffness;
        for (int lower = 1; lower < nodes.Length; lower++)
        {
            int upper = lower - 1;
            float length = Vector3.Distance(PhysicsPosition(upper), PhysicsPosition(lower));
            float stretch = length - restLength;
            float predictedStretch = supportedMass * gravity / springStiffness;
            report.AppendLine(FormattableString.Invariant(
                $"{lower}, {upper:00}, {lower:00}, {length:F5}, {stretch:F5}, {predictedStretch:F5}"));

            if (lower == 1)
                topStretch = stretch;

            supportedMass -= bodies[lower].mass;
        }

        float absoluteError = Mathf.Abs(topStretch - predictedTopStretch);
        report.AppendLine(FormattableString.Invariant(
            $"Top link stretch: measured={topStretch:F5} m, predicted={predictedTopStretch:F5} m, absolute error={absoluteError:F5} m."));
        Debug.Log(report.ToString(), this);
    }
}
