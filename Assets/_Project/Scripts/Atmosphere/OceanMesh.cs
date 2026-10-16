using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class OceanMesh : MonoBehaviour
{
    [SerializeField] private int segments = 128;
    [SerializeField] private int rings = 64;
    [SerializeField] private float innerRadius = 2f;
    [SerializeField] private float outerRadius = 2500f;

    private void Awake()
    {
        float growth = Mathf.Pow(outerRadius / innerRadius, 1f / rings);

        var verts = new List<Vector3> { Vector3.zero };   // центр закриває дірку
        for (int r = 0; r <= rings; r++)
        {
            float radius = innerRadius * Mathf.Pow(growth, r);
            for (int s = 0; s < segments; s++)
            {
                float a = s * Mathf.PI * 2f / segments;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        var tris = new List<int>();

        // Центр -> перше кільце
        for (int s = 0; s < segments; s++)
        {
            int a = 1 + s;
            int b = 1 + (s + 1) % segments;
            tris.Add(0); tris.Add(b); tris.Add(a);
        }

        // Кільце -> кільце
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int sNext = (s + 1) % segments;
                int a0 = 1 + r * segments + s;
                int a1 = 1 + r * segments + sNext;
                int b0 = 1 + (r + 1) * segments + s;
                int b1 = 1 + (r + 1) * segments + sNext;

                tris.Add(a0); tris.Add(a1); tris.Add(b1);
                tris.Add(a0); tris.Add(b1); tris.Add(b0);
            }
        }

        var mesh = new Mesh { name = "OceanMesh" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(outerRadius * 2f, 100f, outerRadius * 2f));

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }
}