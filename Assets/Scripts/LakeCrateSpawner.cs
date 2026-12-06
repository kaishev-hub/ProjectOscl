using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-300)]
[DisallowMultipleComponent]
public sealed class LakeCrateSpawner : MonoBehaviour
{
    private enum WeightClass { None, Light, Medium, Heavy }

    [SerializeField] private LakeTravellingWave lake;
    [SerializeField] private Terrain terrain;
    [SerializeField] private Rigidbody droneBody;
    [SerializeField] private Material crateMaterial;
    [SerializeField, Min(1)] private int cratesPerClass = 2;
    [SerializeField, Min(0.1f)] private float spawnRadius = 9f;
    [SerializeField, Min(1.2f)] private float minimumSpacing = 3f;
    [SerializeField] private bool randomizeSeed = true;
    [SerializeField] private int seed = 504;
    [SerializeField] private WeightClass startDroneOver = WeightClass.None;

    private const float Draft = 0.25f;
    private static readonly float[] Masses = { 10f, 50f, 100f };
    private static readonly float[] Sizes = { 0.55f, 0.70f, 0.85f };
    private static readonly Color[] Colors =
    {
        new Color(0.05f, 0.90f, 0.30f),
        new Color(1f, 0.58f, 0.06f),
        new Color(0.67f, 0.20f, 1f)
    };

    private void Start()
    {
        if (lake == null || terrain == null || crateMaterial == null)
        {
            Debug.LogError("Lake Crate Spawner needs Lake, Terrain, and Crate Material.", this);
            return;
        }

        int runSeed = randomizeSeed ? unchecked((int)DateTime.UtcNow.Ticks) : seed;
        var random = new System.Random(runSeed);
        var locations = new List<Vector2>();
        Vector3 centre = lake.transform.position;
        // Reserve clearance for the drone when it starts at the lake centre.
        if (startDroneOver == WeightClass.None && droneBody != null)
            locations.Add(new Vector2(droneBody.position.x, droneBody.position.z));

        Debug.Log($"Crate spawn seed {runSeed}.", this);
        for (int kind = 0; kind < Masses.Length; kind++)
        {
            for (int index = 0; index < cratesPerClass; index++)
            {
                if (!TryFindPosition(random, centre, locations, Sizes[kind], out Vector3 position))
                {
                    Debug.LogWarning("No legal crate position found. Increase Spawn Radius or reduce Crates Per Class.", this);
                    continue;
                }

                locations.Add(new Vector2(position.x, position.z));
                Spawn(kind, index, position);
                if (index == 0 && (int)startDroneOver == kind + 1 && droneBody != null)
                {
                    Vector3 start = new Vector3(position.x, droneBody.position.y, position.z);
                    droneBody.position = start;
                    droneBody.transform.position = start;
                }
            }
        }
    }

    private bool TryFindPosition(System.Random random, Vector3 centre, List<Vector2> occupied,
        float size, out Vector3 position)
    {
        float spacing = Mathf.Max(1.2f, minimumSpacing);
        for (int attempt = 0; attempt < 300; attempt++)
        {
            double angle = random.NextDouble() * 2.0 * Math.PI;
            float radius = spawnRadius * Mathf.Sqrt((float)random.NextDouble());
            Vector3 candidate = centre + new Vector3(
                radius * (float)Math.Cos(angle), 0f, radius * (float)Math.Sin(angle));
            var xz = new Vector2(candidate.x, candidate.z);
            if (occupied.Exists(other => (other - xz).sqrMagnitude < spacing * spacing))
                continue;

            if (!lake.TrySampleSurface(candidate, Time.timeAsDouble, size, out float surfaceY, out _))
                continue;

            float groundY = terrain.SampleHeight(candidate) + terrain.transform.position.y;
            if (groundY > surfaceY - 0.75f)
                continue;

            candidate.y = surfaceY + size * 0.5f - Draft;
            position = candidate;
            return true;
        }

        position = default;
        return false;
    }

    private void Spawn(int kind, int index, Vector3 position)
    {
        float mass = Masses[kind];
        float size = Sizes[kind];
        string className = ((WeightClass)(kind + 1)).ToString();
        var crate = new GameObject($"{className} {mass:0} kg #{index + 1}");
        crate.transform.SetParent(transform, true);
        crate.transform.position = position;
        crate.AddComponent<BoxCollider>().size = Vector3.one * size;

        Rigidbody body = crate.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = 0.8f;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.solverIterations = 16;
        body.solverVelocityIterations = 8;
        crate.AddComponent<MagneticCrate>();
        crate.AddComponent<FloatingCrate>().SetLake(lake);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "Crate Visual";
        visual.transform.SetParent(crate.transform, false);
        visual.transform.localScale = Vector3.one * size;
        Collider visualCollider = visual.GetComponent<Collider>();
        visualCollider.enabled = false;
        Destroy(visualCollider);

        Renderer renderer = visual.GetComponent<Renderer>();
        renderer.sharedMaterial = crateMaterial;
        var color = new MaterialPropertyBlock();
        color.SetColor("_BaseColor", Colors[kind]);
        renderer.SetPropertyBlock(color);
        Debug.Log(FormattableString.Invariant(
            $"Crate spawn {crate.name} at ({position.x:F3}, {position.y:F3}, {position.z:F3}) m."), crate);
    }
}
