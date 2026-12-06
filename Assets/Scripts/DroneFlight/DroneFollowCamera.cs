using UnityEngine;

[DisallowMultipleComponent]
public sealed class DroneFollowCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 3f, -6f);

    private void LateUpdate()
    {
        if (target == null || worldOffset.sqrMagnitude < 0.0001f)
            return;

        transform.SetPositionAndRotation(
            target.position + worldOffset, Quaternion.LookRotation(-worldOffset, Vector3.up));
    }
}
