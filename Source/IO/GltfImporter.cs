using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using SharpGLTF.Schema2;
using TinyMesh.Core.Mesh;

namespace TinyMesh.IO;

public static class GltfImporter
{
    public static HalfEdgeMesh Import(string path)
    {
        var model = ModelRoot.Load(path);
        var mesh = new HalfEdgeMesh();

        // Track unique positions to merge duplicate vertices
        var positionToVertex = new Dictionary<(float, float, float), Vertex>();
        var indexToVertex = new Dictionary<int, Vertex>();

        foreach (var gltfMesh in model.LogicalMeshes)
        {
            foreach (var primitive in gltfMesh.Primitives)
            {
                var positions = primitive.GetVertexAccessor("POSITION")?.AsVector3Array();
                if (positions == null) continue;

                var indices = primitive.GetIndexAccessor()?.AsIndicesArray();

                // Map each glTF vertex index to our mesh vertex
                indexToVertex.Clear();
                for (int i = 0; i < positions.Count; i++)
                {
                    var p = positions[i];
                    var key = (p.X, p.Y, p.Z);
                    if (!positionToVertex.TryGetValue(key, out var vertex))
                    {
                        vertex = mesh.AddVertex(new Vector3(p.X, p.Y, p.Z));
                        positionToVertex[key] = vertex;
                    }
                    indexToVertex[i] = vertex;
                }

                if (indices != null)
                {
                    // Triangles
                    for (int i = 0; i + 2 < indices.Count; i += 3)
                    {
                        var v0 = indexToVertex[(int)indices[i]];
                        var v1 = indexToVertex[(int)indices[i + 1]];
                        var v2 = indexToVertex[(int)indices[i + 2]];

                        // Skip degenerate triangles
                        if (v0 == v1 || v1 == v2 || v0 == v2)
                            continue;

                        mesh.AddFace(v0, v1, v2);
                    }
                }
                else
                {
                    // Non-indexed: every 3 vertices form a triangle
                    for (int i = 0; i + 2 < positions.Count; i += 3)
                    {
                        var v0 = indexToVertex[i];
                        var v1 = indexToVertex[i + 1];
                        var v2 = indexToVertex[i + 2];

                        if (v0 == v1 || v1 == v2 || v0 == v2)
                            continue;

                        mesh.AddFace(v0, v1, v2);
                    }
                }
            }
        }

        mesh.RecalculateNormals();
        return mesh;
    }
}
