using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class MagneticCrate : MonoBehaviour
{
    internal static readonly List<MagneticCrate> Active = new();

    internal Rigidbody Body { get; private set; }
    internal RopeMagnet Owner { get; set; }
    internal FixedJoint Attachment { get; set; }

    internal bool ReleasedForDelivery { get; set; }
    internal DeliveryPlatform DeliverySite { get; private set; }
    internal bool ReadyForDelivery => ReleasedForDelivery && DeliverySite == null &&
        Owner == null && Attachment == null && !Body.isKinematic;

    internal void SecureDelivery(DeliveryPlatform site)
    {
        DeliverySite = site;
        ReleasedForDelivery = false;
        Body.linearVelocity = Vector3.zero;
        Body.angularVelocity = Vector3.zero;
        Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        Body.isKinematic = true;
        if (TryGetComponent(out FloatingCrate floating))
            floating.enabled = false;
    }

    private void OnCollisionEnter(Collision collision) => CheckDelivery(collision);

    private void OnCollisionStay(Collision collision) => CheckDelivery(collision);

    private void CheckDelivery(Collision collision)
    {
        if (!ReadyForDelivery)
            return;

        if (collision.collider.TryGetComponent(out DeliveryPlatform deck))
        {
            deck.TryLand(this, collision);
        }
        else if (collision.rigidbody != null &&
            collision.rigidbody.TryGetComponent(out MagneticCrate support) &&
            support.DeliverySite != null)
        {
            support.DeliverySite.TryLand(this, collision);
        }
    }

    private void Awake()
    {
        Body = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }
}
