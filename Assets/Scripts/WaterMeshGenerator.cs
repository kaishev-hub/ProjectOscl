using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterMeshGenerator : MonoBehaviour
{
    [Range(2, 512)] public int xVertexCount = 65;
    [Range(2, 512)] public int zVertexCount = 65;
    [Min(0.01f)] public float width = 96f;
    [Min(0.01f)] public float length = 96f;
    public Material waterMaterial;

    private Mesh generatedMesh;

    private void Start()
    {
        if (waterMaterial == null)
        {
            Debug.LogError("Assign a Water Material before entering Play Mode.", this);
            return;
        }

        int xCount = Mathf.Clamp(xVertexCount, 2, 512);
        int zCount = Mathf.Clamp(zVertexCount, 2, 512);
        float widthMetres = Mathf.Max(0.01f, width);
        float lengthMetres = Mathf.Max(0.01f, length);

        var vertices = new Vector3[xCount * zCount];
        var uvs = new Vector2[vertices.Length];
        var triangles = new int[(xCount - 1) * (zCount - 1) * 6];

        for (int z = 0; z < zCount; z++)
        {
            float v = z / (float)(zCount - 1);
            for (int x = 0; x < xCount; x++)
            {
                float u = x / (float)(xCount - 1);
                int i = z * xCount + x;
                vertices[i] = new Vector3(
                    (u - 0.5f) * widthMetres, 0f, (v - 0.5f) * lengthMetres);
                uvs[i] = new Vector2(u, v);
            }
        }

        int index = 0;
        for (int z = 0; z < zCount - 1; z++)
        {
            for (int x = 0; x < xCount - 1; x++)
            {
                int a = z * xCount + x;
                int b = a + 1;
                int c = a + xCount;
                int d = c + 1;

                triangles[index++] = a;
                triangles[index++] = c;
                triangles[index++] = b;
                triangles[index++] = b;
                triangles[index++] = c;
                triangles[index++] = d;
            }
        }

        generatedMesh = new Mesh { name = "Lake Water Grid" };
        generatedMesh.MarkDynamic();
        if (vertices.Length > 65535)
            generatedMesh.indexFormat = IndexFormat.UInt32;

        generatedMesh.vertices = vertices;
        generatedMesh.uv = uvs;
        generatedMesh.triangles = triangles;
        generatedMesh.RecalculateNormals();
        generatedMesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = generatedMesh;
        MeshRenderer waterRenderer = GetComponent<MeshRenderer>();
        waterRenderer.sharedMaterial = waterMaterial;

        Vector3 worldSize = waterRenderer.bounds.size;
        Vector3 spacing = transform.TransformVector(vertices[xCount + 1] - vertices[0]);
        float normalY = generatedMesh.normals[0].y;

        Debug.Log(
            $"Lake grid {xCount} × {zCount} | {generatedMesh.vertexCount} vertices | " +
            $"{generatedMesh.GetIndexCount(0) / 3} triangles | " +
            $"world X/Z size {worldSize.x:F2} × {worldSize.z:F2} m | " +
            $"X/Z spacing {Mathf.Abs(spacing.x):F2} × {Mathf.Abs(spacing.z):F2} m | " +
            $"first local normal Y {normalY:F2} | surface Y {transform.position.y:F2} m",
            this);
    }

    private void OnDestroy()
    {
        if (generatedMesh != null)
            Destroy(generatedMesh);
    }
}
