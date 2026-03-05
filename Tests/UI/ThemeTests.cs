using System;
using System.Numerics;
using Xunit;
using TinyMesh.UI;

namespace TinyMesh.Tests.UI;

/// <summary>
/// Unit tests for the Theme class, which uses HexToVec4 to convert hex colors to Vector4.
/// Tests the public static color fields to indirectly verify the HexToVec4 conversion logic.
/// </summary>
public class ThemeTests
{
    private const float Precision = 0.01f;

    #region Alpha Channel Tests

    [Fact]
    public void GizmoCenter_IsWhite_WithDefaultAlpha()
    {
        // GizmoCenter = HexToVec4(0xFFFFFF) → (1, 1, 1, 1)
        Assert.Equal(1.0f, Theme.GizmoCenter.X, Precision);
        Assert.Equal(1.0f, Theme.GizmoCenter.Y, Precision);
        Assert.Equal(1.0f, Theme.GizmoCenter.Z, Precision);
        Assert.Equal(1.0f, Theme.GizmoCenter.W, Precision);
    }

    [Fact]
    public void ViewportBg_HasDefaultAlpha_1_0()
    {
        // ViewportBg = HexToVec4(0x1A1A28) with default alpha
        Assert.Equal(1.0f, Theme.ViewportBg.W, Precision);
    }

    [Fact]
    public void SelectionBg_HasCustomAlpha_0_20()
    {
        // SelectionBg = HexToVec4(0x5568D4, 0.20f)
        Assert.Equal(0.20f, Theme.SelectionBg.W, Precision);
    }

    [Fact]
    public void GridMajor_HasCustomAlpha_0_60()
    {
        // GridMajor typically uses a custom alpha for transparency
        Assert.Equal(0.60f, Theme.GridMajor.W, Precision);
    }

    [Fact]
    public void HoverHighlight_HasCustomAlpha_0_25()
    {
        // HoverHighlight = HexToVec4(..., 0.25f)
        Assert.Equal(0.25f, Theme.HoverHighlight.W, Precision);
    }

    #endregion

    #region Hex Component Extraction Tests

    [Fact]
    public void GizmoX_RedChannel_Is_1_0()
    {
        // GizmoX = HexToVec4(0xFF6B6B)
        // Red byte 0xFF = 255 → 255/255 = 1.0
        Assert.Equal(1.0f, Theme.GizmoX.X, Precision);
    }

    [Fact]
    public void GizmoX_Approximate_RedGreen()
    {
        // GizmoX = HexToVec4(0xFF6B6B) → (1, ~0.42, ~0.42, 1)
        // 0x6B = 107 → 107/255 ≈ 0.42
        Assert.Equal(1.0f, Theme.GizmoX.X, Precision);
        Assert.Equal(0.42f, Theme.GizmoX.Y, 0.02f);
        Assert.Equal(0.42f, Theme.GizmoX.Z, 0.02f);
        Assert.Equal(1.0f, Theme.GizmoX.W, Precision);
    }

    [Fact]
    public void Error_HasHighRedComponent()
    {
        // Error = HexToVec4(0xF87171) → R ≈ 0.973
        // 0xF8 = 248 → 248/255 ≈ 0.973
        Assert.True(Theme.Error.X > 0.97f, $"Error color red channel should be ~0.973, got {Theme.Error.X}");
    }

    [Fact]
    public void Success_HasHighGreenComponent()
    {
        // Success = HexToVec4(0x4ADE80) → G ≈ 0.871
        // 0xDE = 222 → 222/255 ≈ 0.871
        Assert.True(Theme.Success.Y > 0.86f, $"Success color green channel should be ~0.871, got {Theme.Success.Y}");
    }

    #endregion

    #region Range Validation Tests

    [Fact]
    public void BgBase_AllComponents_InValidRange_0_To_1()
    {
        // All color components should be in [0, 1] range
        AssertColorComponentsInRange(Theme.BgBase);
    }

    [Fact]
    public void ViewportBg_AllComponents_InValidRange_0_To_1()
    {
        // Viewport background color components should be valid
        AssertColorComponentsInRange(Theme.ViewportBg);
    }

    [Fact]
    public void SelectionBg_AllComponents_InValidRange_0_To_1()
    {
        // Selection background color components should be valid
        AssertColorComponentsInRange(Theme.SelectionBg);
    }

    [Fact]
    public void GizmoX_AllComponents_InValidRange_0_To_1()
    {
        // Gizmo X axis color components should be valid
        AssertColorComponentsInRange(Theme.GizmoX);
    }

    [Fact]
    public void GizmoY_AllComponents_InValidRange_0_To_1()
    {
        // Gizmo Y axis color components should be valid
        AssertColorComponentsInRange(Theme.GizmoY);
    }

    [Fact]
    public void GizmoZ_AllComponents_InValidRange_0_To_1()
    {
        // Gizmo Z axis color components should be valid
        AssertColorComponentsInRange(Theme.GizmoZ);
    }

    [Fact]
    public void GizmoCenter_AllComponents_InValidRange_0_To_1()
    {
        // Gizmo center color components should be valid
        AssertColorComponentsInRange(Theme.GizmoCenter);
    }

    [Fact]
    public void GridMajor_AllComponents_InValidRange_0_To_1()
    {
        // Grid major color components should be valid
        AssertColorComponentsInRange(Theme.GridMajor);
    }

    [Fact]
    public void GridMinor_AllComponents_InValidRange_0_To_1()
    {
        // Grid minor color components should be valid
        AssertColorComponentsInRange(Theme.GridMinor);
    }

    [Fact]
    public void HoverHighlight_AllComponents_InValidRange_0_To_1()
    {
        // Hover highlight color components should be valid
        AssertColorComponentsInRange(Theme.HoverHighlight);
    }

    [Fact]
    public void Error_AllComponents_InValidRange_0_To_1()
    {
        // Error color components should be valid
        AssertColorComponentsInRange(Theme.Error);
    }

    [Fact]
    public void Success_AllComponents_InValidRange_0_To_1()
    {
        // Success color components should be valid
        AssertColorComponentsInRange(Theme.Success);
    }

    #endregion

    #region Helper Methods

    private static void AssertColorComponentsInRange(Vector4 color)
    {
        const float minValue = 0.0f;
        const float maxValue = 1.0f;

        Assert.True(
            color.X >= minValue && color.X <= maxValue,
            $"Red channel {color.X} is outside valid range [{minValue}, {maxValue}]"
        );

        Assert.True(
            color.Y >= minValue && color.Y <= maxValue,
            $"Green channel {color.Y} is outside valid range [{minValue}, {maxValue}]"
        );

        Assert.True(
            color.Z >= minValue && color.Z <= maxValue,
            $"Blue channel {color.Z} is outside valid range [{minValue}, {maxValue}]"
        );

        Assert.True(
            color.W >= minValue && color.W <= maxValue,
            $"Alpha channel {color.W} is outside valid range [{minValue}, {maxValue}]"
        );
    }

    #endregion
}
