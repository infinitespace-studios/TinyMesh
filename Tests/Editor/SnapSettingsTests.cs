using Microsoft.Xna.Framework;
using TinyMesh.Editor;
using Xunit;

namespace TinyMeshTests.Editor;

public class SnapSettingsTests
{
    [Theory]
    [InlineData(0.37f, 0.25f, 0.25f)]
    [InlineData(0.13f, 0.25f, 0.25f)]
    [InlineData(0.12f, 0.25f, 0.0f)]
    [InlineData(0.0f, 0.25f, 0.0f)]
    [InlineData(1.0f, 0.25f, 1.0f)]
    [InlineData(0.63f, 0.25f, 0.75f)]
    [InlineData(-0.37f, 0.25f, -0.25f)]
    [InlineData(-0.13f, 0.25f, -0.25f)]
    [InlineData(-0.12f, 0.25f, 0.0f)]
    [InlineData(2.6f, 1.0f, 3.0f)]
    [InlineData(2.4f, 1.0f, 2.0f)]
    [InlineData(45.0f, 15.0f, 45.0f)]
    [InlineData(50.0f, 15.0f, 45.0f)]
    [InlineData(53.0f, 15.0f, 60.0f)]
    public void Snap_RoundsToNearestIncrement(float value, float increment, float expected)
    {
        float result = SnapSettings.Snap(value, increment);
        Assert.Equal(expected, result, precision: 4);
    }

    [Fact]
    public void Snap_ZeroIncrement_ReturnsOriginal()
    {
        Assert.Equal(0.37f, SnapSettings.Snap(0.37f, 0f));
    }

    [Fact]
    public void Snap_NegativeIncrement_ReturnsOriginal()
    {
        Assert.Equal(0.37f, SnapSettings.Snap(0.37f, -1f));
    }

    [Fact]
    public void SnapVector_SnapsEachComponent()
    {
        var input = new Vector3(0.37f, -0.37f, 1.13f);
        var result = SnapSettings.SnapVector(input, 0.25f);

        Assert.Equal(0.25f, result.X, precision: 4);
        Assert.Equal(-0.25f, result.Y, precision: 4);
        Assert.Equal(1.25f, result.Z, precision: 4);
    }

    [Fact]
    public void SnapVector_ZeroIncrement_ReturnsOriginal()
    {
        var input = new Vector3(0.37f, 0.5f, 1.0f);
        var result = SnapSettings.SnapVector(input, 0f);
        Assert.Equal(input, result);
    }

    [Fact]
    public void SnapVector_NegativeIncrement_ReturnsOriginal()
    {
        var input = new Vector3(0.37f, 0.5f, 1.0f);
        var result = SnapSettings.SnapVector(input, -0.5f);
        Assert.Equal(input, result);
    }

    [Fact]
    public void DefaultValues_AreCorrect()
    {
        var settings = new SnapSettings();
        Assert.False(settings.IsEnabled);
        Assert.Equal(0.25f, settings.TranslationIncrement);
        Assert.Equal(15f, settings.RotationIncrementDegrees);
        Assert.Equal(0.1f, settings.ScaleIncrement);
    }

    [Fact]
    public void RotationIncrementRadians_ConvertsCorrectly()
    {
        var settings = new SnapSettings { RotationIncrementDegrees = 90f };
        Assert.Equal(MathF.PI / 2f, settings.RotationIncrementRadians, precision: 4);
    }

    [Fact]
    public void Snap_VerySmallIncrement_Works()
    {
        float result = SnapSettings.Snap(0.0123f, 0.01f);
        Assert.Equal(0.01f, result, precision: 4);
    }
}
