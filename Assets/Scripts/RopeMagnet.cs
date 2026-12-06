using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ElasticRope))]
public sealed class RopeMagnet : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float pickupRadius = 1f;
    [SerializeField, Min(0.01f)] private float captureDistance = 0.38f;
    [SerializeField, Min(0.01f)] private float attractionForce = 8f;
    [SerializeField, Min(0f)] private float closingSpeedDamping = 2f;

    [SerializeField, Min(0f)] private float chainCaptureGap = 0.08f;

    public ElasticRope Rope { get; private set; }
    public bool Armed { get; private set; }
    public int PullingCount { get; private set; }
    public int AttachedCount { get; private set; }
    public int ChainCount { get; private set; }
    public float PayloadMass { get; private set; }
    public float PayloadWaterSupport { get; private set; }
    public float MaxPayloadSpeed { get; private set; }

    private void Awake()
    {
        Rope = GetComponent<ElasticRope>();
    }

    [ContextMenu("Arm Magnet")]
    private void ArmMagnet()
    {
        if (Application.isPlaying && isActiveAndEnabled && Rope.TipConnected)
            Armed = true;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard?.spaceKey.wasPressedThisFrame != true)
            return;

        if (!Armed)
        {
            ArmMagnet();
            return;
        }

        ReleaseAll();
    }

    private void OnDisable() => ReleaseAll();

    private void ReleaseAll()
    {
        Armed = false;
        foreach (MagneticCrate crate in MagneticCrate.Active)
        {
            if (crate.Owner != this)
                continue;

            if (crate.Attachment != null)
            {
                Destroy(crate.Attachment);
                if (Rope.TipConnected)
                {
                    crate.ReleasedForDelivery = true;
                    // A crate already resting on the deck needs another contact callback after release.
                    crate.Body.WakeUp();
                    Debug.Log(FormattableString.Invariant(
                        $"Magnet released {crate.name}. Clock {Time.realtimeSinceStartupAsDouble:F3} s."), crate);
                }
            }
            crate.Attachment = null;
            crate.Owner = null;
        }
    }

    private void FixedUpdate()
    {
        Rigidbody tip = Rope.BottomBody;
        if (!Rope.isActiveAndEnabled || tip == null)
            return;

        PullingCount = AttachedCount = ChainCount = 0;
        PayloadMass = PayloadWaterSupport = MaxPayloadSpeed = 0f;
        if (!Armed)
            return;

        foreach (MagneticCrate crate in MagneticCrate.Active)
        {
            if (crate.DeliverySite != null || (crate.Owner != null && crate.Owner != this))
                continue;

            if (crate.Attachment == null)
            {
                if (!Rope.TipConnected)
                    crate.Owner = null;
                else if (PullOrAttach(crate, tip))
                    PullingCount++;
            }

            FixedJoint joint = crate.Attachment;
            if (crate.Owner != this || joint == null)
                continue;

            AttachedCount++;
            PayloadMass += crate.Body.mass;
            MaxPayloadSpeed = Mathf.Max(MaxPayloadSpeed, crate.Body.linearVelocity.magnitude);
            if (crate.TryGetComponent(out FloatingCrate floating))
                PayloadWaterSupport += floating.SupportNewtons;
            if (joint.connectedBody != tip)
                ChainCount++;
        }
    }

    private bool PullOrAttach(MagneticCrate crate, Rigidbody tip)
    {
        Rigidbody body = crate.Body;
        Rigidbody source = FindSource(body.worldCenterOfMass, tip);
        crate.Owner = source != null ? this : null;
        if (source == null)
            return false;

        Vector3 offset = source.worldCenterOfMass - body.worldCenterOfMass;
        float distance = offset.magnitude;
        bool canCapture = distance <= Mathf.Min(captureDistance, pickupRadius);
        if (source != tip &&
            body.TryGetComponent(out Collider crateCollider) &&
            source.TryGetComponent(out Collider sourceCollider))
        {
            // Solid crates can touch while their centres are still farther apart than the tip's capture distance.
            Vector3 sourceSurface = sourceCollider.ClosestPoint(body.worldCenterOfMass);
            Vector3 crateSurface = crateCollider.ClosestPoint(sourceSurface);
            canCapture = (crateSurface - sourceSurface).sqrMagnitude <= chainCaptureGap * chainCaptureGap;
        }

        if (canCapture)
        {
            Attach(crate, source);
            return false;
        }

        Vector3 direction = offset / distance;
        float closingSpeed = Vector3.Dot(body.linearVelocity - source.linearVelocity, direction);
        float force = Mathf.Clamp(attractionForce - closingSpeedDamping * closingSpeed, 0f, attractionForce);
        Vector3 pull = direction * force;
        body.AddForce(pull, ForceMode.Force);
        source.AddForce(-pull, ForceMode.Force);
        return true;
    }

    private Rigidbody FindSource(Vector3 position, Rigidbody tip)
    {
        float nearestSquared = pickupRadius * pickupRadius;
        Rigidbody nearest = null;
        float tipSquared = (tip.worldCenterOfMass - position).sqrMagnitude;
        if (tipSquared <= nearestSquared)
        {
            nearestSquared = tipSquared;
            nearest = tip;
        }

        foreach (MagneticCrate attached in MagneticCrate.Active)
        {
            if (attached.Owner != this || attached.Attachment == null)
                continue;

            float squared = (attached.Body.worldCenterOfMass - position).sqrMagnitude;
            if (squared <= nearestSquared && (nearest == null || squared < nearestSquared))
            {
                nearestSquared = squared;
                nearest = attached.Body;
            }
        }

        return nearest;
    }

    private void Attach(MagneticCrate crate, Rigidbody source)
    {
        Rigidbody body = crate.Body;
        Vector3 worldAnchor = source.worldCenterOfMass;
        // Crate Rigidbody transforms have unit scale. Both anchors start at the source center.
        FixedJoint joint = body.gameObject.AddComponent<FixedJoint>();
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Quaternion.Inverse(body.rotation) * (worldAnchor - body.position);
        joint.connectedBody = source;
        joint.connectedAnchor = source.centerOfMass;
        joint.enableCollision = false;

        crate.ReleasedForDelivery = false;
        crate.Attachment = joint;
        Debug.Log(FormattableString.Invariant(
            $"Magnet attached t={Time.fixedTimeAsDouble:F3} s: {crate.name} ({body.mass:F3} kg) via {source.name}."), crate);
    }

    private void OnDrawGizmosSelected()
    {
        Rigidbody tip = Rope != null ? Rope.BottomBody : null;
        if (tip == null)
            return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(tip.transform.position, pickupRadius);
        foreach (MagneticCrate crate in MagneticCrate.Active)
        {
            if (crate.Owner == this && crate.Attachment != null)
                Gizmos.DrawWireSphere(crate.Body.transform.position, pickupRadius);
        }
    }
}
