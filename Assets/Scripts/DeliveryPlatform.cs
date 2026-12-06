using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class DeliveryPlatform : MonoBehaviour
{
    [SerializeField] private RescueMission mission;
    [SerializeField, Min(0f)] private float surfaceToleranceMetres = 0.06f;
    [SerializeField, Range(0f, 1f)] private float minimumUpNormal = 0.65f;

    private BoxCollider deck;

    private void Awake()
    {
        deck = GetComponent<BoxCollider>();
    }

    internal void TryLand(MagneticCrate crate, Collision collision)
    {
        if (mission == null || !isActiveAndEnabled)
            return;

        Vector3 half = deck.size * 0.5f;
        Vector3 centre = transform.InverseTransformPoint(crate.Body.worldCenterOfMass) - deck.center;
        if (Mathf.Abs(centre.x) > half.x || Mathf.Abs(centre.z) > half.z)
            return;

        // The collision is reported to the crate, so a supporting face points up.
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            Vector3 localContact = transform.InverseTransformPoint(contact.point) - deck.center;
            if (localContact.y >= half.y - surfaceToleranceMetres &&
                Mathf.Abs(localContact.x) <= half.x + surfaceToleranceMetres &&
                Mathf.Abs(localContact.z) <= half.z + surfaceToleranceMetres &&
                Vector3.Dot(contact.normal, transform.up) >= minimumUpNormal)
            {
                mission.RegisterLanding(crate, this, collision.relativeVelocity.magnitude);
                return;
            }
        }
    }
}
