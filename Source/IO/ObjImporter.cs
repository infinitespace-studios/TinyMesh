using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;

namespace TinyMesh.IO;

/// <summary>A single named object from an OBJ import.</summary>
public class ObjImportObject
{
    public string Name { get; set; }
    public HalfEdgeMesh Mesh { get; set; }
}

/// <summary>Result of an OBJ import containing one or more objects and optional texture path.</summary>
public class ObjImportResult
{
    public List<ObjImportObject> Objects { get; set; } = new();
    /// <summary>Resolved path to the texture referenced by map_Kd in the MTL file, or null.</summary>
    public string TexturePath { get; set; }

    /// <summary>Convenience: returns the first object's mesh, or null.</summary>
    public HalfEdgeMesh Mesh => Objects.Count > 0 ? Objects[0].Mesh : null;
}

public static class ObjImporter
{
    private const int MaxVertices = 1_000_000;
    private const int MaxFaces = 1_000_000;

    public static HalfEdgeMesh Import(string path)
    {
        try
        {
        var result = ImportWithMaterial(path);
        // If single object, return it directly; if multiple, merge into one for backward compat
        if (result.Objects.Count == 1)
            return result.Objects[0].Mesh;

        // Merge all objects into a single mesh
        var merged = new HalfEdgeMesh();
        foreach (var obj in result.Objects)
        {
            var vertexMap = new Dictionary<int, Vertex>();
            foreach (var v in obj.Mesh.Vertices)
                vertexMap[v.Id] = merged.AddVertex(v.Position);
            foreach (var face in obj.Mesh.Faces)
            {
                var verts = new List<Vertex>();
                foreach (var v in face.GetVertices())
                    verts.Add(vertexMap[v.Id]);
                var newFace = merged.AddFace(verts.ToArray());
                if (obj.Mesh.HasPerVertexUVs)
                {
                    var srcEdges = face.GetEdges().ToList();
                    var dstEdges = newFace.GetEdges().ToList();
                    for (int ei = 0; ei < srcEdges.Count && ei < dstEdges.Count; ei++)
                    {
                        if (obj.Mesh.HalfEdgeUVs.TryGetValue(srcEdges[ei].Id, out var cuv))
                            merged.SetCornerUV(dstEdges[ei], cuv);
                    }
                }
                else
                {
                    var uv = obj.Mesh.GetFacePaletteUV(face);
                    merged.SetFacePaletteUV(newFace, uv);
                }
            }
        }
        merged.RecalculateNormals();
        return merged;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException or OverflowException or IOException)
        {
            throw new InvalidDataException("Failed to load OBJ file", ex);
        }
    }

    public static ObjImportResult ImportWithMaterial(string path)
    {
        try
        {
        // Global vertex/texcoord lists (OBJ indices are global across all objects)
        var allVertices = new List<Vector3>();
        var texCoords = new List<Vector2>();
        string mtlLib = null;
        var dir = Path.GetDirectoryName(path) ?? ".";
        var defaultName = Path.GetFileNameWithoutExtension(path);

        // Per-object tracking
        var objects = new List<(string name, List<(int[] vertIndices, int[] vtIndices)> faces)>();
        (string name, List<(int[] vertIndices, int[] vtIndices)> faces) current = (null, null);

        void EnsureCurrentObject(string name)
        {
            if (current.faces == null)
            {
                current = (name ?? defaultName, new List<(int[], int[])>());
                objects.Add(current);
            }
        }

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                continue;

            switch (parts[0])
            {
                case "o" when parts.Length >= 2:
                {
                    var objName = string.Join(' ', parts, 1, parts.Length - 1);
                    current = (objName, new List<(int[], int[])>());
                    objects.Add(current);
                    break;
                }
                case "v" when parts.Length >= 4:
                {
                    float x = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float y = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    float z = float.Parse(parts[3], CultureInfo.InvariantCulture);
                    allVertices.Add(new Vector3(x, y, z));
                    if (allVertices.Count > MaxVertices)
                        throw new InvalidDataException($"OBJ file exceeds maximum vertex count of {MaxVertices}");
                    break;
                }
                case "vt" when parts.Length >= 3:
                {
                    float u = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    float v = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    texCoords.Add(new Vector2(u, v));
                    break;
                }
                case "mtllib" when parts.Length >= 2:
                {
                    mtlLib = string.Join(' ', parts, 1, parts.Length - 1);
                    break;
                }
                case "f" when parts.Length >= 4:
                {
                    EnsureCurrentObject(null);

                    var vertIndices = new int[parts.Length - 1];
                    var vtIndicesArr = new int[parts.Length - 1];
                    for (int i = 0; i < vtIndicesArr.Length; i++)
                        vtIndicesArr[i] = -1;

                    for (int i = 1; i < parts.Length; i++)
                    {
                        var component = parts[i].Split('/');
                        int vertIndex = int.Parse(component[0], CultureInfo.InvariantCulture);
                        if (vertIndex < 0)
                            vertIndex = allVertices.Count + vertIndex;
                        else
                            vertIndex -= 1;
                        vertIndices[i - 1] = vertIndex;

                        if (vertIndex < 0 || vertIndex >= allVertices.Count)
                            throw new InvalidDataException($"OBJ face references invalid vertex index: {vertIndex}");

                        if (component.Length >= 2 && !string.IsNullOrEmpty(component[1]))
                        {
                            int vtIdx = int.Parse(component[1], CultureInfo.InvariantCulture);
                            vtIdx = vtIdx < 0 ? texCoords.Count + vtIdx : vtIdx - 1;
                            if (vtIdx < 0 || vtIdx >= texCoords.Count)
                                throw new InvalidDataException($"OBJ face references invalid UV index: {vtIdx}");
                            vtIndicesArr[i - 1] = vtIdx;
                        }
                    }
                    current.faces.Add((vertIndices, vtIndicesArr));
                    if (current.faces.Count > MaxFaces)
                        throw new InvalidDataException($"OBJ file exceeds maximum face count of {MaxFaces}");
                    break;
                }
            }
        }

        // Build meshes per object
        var result = new ObjImportResult();
        foreach (var (objName, faces) in objects)
        {
            var mesh = new HalfEdgeMesh();
            // Map global vertex index → local Vertex (only vertices used by this object)
            var globalToLocal = new Dictionary<int, Vertex>();

            foreach (var (vertIndices, vtIndices) in faces)
            {
                var faceVerts = new Vertex[vertIndices.Length];
                for (int i = 0; i < vertIndices.Length; i++)
                {
                    int gi = vertIndices[i];
                    if (!globalToLocal.TryGetValue(gi, out var localVert))
                    {
                        localVert = mesh.AddVertex(allVertices[gi]);
                        globalToLocal[gi] = localVert;
                    }
                    faceVerts[i] = localVert;
                }

                var face = mesh.AddFace(faceVerts);

                // Check if all corners have the same UV (palette mode) or different (per-corner mode)
                bool hasAnyUV = false;
                bool allSame = true;
                int firstValid = -1;
                for (int i = 0; i < vtIndices.Length; i++)
                {
                    if (vtIndices[i] >= 0)
                    {
                        hasAnyUV = true;
                        if (firstValid < 0)
                            firstValid = vtIndices[i];
                        else if (vtIndices[i] != firstValid)
                            allSame = false;
                    }
                }

                if (hasAnyUV)
                {
                    if (allSame && firstValid >= 0 && firstValid < texCoords.Count)
                    {
                        mesh.SetFacePaletteUV(face, texCoords[firstValid]);
                    }
                    else
                    {
                        var edges = face.GetEdges().ToList();
                        for (int i = 0; i < vtIndices.Length && i < edges.Count; i++)
                        {
                            if (vtIndices[i] >= 0 && vtIndices[i] < texCoords.Count)
                                mesh.SetCornerUV(edges[i], texCoords[vtIndices[i]]);
                        }
                    }
                }
            }

            mesh.RecalculateNormals();
            result.Objects.Add(new ObjImportObject { Name = objName, Mesh = mesh });
        }

        // Resolve texture path from MTL
        if (mtlLib != null)
        {
            var mtlPath = SafeResolvePath(dir, mtlLib);
            if (File.Exists(mtlPath))
                result.TexturePath = ParseMtlForTexture(mtlPath, dir);
        }

        return result;
        }
        catch (InvalidDataException) { throw; }
        catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException or OverflowException or IOException)
        {
            throw new InvalidDataException("Failed to load OBJ file", ex);
        }
    }

    private static string ParseMtlForTexture(string mtlPath, string dir)
    {
        foreach (var rawLine in File.ReadLines(mtlPath))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("map_Kd ", StringComparison.OrdinalIgnoreCase))
            {
                var texFile = line.Substring(7).Trim();
                var resolved = SafeResolvePath(dir, texFile);
                if (File.Exists(resolved))
                    return resolved;
            }
        }
        return null;
    }

    private static string SafeResolvePath(string baseDir, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            throw new InvalidDataException("Empty path reference");
        if (Path.IsPathRooted(relativePath))
            throw new InvalidDataException($"Absolute path not allowed: {relativePath}");
        var full = Path.GetFullPath(Path.Combine(baseDir, relativePath));
        var baseFull = Path.GetFullPath(baseDir) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(baseFull))
            throw new InvalidDataException($"Path escapes base directory: {relativePath}");
        return full;
    }
}
