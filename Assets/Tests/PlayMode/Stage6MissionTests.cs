using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class Stage6MissionTests
{
    // Keep the existing gameplay scripts in the predefined Assembly-CSharp.
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private Keyboard keyboard;

    [SetUp]
    public void AddKeyboard()
    {
        keyboard = InputSystem.AddDevice<Keyboard>();
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        InputSystem.RemoveDevice(keyboard);
    }

    [UnityTest]
    public IEnumerator WaveMatchesAmplitudePeriodWavelengthAndRenderedMesh()
    {
        yield return LoadMission();
        Component wave = Find("LakeWater", "LakeTravellingWave");
        Vector3 centre = wave.transform.position;
        double start = (double)Field(wave, "waveStartTime");

        Assert.That(SampleWaterHeight(wave, centre, start + 1), Is.EqualTo(centre.y - 0.15f).Within(0.001f));
        Assert.That(SampleWaterHeight(wave, centre, start + 3), Is.EqualTo(centre.y + 0.15f).Within(0.001f));
        Assert.That(SampleWaterHeight(wave, centre, start + 5), Is.EqualTo(centre.y - 0.15f).Within(0.001f));
        Assert.That(SampleWaterHeight(wave, centre + Vector3.right * 6f, start), Is.EqualTo(centre.y + 0.15f).Within(0.001f));
        Assert.That(SampleWaterHeight(wave, centre + Vector3.right * 18f, start), Is.EqualTo(centre.y - 0.15f).Within(0.001f));
        Assert.That(SampleWaterHeight(wave, centre + Vector3.right * 30f, start), Is.EqualTo(centre.y + 0.15f).Within(0.001f));

        Mesh mesh = wave.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(mesh.vertexCount, Is.EqualTo(65 * 65));
        Vector3 vertex = wave.transform.TransformPoint(mesh.vertices[2112]);
        Assert.That(vertex.y, Is.EqualTo(SampleWaterHeight(wave, vertex, Time.timeAsDouble)).Within(0.001f));
    }

    [UnityTest]
    public IEnumerator RopeReturnsToEquilibriumAndSupportsCrateWeight()
    {
        yield return LoadMission();
        Component rope = Find("ElasticRope", "ElasticRope");
        Component mission = Find("ElasticRope", "RescueMission");
        Component magnet = Find("ElasticRope", "RopeMagnet");
        Rigidbody drone = (Rigidbody)Field(mission, "droneBody");
        Rigidbody tip = Property<Rigidbody>(rope, "BottomBody");
        ((Behaviour)drone.GetComponent("DroneFlightController")).enabled = false;
        drone.constraints = RigidbodyConstraints.FreezeAll;
        drone.linearVelocity = Vector3.zero;
        drone.angularVelocity = Vector3.zero;
        ShiftRig(rope, drone, tip, new Vector3(163f, 19f, 88f));

        float g = Physics.gravity.magnitude;
        float LinkLength(int link) => InvokeLink(rope, "LinkLength", link);
        bool Settled(float payload)
        {
            float expectedTop = 0.6f + (25f + payload) * g / 3000f;
            return Mathf.Abs(LinkLength(1) - expectedTop) < 0.005f &&
                Property<float>(rope, "MaxNodeSpeed") < 0.03f &&
                Mathf.Abs(tip.position.x - drone.position.x) < 0.04f;
        }

        yield return Until(() => Settled(0f), "unloaded rope equilibrium");
        for (int link = 1; link <= 5; link++)
            Assert.That(LinkLength(link), Is.EqualTo(0.6f + (6 - link) * 5f * g / 3000f).Within(0.005f));

        drone.position += Vector3.right * 0.75f;
        Assert.That(Mathf.Abs(tip.position.x - drone.position.x), Is.GreaterThan(0.65f));
        yield return Until(() => Settled(0f), "equilibrium after shifting the mount", 15.0);

        Component crate = Crates().First(candidate => candidate.GetComponent<Rigidbody>().mass == 50f);
        StageCrate(crate, tip.position - Vector3.up * 0.2f);
        yield return Press(Key.Space);
        yield return Until(() => Property<int>(magnet, "AttachedCount") == 1, "50 kg cargo attached in air");
        yield return Until(() => Settled(50f), "loaded rope equilibrium", 15.0);
        Assert.That(InvokeLink(rope, "SampledTension", 1), Is.EqualTo(75f * g).Within(20f));
        Assert.That(Property<float>(rope, "LargestActiveTension"), Is.EqualTo(InvokeLink(rope, "SampledTension", 1)).Within(0.01f));
        Assert.That(Property<bool>(rope, "TipConnected"), Is.True);
    }

    [UnityTest]
    public IEnumerator DroneTiltsWithoutLosingAltitudeAndMovesOnBothAxes()
    {
        yield return LoadMission();
        Component rope = Find("ElasticRope", "ElasticRope");
        Component magnet = Find("ElasticRope", "RopeMagnet");
        Rigidbody drone = GameObject.Find("Drone").GetComponent<Rigidbody>();
        Behaviour flight = (Behaviour)drone.GetComponent("DroneFlightController");
        ((Behaviour)rope).enabled = false;
        ((Behaviour)magnet).enabled = false;
        flight.enabled = false;
        drone.position = new Vector3(96f, 25f, 88f);
        drone.rotation = Quaternion.identity;
        drone.linearVelocity = Vector3.zero;
        drone.angularVelocity = Vector3.zero;
        flight.enabled = true;

        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.UpArrow, Key.RightArrow));
        yield return new WaitForSeconds(1f);

        float upDot = Vector3.Dot(drone.rotation * Vector3.up, Vector3.up);
        Assert.That(upDot, Is.EqualTo(Mathf.Cos(Mathf.Sqrt(2f) * 20f * Mathf.Deg2Rad)).Within(0.02f));
        Assert.That(drone.linearVelocity.x, Is.GreaterThan(0.5f));
        Assert.That(drone.linearVelocity.z, Is.GreaterThan(0.5f));
        Assert.That(drone.position.y, Is.EqualTo(25f).Within(0.05f));

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        yield return new WaitForSeconds(0.5f);
        Assert.That(drone.linearVelocity.y, Is.LessThan(-0.2f));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        yield return new WaitForSeconds(1f);
        Assert.That(drone.linearVelocity.y, Is.GreaterThan(0.2f));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }

    private static float SampleWaterHeight(Component wave, Vector3 position, double time)
    {
        var parameters = new object[] { position, time, 0f, 0f, 0f };
        Assert.That(wave.GetType().GetMethod("TrySampleSurface", Instance).Invoke(wave, parameters), Is.EqualTo(true));
        return (float)parameters[3];
    }

    private static float InvokeLink(Component rope, string method, int index) =>
        (float)rope.GetType().GetMethod(method, Instance).Invoke(rope, new object[] { index });

    [UnityTest]
    public IEnumerator DeliversTwoWithOneReleaseThenCompletesAndRestarts()
    {
        yield return LoadMission();
        Component magnet = Find("ElasticRope", "RopeMagnet");
        Component mission = Find("ElasticRope", "RescueMission");
        Component rope = Find("ElasticRope", "ElasticRope");
        Rigidbody drone = (Rigidbody)Field(mission, "droneBody");
        Rigidbody tip = Property<Rigidbody>(rope, "BottomBody");
        BoxCollider deck = GameObject.Find("Delivery Platform").GetComponent<BoxCollider>();
        Component[] crates = Crates();
        Assert.That(crates.Length, Is.EqualTo(6));

        // Stage pickups over the deck so the test exercises the real magnet and collisions without piloting.
        ((Behaviour)drone.GetComponent("DroneFlightController")).enabled = false;
        drone.constraints = RigidbodyConstraints.FreezeAll;
        drone.linearVelocity = Vector3.zero;
        drone.angularVelocity = Vector3.zero;
        foreach (Component crate in crates)
            ((Behaviour)crate.GetComponent("FloatingCrate")).enabled = false;

        Vector3 pad = deck.bounds.center + Vector3.up * deck.bounds.extents.y;
        ShiftRig(rope, drone, tip, pad + Vector3.up * 2.2f);
        yield return new WaitForSeconds(0.5f);

        Component first = crates[0];
        Component second = crates[1];
        Assert.That(first.GetComponent<Rigidbody>().mass, Is.EqualTo(10f));
        Assert.That(second.GetComponent<Rigidbody>().mass, Is.EqualTo(10f));
        StageCrate(first, tip.position - Vector3.up * 0.1f);
        StageCrate(second, first.GetComponent<Rigidbody>().position + Vector3.right * 0.58f);

        yield return Press(Key.Space);
        yield return Until(() => Property<int>(magnet, "AttachedCount") == 2, "two attached crates");
        Assert.That(Property<int>(magnet, "ChainCount"), Is.EqualTo(1));
        Assert.That(crates.Count(IsDelivered), Is.Zero);

        yield return Press(Key.Space);
        yield return Until(() => IsDelivered(first) && IsDelivered(second), "two landings from one Space release");
        Assert.That(Property<bool>(magnet, "Armed"), Is.False);
        Assert.That(crates.Count(IsDelivered), Is.EqualTo(2));

        Rigidbody firstBody = first.GetComponent<Rigidbody>();
        Vector3 deliveredPosition = firstBody.position;
        Assert.That(first.GetComponentInChildren<Renderer>().enabled, Is.True);
        Assert.That(firstBody.isKinematic, Is.True);
        ShiftRig(rope, drone, tip, deliveredPosition + Vector3.up * 0.25f);
        yield return Press(Key.Space);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Assert.That(Property<bool>(magnet, "Armed"), Is.True);
        Assert.That(Property<int>(magnet, "AttachedCount"), Is.Zero);
        Assert.That(Property<int>(magnet, "PullingCount"), Is.Zero);
        Assert.That(firstBody.position, Is.EqualTo(deliveredPosition));
        Assert.That(crates.Count(IsDelivered), Is.EqualTo(2));
        yield return Press(Key.Space);

        Vector3[] offsets =
        {
            new(-2.8f, 0f, -2.8f), new(2.8f, 0f, -2.8f),
            new(-2.8f, 0f, 2.8f), new(2.8f, 0f, 2.8f)
        };
        for (int i = 2; i < crates.Length; i++)
        {
            Component crate = crates[i];
            ShiftRig(rope, drone, tip, pad + offsets[i - 2] + Vector3.up * 2.2f);
            StageCrate(crate, tip.position - Vector3.up * 0.1f);
            yield return Press(Key.Space);
            yield return Until(() => Property<int>(magnet, "AttachedCount") == 1, "single crate attachment");
            yield return Press(Key.Space);
            yield return Until(() => IsDelivered(crate), "single crate landing");
            Assert.That(crates.Count(IsDelivered), Is.EqualTo(i + 1));
        }

        Type missionType = mission.GetType();
        double landedSeconds = Result<double>(missionType, "ResultSeconds");
        Assert.That(landedSeconds, Is.GreaterThan(0));
        Assert.That(Result<string>(missionType, "ResultScene"), Is.EqualTo("MissionCompleted"));
        yield return Until(() => SceneManager.GetActiveScene().name == "MissionCompleted", "completion scene");
        Assert.That(Result<double>(missionType, "ResultSeconds"), Is.EqualTo(landedSeconds));

        double restartedAt = Time.realtimeSinceStartupAsDouble;
        yield return Press(Key.R);
        yield return Until(() => SceneManager.GetActiveScene().name == "Stage6", "restart from completion");
        yield return null;
        AssertFreshMission(missionType, restartedAt);
    }

    [UnityTest]
    public IEnumerator RopeBreakShowsCauseAfterDelayAndRestarts()
    {
        yield return LoadMission();
        Component mission = Find("ElasticRope", "RescueMission");
        Component rope = Find("ElasticRope", "ElasticRope");
        Type missionType = mission.GetType();
        // Lower the live threshold and let the existing solver produce the break.
        FieldInfo limit = rope.GetType().GetField("breakingLimitNewtons", Instance);
        limit.SetValue(rope, 100f);
        yield return Until(() => Result<string>(missionType, "ResultScene") == "GameOver", "rope break result");

        double endedAt = (double)Field(mission, "startedAt") + Result<double>(missionType, "ResultSeconds");
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Stage6"));
        Assert.That(Result<string>(missionType, "ResultMessage"), Does.Contain("broke"));
        Assert.That(Result<string>(missionType, "ResultMessage"), Does.Contain("100.0 N"));
        Assert.That(Property<float>(rope, "FirstBreakTension"), Is.GreaterThan(Property<float>(rope, "FirstBreakLimit")));
        yield return Until(() => SceneManager.GetActiveScene().name == "GameOver", "failure scene");
        Assert.That(Time.realtimeSinceStartupAsDouble - endedAt, Is.GreaterThanOrEqualTo(1.5));

        double restartedAt = Time.realtimeSinceStartupAsDouble;
        yield return Press(Key.R);
        yield return Until(() => SceneManager.GetActiveScene().name == "Stage6", "restart from GameOver");
        yield return null;
        AssertFreshMission(missionType, restartedAt);
    }

    [UnityTest]
    public IEnumerator MagnetStopsPullingWhenCrateLeavesRange()
    {
        yield return LoadMission();
        Component magnet = Find("ElasticRope", "RopeMagnet");
        Component mission = Find("ElasticRope", "RescueMission");
        Component rope = Find("ElasticRope", "ElasticRope");
        Rigidbody drone = (Rigidbody)Field(mission, "droneBody");
        Rigidbody tip = Property<Rigidbody>(rope, "BottomBody");
        ((Behaviour)drone.GetComponent("DroneFlightController")).enabled = false;
        drone.constraints = RigidbodyConstraints.FreezeAll;
        drone.linearVelocity = Vector3.zero;
        ShiftRig(rope, drone, tip, new Vector3(163f, 16f, 88f));
        yield return new WaitForSeconds(0.5f);

        Component crate = Crates()[0];
        StageCrate(crate, tip.position + Vector3.right * 0.9f);
        yield return Press(Key.Space);
        yield return Until(() => Property<int>(magnet, "PullingCount") == 1, "magnet attraction");
        Assert.That(Property<int>(magnet, "AttachedCount"), Is.Zero);

        StageCrate(crate, tip.position + Vector3.right * 4f);
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Assert.That(Property<bool>(magnet, "Armed"), Is.True);
        Assert.That(Property<int>(magnet, "PullingCount"), Is.Zero);
        Assert.That(Property<int>(magnet, "AttachedCount"), Is.Zero);
    }

    [UnityTest]
    public IEnumerator WhirlwindDropletsRiseAndExpire()
    {
        yield return LoadMission();
        Component whirlwind = Find("Lake Whirlwind", "LakeWhirlwind");
        yield return Until(() => whirlwind.GetComponentsInChildren<Rigidbody>().Length > 0, "droplet emission");

        Rigidbody drop = whirlwind.GetComponentsInChildren<Rigidbody>()[0];
        Assert.That(drop.useGravity, Is.True);
        Assert.That(drop.linearDamping, Is.EqualTo(1f));
        Assert.That(drop.GetComponentInChildren<Collider>(), Is.Null);
        Assert.That(drop.linearVelocity.y, Is.GreaterThan(0f));
        float initialHeight = drop.position.y;
        yield return new WaitForSeconds(0.5f);
        Assert.That(drop.position.y - initialHeight, Is.GreaterThan(0.5f));

        whirlwind.GetType().GetField("emissionPerSecond", Instance).SetValue(whirlwind, 0f);
        yield return Until(() => whirlwind.GetComponentsInChildren<Rigidbody>().Length == 0, "droplet expiration");
    }

    private IEnumerator Press(Key key)
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
    }

    private static IEnumerator LoadMission()
    {
        void SetSeed(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Stage6")
            {
                Component spawner = Find("Lake Crates", "LakeCrateSpawner");
                spawner.GetType().GetField("randomizeSeed", Instance).SetValue(spawner, false);
            }
        }

        SceneManager.sceneLoaded += SetSeed;
        try
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Stage6", LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            yield return load;
        }
        finally
        {
            SceneManager.sceneLoaded -= SetSeed;
        }
        yield return null;
    }

    private static IEnumerator Until(Func<bool> condition, string expected, double timeout = 8.0)
    {
        double deadline = Time.realtimeSinceStartupAsDouble + timeout;
        while (!condition() && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;

        Assert.That(condition(), Is.True, $"Timed out waiting for {expected}.");
    }

    private static void ShiftRig(Component rope, Rigidbody drone, Rigidbody tip, Vector3 target)
    {
        Vector3 offset = target - tip.position;
        drone.position += offset;
        foreach (Rigidbody node in rope.GetComponentsInChildren<Rigidbody>())
        {
            node.position += offset;
            node.linearVelocity = Vector3.zero;
            node.angularVelocity = Vector3.zero;
        }
    }

    private static void StageCrate(Component crate, Vector3 position)
    {
        Rigidbody body = crate.GetComponent<Rigidbody>();
        body.position = position;
        body.rotation = Quaternion.identity;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.WakeUp();
    }

    private static void AssertFreshMission(Type missionType, double restartedAt)
    {
        Assert.That(Result<string>(missionType, "ResultScene"), Is.Null);
        Assert.That(Result<double>(missionType, "ResultSeconds"), Is.Zero);
        Assert.That((double)Field(Find("ElasticRope", "RescueMission"), "startedAt"),
            Is.GreaterThanOrEqualTo(restartedAt));
        Assert.That(Crates().Length, Is.EqualTo(6));
        Assert.That(Crates().Any(IsDelivered), Is.False);
        Assert.That(Crates().Any(crate => crate.GetComponent<Rigidbody>().isKinematic), Is.False);
        Assert.That(Property<bool>(Find("ElasticRope", "RopeMagnet"), "Armed"), Is.False);
        Assert.That(Property<float>(Find("ElasticRope", "ElasticRope"), "BreakingLimitNewtons"), Is.EqualTo(2200f));
    }

    private static bool IsDelivered(Component crate) =>
        Property<Component>(crate, "DeliverySite") != null;

    private static Component[] Crates() =>
        GameObject.Find("Lake Crates").GetComponentsInChildren<Rigidbody>()
            .Select(body => body.GetComponent("MagneticCrate"))
            .Where(crate => crate != null)
            .OrderBy(crate => crate.GetComponent<Rigidbody>().mass)
            .ThenBy(crate => crate.name)
            .ToArray();

    private static Component Find(string objectName, string componentName) =>
        GameObject.Find(objectName).GetComponent(componentName);

    private static object Field(Component component, string name) =>
        component.GetType().GetField(name, Instance).GetValue(component);

    private static T Property<T>(Component component, string name) =>
        (T)component.GetType().GetProperty(name, Instance).GetValue(component);

    private static T Result<T>(Type missionType, string name) =>
        (T)missionType.GetProperty(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
}
