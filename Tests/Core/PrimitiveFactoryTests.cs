using Microsoft.Xna.Framework;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;

namespace TinyMesh.Tests.Core;

public class PrimitiveFactoryTests
{
    [Fact]
    public void CreateCube_DefaultParameters_ShouldHaveCorrectCounts()
    {
        var mesh = PrimitiveFactory.CreateCube();

        Assert.Equal(8, mesh.Vertices.Count);
        Assert.Equal(6, mesh.Faces.Count);
    }

    [Fact]
    public void CreateCube_ShouldPassValidation()
    {
        var mesh = PrimitiveFactory.CreateCube();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, result.ToString());
    }

    [Fact]
    public void CreateCube_ShouldBeManifold()
    {
        var mesh = PrimitiveFactory.CreateCube();

        Assert.True(mesh.IsManifold());
    }

    [Fact]
    public void CreatePlane_DefaultParameters_ShouldHaveCorrectCounts()
    {
        var mesh = PrimitiveFactory.CreatePlane();

        Assert.Equal(4, mesh.Vertices.Count);
        Assert.Equal(1, mesh.Faces.Count);
    }

    [Fact]
    public void CreatePlane_Subdivided_ShouldHaveCorrectCounts()
    {
        var mesh = PrimitiveFactory.CreatePlane(subdivisionsX: 2, subdivisionsY: 2);

        Assert.Equal(9, mesh.Vertices.Count);
        Assert.Equal(4, mesh.Faces.Count);
    }

    [Fact]
    public void CreateUVSphere_ShouldHaveCorrectVertexCount()
    {
        int rings = 8;
        int segments = 16;
        var mesh = PrimitiveFactory.CreateUVSphere(rings: rings, segments: segments);

        // 2 poles + (rings - 1) * segments ring vertices
        int expectedVertices = 2 + (rings - 1) * segments;
        Assert.Equal(expectedVertices, mesh.Vertices.Count);
    }

    [Fact]
    public void CreateUVSphere_ShouldPassValidation()
    {
        var mesh = PrimitiveFactory.CreateUVSphere();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, result.ToString());
    }

    [Fact]
    public void CreateCylinder_ShouldHaveCorrectFaceCount()
    {
        int segments = 16;
        var mesh = PrimitiveFactory.CreateCylinder(segments: segments, capped: true);

        // segments side quads + 2 cap faces
        int expectedFaces = segments + 2;
        Assert.Equal(expectedFaces, mesh.Faces.Count);
    }

    [Fact]
    public void CreateCylinder_Capped_ShouldHaveMoreFacesThanUncapped()
    {
        var capped = PrimitiveFactory.CreateCylinder(capped: true);
        var uncapped = PrimitiveFactory.CreateCylinder(capped: false);

        Assert.True(capped.Faces.Count > uncapped.Faces.Count);
    }

    [Fact]
    public void CreateCone_ShouldPassValidation()
    {
        var mesh = PrimitiveFactory.CreateCone();

        var result = MeshValidator.Validate(mesh);

        Assert.True(result.IsValid, result.ToString());
    }

    [Fact]
    public void CreateTorus_ShouldHaveCorrectCounts()
    {
        int majorSegments = 16;
        int minorSegments = 8;
        var mesh = PrimitiveFactory.CreateTorus(majorSegments: majorSegments, minorSegments: minorSegments);

        int expectedVertices = majorSegments * minorSegments;
        int expectedFaces = majorSegments * minorSegments;
        Assert.Equal(expectedVertices, mesh.Vertices.Count);
        Assert.Equal(expectedFaces, mesh.Faces.Count);
    }

    [Fact]
    public void CreateTorus_ShouldBeManifold()
    {
        var mesh = PrimitiveFactory.CreateTorus();

        Assert.True(mesh.IsManifold());
    }

    [Fact]
    public void AllPrimitives_ShouldHaveNonZeroNormals()
    {
        var primitives = new[]
        {
            PrimitiveFactory.CreateCube(),
            PrimitiveFactory.CreatePlane(),
            PrimitiveFactory.CreateUVSphere(),
            PrimitiveFactory.CreateCylinder(),
            PrimitiveFactory.CreateCone(),
            PrimitiveFactory.CreateTorus(),
        };

        foreach (var mesh in primitives)
        {
            mesh.RecalculateNormals();
            foreach (var face in mesh.Faces)
            {
                Assert.True(face.Normal.LengthSquared() > 0,
                    $"Face {face.Id} has a zero normal.");
            }
        }
    }
}
