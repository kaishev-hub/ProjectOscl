using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(WaterMeshGenerator))]
public sealed class LakeTravellingWave : MonoBehaviour
{
    [Header("Wave along local +X")]
    [Min(0f)] public float amplitudeMetres = 0.75f;
    [Min(0f)] public float frequencyHertz = 0.5f;
    [Min(0.01f)] public float wavelengthMetres = 24f;

    [Header("Grading evidence")]
    [Min(0)] public int sampleVertexIndex = 2112;
    [Min(0.1f)] public float captureSeconds = 8f;

    private WaterMeshGenerator water;
    private Mesh mesh;
    private Vector3[] restVertices;
    private Vector3[] displacedVertices;
    private double waveStartTime;

    private bool captureRequested;
    private StringBuilder timeSeries;
    private StringBuilder snapshot;
    private string captureSettings;
    private int capturedVertex;
    private double captureEndTime;

    private float Amplitude => Mathf.Max(0f, amplitudeMetres);
    private float Frequency => Mathf.Max(0f, frequencyHertz);
    private float Wavelength => Mathf.Max(0.01f, wavelengthMetres);
    private double AngularFrequency => 2.0 * Math.PI * Frequency;
    private double WaveNumber => 2.0 * Math.PI / Wavelength;

    private static double Phase(float x, double waveNumber, double timePhase) => waveNumber * x - timePhase;

    private void Awake()
    {
        water = GetComponent<WaterMeshGenerator>();
        waveStartTime = Time.timeAsDouble;
    }

    private void Update()
    {
        double now = Time.timeAsDouble;
        if (mesh == null)
        {
            // The generator creates and owns this runtime mesh in Start.
            mesh = GetComponent<MeshFilter>().sharedMesh;
            if (mesh == null)
                return;

            restVertices = mesh.vertices;
            displacedVertices = new Vector3[restVertices.Length];
        }

        double elapsed = now - waveStartTime;
        float amplitude = Amplitude;
        double waveNumber = WaveNumber;
        double timePhase = AngularFrequency * elapsed;

        for (int i = 0; i < restVertices.Length; i++)
        {
            Vector3 vertex = restVertices[i];
            vertex.y += amplitude * (float)Math.Sin(Phase(vertex.x, waveNumber, timePhase));
            displacedVertices[i] = vertex;
        }

        ApplyVertices(displacedVertices);

        int frame = Time.frameCount;
        if (captureRequested)
            BeginCapture(elapsed, frame, amplitude, Frequency, Wavelength);

        if (timeSeries != null)
        {
            AppendSample(timeSeries, elapsed, frame, capturedVertex);
            if (elapsed >= captureEndTime)
                SaveCapture();
        }
    }

    // Analytic height and vertical speed for the horizontal lake surface.
    public bool TrySampleSurface(Vector3 worldPosition, double time, float edgeMargin,
        out float height, out float verticalSpeed)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        height = transform.position.y;
        verticalSpeed = 0f;
        if (Mathf.Abs(local.x) + edgeMargin > Mathf.Max(0.01f, water.width) * 0.5f ||
            Mathf.Abs(local.z) + edgeMargin > Mathf.Max(0.01f, water.length) * 0.5f)
            return false;

        if (isActiveAndEnabled)
        {
            double elapsed = time - waveStartTime;
            double omega = AngularFrequency;
            double phase = Phase(local.x, WaveNumber, omega * elapsed);
            float amplitude = Amplitude;
            height += transform.TransformVector(Vector3.up * (amplitude * (float)Math.Sin(phase))).y;
            verticalSpeed = transform.TransformVector(Vector3.up * (-amplitude * (float)(omega * Math.Cos(phase)))).y;
        }
        return true;
    }

    private void ApplyVertices(Vector3[] vertices)
    {
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    [ContextMenu("Capture Wave Evidence")]
    private void RequestCapture()
    {
        if (!Application.isPlaying || !isActiveAndEnabled)
        {
            Debug.LogWarning("Enable the wave and enter Play Mode before capturing.", this);
            return;
        }

        if (captureRequested || timeSeries != null)
        {
            Debug.LogWarning("A wave capture is already in progress.", this);
            return;
        }

        captureRequested = true;
    }

    private void BeginCapture(double elapsed, int frame, float amplitude, float frequency,
        float wavelength)
    {
        captureRequested = false;
        capturedVertex = Mathf.Clamp(sampleVertexIndex, 0, restVertices.Length - 1);
        captureEndTime = elapsed + Mathf.Max(0.1f, captureSeconds);

        const string header = "wave_time_s,frame,vertex_index,world_x_m,world_y_m,world_z_m,displacement_m";
        timeSeries = new StringBuilder().AppendLine(header);
        snapshot = new StringBuilder().AppendLine(header);
        captureSettings = FormattableString.Invariant(
            $"Unity editor {Application.unityVersion}\nAmplitude (m) {amplitude:R}\nFrequency (Hz) {frequency:R}\nWavelength (m) {wavelength:R}\nSample vertex {capturedVertex}\nFirst frame {frame}\nFirst wave time (s) {elapsed:F6}\n");

        // Stage 1 creates each row at one exact local Z, in increasing X order.
        float rowZ = restVertices[capturedVertex].z;
        for (int i = 0; i < restVertices.Length; i++)
        {
            if (restVertices[i].z == rowZ)
                AppendSample(snapshot, elapsed, frame, i);
        }

        Debug.Log($"Recording lake wave at vertex {capturedVertex}. Keep Play Mode running until the save message.", this);
    }

    private void AppendSample(StringBuilder csv, double elapsed, int frame, int index)
    {
        Vector3 world = transform.TransformPoint(displacedVertices[index]);
        float restWorldY = transform.TransformPoint(restVertices[index]).y;
        csv.AppendFormat(CultureInfo.InvariantCulture,
            "{0:F6},{1},{2},{3:F6},{4:F6},{5:F6},{6:F6}",
            elapsed, frame, index, world.x, world.y, world.z, world.y - restWorldY);
        csv.AppendLine();
    }

    private void SaveCapture()
    {
        string runName = "LakeWave-" + DateTime.UtcNow.ToString(
            "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        string folder = Path.Combine(Application.persistentDataPath, runName);

        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "time-series.csv"), timeSeries.ToString());
            File.WriteAllText(Path.Combine(folder, "spatial-snapshot.csv"), snapshot.ToString());
            File.WriteAllText(Path.Combine(folder, "settings.txt"), captureSettings);
            Debug.Log($"Lake wave evidence saved to {folder}", this);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Debug.LogError($"Could not save lake wave evidence to {folder}\n{exception.Message}", this);
        }
        finally
        {
            timeSeries = null;
            snapshot = null;
            captureSettings = null;
        }
    }

    private void OnDisable()
    {
        captureRequested = false;
        timeSeries = null;
        snapshot = null;
        captureSettings = null;

        if (mesh != null)
            ApplyVertices(restVertices);
    }
}
