using TinyMesh.Core.Commands;
using TinyMesh.Editor.Tools;

namespace TinyMesh.Tests.Editor;

public class ToolTests
{
    public static IEnumerable<object[]> AllTools()
    {
        yield return new object[] { new MoveTool(), "Move" };
        yield return new object[] { new RotateTool(), "Rotate" };
        yield return new object[] { new ScaleTool(), "Scale" };
        yield return new object[] { new SelectTool(), "Select" };
        yield return new object[] { new ExtrudeTool(new CommandStack()), "Extrude" };
        yield return new object[] { new LoopCutTool(new CommandStack()), "Loop Cut" };
        yield return new object[] { new SlideTool(), "Slide" };
    }

    public static IEnumerable<object[]> TransformingTools()
    {
        yield return new object[] { new MoveTool() };
        yield return new object[] { new RotateTool() };
        yield return new object[] { new ScaleTool() };
        yield return new object[] { new SlideTool() };
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public void Name_ReturnsExpectedValue(ITool tool, string expectedName)
    {
        Assert.Equal(expectedName, tool.Name);
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public void IsActive_DefaultFalse(ITool tool, string _)
    {
        Assert.False(tool.IsActive);
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public void OnActivate_SetsIsActiveTrue(ITool tool, string _)
    {
        tool.OnActivate();

        Assert.True(tool.IsActive);
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public void OnDeactivate_SetsIsActiveFalse(ITool tool, string _)
    {
        tool.OnActivate();
        tool.OnDeactivate();

        Assert.False(tool.IsActive);
    }

    [Fact]
    public void MoveTool_IsTransforming_DefaultFalse()
    {
        var tool = new MoveTool();
        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void RotateTool_IsTransforming_DefaultFalse()
    {
        var tool = new RotateTool();
        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void ScaleTool_IsTransforming_DefaultFalse()
    {
        var tool = new ScaleTool();
        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void SlideTool_IsTransforming_DefaultFalse()
    {
        var tool = new SlideTool();
        Assert.False(tool.IsTransforming);
    }

    [Fact]
    public void ExtrudeTool_IsTransforming_DefaultFalse()
    {
        var tool = new ExtrudeTool(new CommandStack());
        Assert.False(tool.IsTransforming);
    }
}
