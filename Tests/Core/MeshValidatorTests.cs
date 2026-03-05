using System;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class MeshValidatorTests
{
    #region Valid Mesh Tests

    [Fact]
    public void Validate_ValidCube_ReturnsNoIssues()
    {
        var mesh = PrimitiveFactory.CreateCube();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, $"Cube should be valid but got: {result}");
        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Validate_ValidSphere_ReturnsNoIssues()
    {
        var mesh = PrimitiveFactory.CreateUVSphere();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, $"Sphere should be valid but got: {result}");
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_ValidTorus_ReturnsNoIssues()
    {
        var mesh = PrimitiveFactory.CreateTorus();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, $"Torus should be valid but got: {result}");
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_EmptyMesh_ReturnsValid()
    {
        var mesh = new HalfEdgeMesh();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Validate_SingleTriangle_ReturnsValid()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v1, v2);

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, $"Single triangle should be valid but got: {result}");
    }

    #endregion

    #region Degenerate Face Detection

    [Fact]
    public void Validate_DetectsDegenerateFaces_CollinearVertices()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(2, 0, 0)); // collinear — zero area
        mesh.AddFace(v0, v1, v2);

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("degenerate", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_DetectsDegenerateFaces_CoincidentVertices()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(0, 0, 0)); // same position as v0
        var v2 = mesh.AddVertex(new Vector3(1, 0, 0));
        mesh.AddFace(v0, v1, v2);

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("degenerate", StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region Orphan Vertex Detection

    [Fact]
    public void Validate_DetectsOrphanVertices()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v1, v2);

        // Add orphan vertex not connected to any face
        mesh.AddVertex(new Vector3(5, 5, 5));

        var result = MeshValidator.Validate(mesh);

        // Orphan vertices have null OutgoingEdge, which triggers a warning
        Assert.Contains(result.Warnings, w => w.Contains("OutgoingEdge is null"));
    }

    #endregion

    #region Non-Manifold Detection

    [Fact]
    public void Validate_DetectsNonManifoldEdges()
    {
        // Build a "bowtie" non-manifold: three triangles sharing the same edge
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0.5f, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0.5f, -1, 0));
        var v4 = mesh.AddVertex(new Vector3(0.5f, 0, 1));

        mesh.AddFace(v0, v1, v2);
        mesh.AddFace(v1, v0, v3);
        // Third face shares the v0-v1 edge, making it non-manifold
        mesh.AddFace(v0, v1, v4);

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("non-manifold", StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region Twin Consistency

    [Fact]
    public void Validate_DetectsBrokenTwinConsistency()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(1, 1, 0));
        mesh.AddFace(v0, v1, v2);
        mesh.AddFace(v1, v0, v3);

        // Break twin consistency: find a twin pair and corrupt it
        var he = mesh.HalfEdges.First(e => e.Twin != null);
        var originalTwin = he.Twin;
        // Point twin's twin to itself instead of back to he
        originalTwin.Twin = originalTwin;

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Twin.Twin does not point back"));
    }

    [Fact]
    public void Validate_DetectsTwinVertexInconsistency()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(1, 1, 0));
        mesh.AddFace(v0, v1, v2);
        mesh.AddFace(v1, v0, v3);

        // Break twin-vertex consistency by pointing Twin.Twin to a different edge.
        // This makes he.Twin.Destination (== Twin.Twin.Origin) differ from he.Origin.
        var he = mesh.HalfEdges.First(e => e.Twin != null);
        var otherEdge = mesh.HalfEdges.First(e => e != he && e != he.Twin && e.Origin != he.Origin);
        he.Twin.Twin = otherEdge;

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
    }

    #endregion

    #region Next/Previous Consistency

    [Fact]
    public void Validate_DetectsBrokenNextPreviousConsistency()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2);

        // Break next/previous: swap the Previous pointer of one edge
        var edges = face.GetEdges().ToList();
        edges[1].Previous = edges[1]; // self-loop breaks consistency

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors,
            e => e.Contains("Previous.Next does not point back") ||
                 e.Contains("Next.Previous does not point back"));
    }

    #endregion

    #region Face Loop Closure

    [Fact]
    public void Validate_DetectsBrokenFaceLoop()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2);

        // Break the loop by nulling a Next pointer
        var edges = face.GetEdges().ToList();
        edges[2].Next = null;

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Edge loop does not close"));
    }

    [Fact]
    public void Validate_DetectsNullFaceEdge()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        var face = mesh.AddFace(v0, v1, v2);

        face.Edge = null;

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Edge reference is null"));
    }

    #endregion

    #region Vertex Outgoing Edge

    [Fact]
    public void Validate_DetectsVertexOutgoingEdgeMismatch()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v1, v2);

        // Point v0's outgoing edge to an edge that originates at v1
        v0.OutgoingEdge = v1.OutgoingEdge;

        var result = MeshValidator.Validate(mesh);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("OutgoingEdge.Origin") && e.Contains("!= this vertex"));
    }

    #endregion

    #region Duplicate Vertices

    [Fact]
    public void Validate_WarnsDuplicateVertices()
    {
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0, 1, 0));
        mesh.AddFace(v0, v1, v2);

        // Add a duplicate vertex at (nearly) the same position as v0
        mesh.AddVertex(new Vector3(0, 0, 0.00001f));

        var result = MeshValidator.Validate(mesh);

        Assert.Contains(result.Warnings, w => w.Contains("share the same position"));
    }

    [Fact]
    public void HasDuplicateVertices_WithDuplicates_ReturnsTrue()
    {
        var mesh = new HalfEdgeMesh();
        mesh.AddVertex(new Vector3(1, 2, 3));
        mesh.AddVertex(new Vector3(1, 2, 3));

        Assert.True(MeshValidator.HasDuplicateVertices(mesh));
    }

    [Fact]
    public void HasDuplicateVertices_WithoutDuplicates_ReturnsFalse()
    {
        var mesh = PrimitiveFactory.CreateCube();

        Assert.False(MeshValidator.HasDuplicateVertices(mesh));
    }

    #endregion

    #region Consistent Winding

    [Fact]
    public void Validate_DetectsInconsistentWinding()
    {
        // Build a valid closed tetrahedron, then corrupt winding
        var mesh = new HalfEdgeMesh();
        var v0 = mesh.AddVertex(new Vector3(0, 0, 0));
        var v1 = mesh.AddVertex(new Vector3(1, 0, 0));
        var v2 = mesh.AddVertex(new Vector3(0.5f, 1, 0));
        var v3 = mesh.AddVertex(new Vector3(0.5f, 0.5f, 1));

        mesh.AddFace(v0, v1, v2);
        mesh.AddFace(v1, v0, v3);
        mesh.AddFace(v2, v1, v3);
        mesh.AddFace(v0, v2, v3);

        // Corrupt winding: find a twin pair and swap their origins so both
        // half-edges point the same direction (he.Origin == he.Twin.Origin)
        var he = mesh.HalfEdges.First(e => e.Twin != null);
        var twin = he.Twin;
        twin.Origin = he.Origin;

        var result = MeshValidator.Validate(mesh);

        Assert.Contains(result.Errors, e => e.Contains("Inconsistent winding"));
    }

    #endregion

    #region RemoveDuplicateVertices

    [Fact]
    public void RemoveDuplicateVertices_MergesDuplicates()
    {
        var mesh = new HalfEdgeMesh();
        mesh.AddVertex(new Vector3(0, 0, 0));
        mesh.AddVertex(new Vector3(1, 0, 0));
        mesh.AddVertex(new Vector3(0, 0, 0)); // duplicate of first

        int removed = MeshValidator.RemoveDuplicateVertices(mesh);

        Assert.Equal(1, removed);
        Assert.Equal(2, mesh.Vertices.Count);
    }

    [Fact]
    public void RemoveDuplicateVertices_NoDuplicates_ReturnsZero()
    {
        var mesh = PrimitiveFactory.CreateCube();
        int initialCount = mesh.Vertices.Count;

        int removed = MeshValidator.RemoveDuplicateVertices(mesh);

        Assert.Equal(0, removed);
        Assert.Equal(initialCount, mesh.Vertices.Count);
    }

    #endregion
}

public class ValidationResultTests
{
    [Fact]
    public void IsValid_WhenNoIssues_ReturnsTrue()
    {
        var result = new ValidationResult();

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void IsValid_WhenHasErrors_ReturnsFalse()
    {
        var result = new ValidationResult();
        result.Errors.Add("Something is wrong");

        Assert.False(result.IsValid);
    }

    [Fact]
    public void IsValid_WhenOnlyWarnings_ReturnsTrue()
    {
        var result = new ValidationResult();
        result.Warnings.Add("Minor issue");

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ToString_WhenValid_ReturnsValidMessage()
    {
        var result = new ValidationResult();

        Assert.Equal("Mesh is valid.", result.ToString());
    }

    [Fact]
    public void ToString_WhenValidWithWarnings_IncludesWarnings()
    {
        var result = new ValidationResult();
        result.Warnings.Add("Some warning");

        var output = result.ToString();
        Assert.Contains("Mesh is valid (with warnings).", output);
        Assert.Contains("WARNING: Some warning", output);
    }

    [Fact]
    public void ToString_WhenInvalid_IncludesErrorCount()
    {
        var result = new ValidationResult();
        result.Errors.Add("Error one");
        result.Errors.Add("Error two");

        var output = result.ToString();
        Assert.Contains("INVALID", output);
        Assert.Contains("2 error(s)", output);
        Assert.Contains("ERROR: Error one", output);
        Assert.Contains("ERROR: Error two", output);
    }

    [Fact]
    public void ToString_WhenInvalidWithWarnings_IncludesBoth()
    {
        var result = new ValidationResult();
        result.Errors.Add("Bad thing");
        result.Warnings.Add("Minor thing");

        var output = result.ToString();
        Assert.Contains("INVALID", output);
        Assert.Contains("ERROR: Bad thing", output);
        Assert.Contains("WARNING: Minor thing", output);
    }
}
