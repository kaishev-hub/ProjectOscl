using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Read the rope's break flags after its FixedUpdate, before landing callbacks.
[DefaultExecutionOrder(-90)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ElasticRope))]
public sealed class RescueMission : MonoBehaviour
{
    internal const string MissionScene = "Stage6";
    internal const string CompletedScene = "MissionCompleted";
    internal const string FailedScene = "GameOver";

    [SerializeField] private LakeCrateSpawner crateSpawner;
    [SerializeField] private DeliveryPlatform platform;
    [SerializeField] private Rigidbody droneBody;
    [SerializeField, Min(0f)] private float completionDelaySeconds = 0.8f;
    [SerializeField, Min(0f)] private float failureDelaySeconds = 1.5f;

    private readonly HashSet<MagneticCrate> remaining = new();
    private ElasticRope rope;
    private RopeMagnet magnet;
    private double startedAt;
    private double loadAt;
    private int total;
    private bool loadRequested;

    internal static string ResultScene { get; private set; }
    internal static string ResultMessage { get; private set; }
    internal static double ResultSeconds { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetResult()
    {
        ResultScene = null;
        ResultMessage = null;
        ResultSeconds = 0;
    }

    private void Awake()
    {
        ResetResult();
        startedAt = Time.realtimeSinceStartupAsDouble;
        rope = GetComponent<ElasticRope>();
        magnet = GetComponent<RopeMagnet>();
        Debug.Log(FormattableString.Invariant(
            $"Stage 6 mission start. Clock {startedAt:F3} s."), this);
    }

    private void Start()
    {
        // The spawner's Start runs first at execution order -300.
        if (crateSpawner != null)
            remaining.UnionWith(crateSpawner.GetComponentsInChildren<MagneticCrate>());
        total = remaining.Count;
        if (total == 0)
            Debug.LogError("Stage 6 has no mission crates. Check the Lake Crate Spawner.", this);
    }

    internal void RegisterLanding(MagneticCrate crate, DeliveryPlatform site, float impactSpeed)
    {
        if (!isActiveAndEnabled || ResultScene != null || !rope.TipConnected ||
            site != platform || !crate.ReadyForDelivery || !remaining.Remove(crate))
            return;

        double landedAt = Time.realtimeSinceStartupAsDouble;
        crate.SecureDelivery(site);
        int delivered = total - remaining.Count;
        Debug.Log(FormattableString.Invariant(
            $"Stage 6 delivery {delivered}/{total}: {crate.name}, elapsed {landedAt - startedAt:F3} s, clock {landedAt:F3} s, relative contact speed {impactSpeed:F2} m/s."), crate);

        if (remaining.Count == 0)
            Finish(CompletedScene, $"All {total} crates delivered.", landedAt, completionDelaySeconds);
    }

    private void FixedUpdate()
    {
        if (ResultScene != null || rope.TipConnected)
            return;

        string reason = FormattableString.Invariant(
            $"Rope link {rope.FirstBrokenLink:00} broke. Tension {rope.FirstBreakTension:F1} N exceeded the {rope.FirstBreakLimit:F1} N limit.");
        Finish(FailedScene, reason, Time.realtimeSinceStartupAsDouble, failureDelaySeconds);
    }

    private void Finish(string scene, string message, double endedAt, float delay)
    {
        ResultScene = scene;
        ResultMessage = message;
        ResultSeconds = endedAt - startedAt;
        loadAt = endedAt + delay;
        Debug.Log(FormattableString.Invariant(
            $"Stage 6 outcome {scene}. Elapsed {ResultSeconds:F3} s, clock {endedAt:F3} s. {message}"), this);
    }

    private void Update()
    {
        if (ResultScene == null || loadRequested || Time.realtimeSinceStartupAsDouble < loadAt)
            return;

        loadRequested = true;
        SceneManager.LoadSceneAsync(ResultScene, LoadSceneMode.Single);
    }

    private void OnGUI()
    {
        float width = Mathf.Min(365f, Screen.width - 24f);
        GUILayout.BeginArea(new Rect(12f, 12f, width, 190f));
        GUILayout.BeginVertical(GUI.skin.box);
        if (rope.isActiveAndEnabled && rope.LinkCount > 0)
        {
            GUILayout.Label($"Rope  {rope.LargestActiveTension:F1} N / {rope.BreakingLimitNewtons:F1} N limit");
            if (rope.LastBrokenLink > 0)
                GUILayout.Label($"Break  {rope.LastBreakTension:F1} / {rope.LastBreakLimit:F1} N");
        }
        if (magnet != null && rope.TipConnected)
            GUILayout.Label($"Magnet {(magnet.Armed ? "on" : "off")}  |  Cargo {magnet.PayloadMass:F0} kg");

        double elapsed = ResultScene == null ? Time.realtimeSinceStartupAsDouble - startedAt : ResultSeconds;
        GUILayout.Label($"Delivered {total - remaining.Count}/{total}  |  {elapsed:F1} s");
        if (ResultScene != null)
            GUILayout.Label(ResultScene == CompletedScene ? "All crates delivered" : "Rope broke");
        else if (platform != null && droneBody != null)
        {
            Vector3 offset = platform.transform.position - droneBody.position;
            GUILayout.Label($"Delivery pad  X {offset.x:+0.0;-0.0;0.0} m  Z {offset.z:+0.0;-0.0;0.0} m");
        }
        GUILayout.Label("Arrows: tilt   W/S: climb/descend   Space: magnet");
        GUILayout.EndVertical();
        GUILayout.EndArea();
    }
}
