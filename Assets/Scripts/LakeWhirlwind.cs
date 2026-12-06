using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LakeWhirlwind : MonoBehaviour
{
    [SerializeField] private LakeTravellingWave lake;
    [SerializeField] private Rigidbody dropletPrefab;

    [Header("Emission")]
    [Min(0f)] public float emissionPerSecond = 36f;
    [Min(0.01f)] public float lifetimeSeconds = 4f;
    [Range(0f, 85f)] public float coneHalfAngleDegrees = 24f;
    [Min(0f)] public float launchSpeedMin = 2f;
    [Min(0f)] public float launchSpeedMax = 3.4f;

    [Header("Forces for the 1 kg droplet")]
    [Min(0f)] public float liftNewtons = 12.5f;
    [Min(0f)] public float baseSwirlNewtons = 1f;
    [Min(0f)] public float swirlNewtonsPerMetre = 1.5f;
    [Min(0f)] public float inwardNewtons = 10f;

    private readonly List<Droplet> droplets = new();
    private float pendingEmission;

    private readonly struct Droplet
    {
        public readonly Rigidbody Body;
        public readonly double ExpiresAt;

        public Droplet(Rigidbody body, double expiresAt)
        {
            Body = body;
            ExpiresAt = expiresAt;
        }
    }

    private void FixedUpdate()
    {
        if (lake == null || dropletPrefab == null)
            return;

        double time = Time.fixedTimeAsDouble;
        Vector3 emitter = transform.position;
        bool aboveWater = lake.TrySampleSurface(emitter, time, 0f, out float waterY, out _);
        if (aboveWater)
        {
            emitter.y = waterY;
            pendingEmission += emissionPerSecond * Time.fixedDeltaTime;
            while (pendingEmission >= 1f)
            {
                Emit(emitter, time);
                pendingEmission -= 1f;
            }
        }

        for (int i = droplets.Count - 1; i >= 0; i--)
        {
            Droplet droplet = droplets[i];
            if (droplet.Body == null || time >= droplet.ExpiresAt)
            {
                if (droplet.Body != null)
                    Destroy(droplet.Body.gameObject);
                droplets.RemoveAt(i);
                continue;
            }

            ApplyForces(droplet.Body, emitter);
        }
    }

    private void Emit(Vector3 origin, double time)
    {
        float minCos = Mathf.Cos(coneHalfAngleDegrees * Mathf.Deg2Rad);
        float y = Random.Range(minCos, 1f);
        float radius = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
        float angle = Random.Range(0f, 2f * Mathf.PI);
        var direction = new Vector3(radius * Mathf.Cos(angle), y, radius * Mathf.Sin(angle));

        Rigidbody body = Instantiate(dropletPrefab, origin, Quaternion.identity, transform);
        body.linearVelocity = direction * Random.Range(launchSpeedMin, Mathf.Max(launchSpeedMin, launchSpeedMax));
        droplets.Add(new Droplet(body, time + lifetimeSeconds));
    }

    private void ApplyForces(Rigidbody body, Vector3 emitter)
    {
        Vector3 offset = body.position - emitter;
        float height = Mathf.Max(0f, offset.y);
        Vector3 radial = new Vector3(offset.x, 0f, offset.z);
        Vector3 force = Vector3.up * liftNewtons;
        if (radial.sqrMagnitude > 0.000001f)
        {
            Vector3 outward = radial.normalized;
            Vector3 tangent = new Vector3(-outward.z, 0f, outward.x);
            force += tangent * (baseSwirlNewtons + swirlNewtonsPerMetre * height) - outward * inwardNewtons;
        }

        body.AddForce(force, ForceMode.Force);
    }

    private void OnDisable()
    {
        foreach (Droplet droplet in droplets)
        {
            if (droplet.Body != null)
                Destroy(droplet.Body.gameObject);
        }

        droplets.Clear();
        pendingEmission = 0f;
    }
}
