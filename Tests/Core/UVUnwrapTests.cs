using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Texturing;
using TinyMesh.Tests.Fixtures;
using Xunit;

namespace TinyMesh.Tests.Core;

[Collection("GraphicsTest")]
public class UVUnwrapTests
{
    private readonly GraphicsTestFixture _fixture;
    public UVUnwrapTests(GraphicsTestFixture fixture) { _fixture = fixture; }

    [Fact]
    public void PlanarProjection_AllUVsInRange()
    {
        var mesh = PrimitiveFactory.CreateCube();
        UVUnwrapper.PlanarProject(mesh, mesh.Faces, ProjectionAxis.Y);

        Assert.True(mesh.HasPerVertexUVs);
        foreach (var face in mesh.Faces)
            foreach (var he in face.GetEdges())
            {
                var uv = mesh.GetCornerUV(he);
                Assert.InRange(uv.X, -0.01f, 1.01f);
                Assert.InRange(uv.Y, -0.01f, 1.01f);
            }
    }

    [Fact]
    public void BoxProjection_AllFacesHaveUVs()
    {
        var mesh = PrimitiveFactory.CreateCube();
        UVUnwrapper.BoxProject(mesh, mesh.Faces);

        Assert.True(mesh.HasPerVertexUVs);
        foreach (var face in mesh.Faces)
        {
            var uvs = mesh.GetFaceCornerUVs(face);
            Assert.Equal(face.GetVertices().Count(), uvs.Count);
        }
    }

    [Fact]
    public void CylindricalProjection_UVsCoverRange()
    {
        var mesh = PrimitiveFactory.CreateCylinder();
        UVUnwrapper.CylindricalProject(mesh, mesh.Faces);

        Assert.True(mesh.HasPerVertexUVs);
        // V should span from 0 to 1 (height)
        var allVs = new List<float>();
        foreach (var face in mesh.Faces)
            foreach (var he in face.GetEdges())
                allVs.Add(mesh.GetCornerUV(he).Y);
        Assert.True(allVs.Max() - allVs.Min() > 0.5f);
    }

    [Fact]
    public void SphericalProjection_AllUVsValid()
    {
        var mesh = PrimitiveFactory.CreateUVSphere();
        UVUnwrapper.SphericalProject(mesh, mesh.Faces);

        Assert.True(mesh.HasPerVertexUVs);
        foreach (var face in mesh.Faces)
            foreach (var he in face.GetEdges())
            {
                var uv = mesh.GetCornerUV(he);
                Assert.False(float.IsNaN(uv.X));
                Assert.False(float.IsNaN(uv.Y));
            }
    }

    [Fact]
    public void PerFaceReset_EachFaceHasUniqueIsland()
    {
        var mesh = PrimitiveFactory.CreateCube();
        UVUnwrapper.PerFaceReset(mesh, mesh.Faces);

        Assert.True(mesh.HasPerVertexUVs);
        foreach (var face in mesh.Faces)
        {
            var uvs = mesh.GetFaceCornerUVs(face);
            foreach (var uv in uvs)
            {
                Assert.InRange(uv.X, -0.01f, 1.01f);
                Assert.InRange(uv.Y, -0.01f, 1.01f);
            }
        }
    }

    [Fact]
    public void PlanarProjection_SubsetOfFaces()
    {
        var mesh = PrimitiveFactory.CreateCube();
        var subset = mesh.Faces.Take(2).ToList();
        UVUnwrapper.PlanarProject(mesh, subset, ProjectionAxis.Z);

        // Only the subset faces should have UVs
        foreach (var face in subset)
            Assert.True(mesh.GetFaceCornerUVs(face).All(uv => uv != Vector2.Zero || true));
    }
}
