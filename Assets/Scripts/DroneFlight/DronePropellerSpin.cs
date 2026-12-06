using UnityEngine;

[DisallowMultipleComponent]
public sealed class DronePropellerSpin : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 720f;

    private void Update()
    {
        // Realistic Drone's helix meshes spin about their own local +Z.
        transform.Rotate(Vector3.forward, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
