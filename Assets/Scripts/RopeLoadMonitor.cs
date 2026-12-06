using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ElasticRope), typeof(RopeMagnet))]
public sealed class RopeLoadMonitor : MonoBehaviour
{
    [SerializeField] private Rigidbody droneBody;
    [SerializeField] private bool recordCsv;

    private ElasticRope rope;
    private RopeMagnet magnet;
    private StreamWriter csv;
    private readonly StringBuilder row = new();

    private void Awake()
    {
        rope = GetComponent<ElasticRope>();
        magnet = GetComponent<RopeMagnet>();
    }

    private void FixedUpdate()
    {
        if (!recordCsv || !rope.isActiveAndEnabled || rope.LinkCount == 0)
        {
            if (csv != null)
                CloseCsv();
            return;
        }

        if (csv == null && !OpenCsv())
            return;

        row.Clear();
        var culture = CultureInfo.InvariantCulture;
        float droneSpeed = droneBody != null ? droneBody.linearVelocity.magnitude : 0f;
        row.AppendFormat(culture, "{0:F3},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3},{6:F3},{7:F3}",
            Time.fixedTimeAsDouble, rope.BreakingLimitNewtons, rope.MovableRopeMass, magnet.PayloadMass,
            magnet.PayloadWaterSupport, Physics.gravity.magnitude, rope.MaxNodeSpeed, magnet.MaxPayloadSpeed);
        row.AppendFormat(culture, ",{0:F3},{1},{2},{3:F3},{4},{5:F3}",
            droneSpeed, magnet.AttachedCount, rope.TipConnected ? 1 : 0, rope.LargestActiveTension,
            rope.LargestActiveLink, rope.MountReaction.y);
        bool brokeThisStep = false;
        for (int link = 1; link <= rope.LinkCount; link++)
        {
            bool linkBroke = rope.BrokeThisStep(link);
            brokeThisStep |= linkBroke;
            row.AppendFormat(culture, ",{0:F5},{1:F3},{2},{3}", rope.LinkLength(link),
                rope.SampledTension(link), rope.IsLinkActive(link) ? 1 : 0, linkBroke ? 1 : 0);
        }

        try
        {
            csv.WriteLine(row.ToString());
            if (brokeThisStep)
                csv.Flush();
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            StopRecording(exception);
        }
    }

    private bool OpenCsv()
    {
        string filename = $"rescue-rope-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.csv";
        string path = Path.Combine(Application.persistentDataPath, filename);
        try
        {
            csv = new StreamWriter(path, false);
            var header = new StringBuilder(
                "time_s,limit_n,rope_kg,payload_kg,payload_water_n,g_mps2,max_node_mps,max_payload_mps," +
                "drone_mps,attached_count,tip_connected,peak_active_n,peak_active_link,mount_fy_n");
            for (int link = 1; link <= rope.LinkCount; link++)
                header.Append($",link_{link}_length_m,link_{link}_n,link_{link}_active,link_{link}_broke");
            csv.WriteLine(header.ToString());
            Debug.Log($"Rope CSV. Scene exit or Stop closes the file.\n{path}", this);
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            StopRecording(exception);
            return false;
        }
    }

    private void StopRecording(Exception exception)
    {
        recordCsv = false;
        Debug.LogWarning($"rope CSV stopped. {exception.Message}", this);
        CloseCsv();
    }

    private void OnDisable() => CloseCsv();

    private void CloseCsv()
    {
        try
        {
            csv?.Dispose();
        }
        catch (IOException exception)
        {
            Debug.LogWarning($"Could not close the rope CSV. {exception.Message}", this);
        }
        finally
        {
            csv = null;
        }
    }
}
