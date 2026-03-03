using System.Numerics;
using ImGuiNET;

namespace TinyMesh.UI;

public static class Theme
{
    // --- Helper ---
    private static Vector4 HexToVec4(uint hex, float alpha = 1.0f)
    {
        float r = ((hex >> 16) & 0xFF) / 255.0f;
        float g = ((hex >> 8) & 0xFF) / 255.0f;
        float b = (hex & 0xFF) / 255.0f;
        return new Vector4(r, g, b, alpha);
    }

    // --- UI Colors ---
    public static readonly Vector4 BgBase          = HexToVec4(0x1E1E2E);
    public static readonly Vector4 BgSurface       = HexToVec4(0x252536);
    public static readonly Vector4 BgElevated      = HexToVec4(0x2D2D40);
    public static readonly Vector4 BgInput         = HexToVec4(0x1A1A2A);
    public static readonly Vector4 BorderSubtle    = HexToVec4(0x333348);
    public static readonly Vector4 BorderFocused   = HexToVec4(0x5568D4);
    public static readonly Vector4 TextPrimary     = HexToVec4(0xD4D4E0);
    public static readonly Vector4 TextSecondary   = HexToVec4(0x8888A0);
    public static readonly Vector4 TextMuted       = HexToVec4(0x555568);
    public static readonly Vector4 AccentPrimary   = HexToVec4(0x5568D4);
    public static readonly Vector4 AccentHover     = HexToVec4(0x6B7FE8);
    public static readonly Vector4 AccentPressed   = HexToVec4(0x4455B0);
    public static readonly Vector4 AccentSecondary = HexToVec4(0x8B5CF6);
    public static readonly Vector4 Success         = HexToVec4(0x4ADE80);
    public static readonly Vector4 Warning         = HexToVec4(0xFBBF24);
    public static readonly Vector4 Error           = HexToVec4(0xF87171);
    public static readonly Vector4 SelectionBg     = HexToVec4(0x5568D4, 0.20f);

    // --- 3D Viewport Colors ---
    public static readonly Vector4 ViewportBg       = HexToVec4(0x1A1A28);
    public static readonly Vector4 GridMajor        = HexToVec4(0x3A3A50, 0.60f);
    public static readonly Vector4 GridMinor        = HexToVec4(0x2A2A3C, 0.30f);
    public static readonly Vector4 GridXAxis        = HexToVec4(0xF87171, 0.70f);
    public static readonly Vector4 GridZAxis        = HexToVec4(0x60A5FA, 0.70f);
    public static readonly Vector4 GridYAxis        = HexToVec4(0x4ADE80, 0.70f);
    public static readonly Vector4 MeshEdge         = HexToVec4(0x1A1A28);
    public static readonly Vector4 MeshFaceDefault  = HexToVec4(0x6B7280);
    public static readonly Vector4 GizmoX           = HexToVec4(0xFF6B6B);
    public static readonly Vector4 GizmoY           = HexToVec4(0x6BCB77);
    public static readonly Vector4 GizmoZ           = HexToVec4(0x6BA3FF);
    public static readonly Vector4 GizmoCenter      = HexToVec4(0xFFFFFF);
    public static readonly Vector4 SelectVertex     = HexToVec4(0xFFFFFF);
    public static readonly Vector4 SelectEdge       = HexToVec4(0x6B7FE8);
    public static readonly Vector4 SelectFace       = HexToVec4(0x5568D4, 0.45f);
    public static readonly Vector4 HoverHighlight   = HexToVec4(0xFBBF24, 0.25f);

    public static void Apply()
    {
        var style = ImGui.GetStyle();

        // Rounding
        style.WindowRounding    = 4.0f;
        style.ChildRounding     = 4.0f;
        style.FrameRounding     = 3.0f;
        style.PopupRounding     = 4.0f;
        style.ScrollbarRounding = 6.0f;
        style.GrabRounding      = 3.0f;
        style.TabRounding       = 4.0f;

        // Spacing & padding
        style.WindowPadding    = new Vector2(10, 10);
        style.FramePadding     = new Vector2(8, 5);
        style.ItemSpacing      = new Vector2(8, 7);
        style.ItemInnerSpacing = new Vector2(6, 4);

        // Borders
        style.WindowBorderSize = 1.0f;
        style.ChildBorderSize  = 0.0f;
        style.FrameBorderSize  = 0.0f;
        style.PopupBorderSize  = 1.0f;
        style.TabBorderSize    = 0.0f;

        // Misc sizes
        style.ScrollbarSize = 12.0f;
        style.GrabMinSize   = 10.0f;

        // Colors
        var colors = style.Colors;
        colors[(int)ImGuiCol.WindowBg]             = BgSurface;
        colors[(int)ImGuiCol.ChildBg]              = BgSurface;
        colors[(int)ImGuiCol.PopupBg]              = BgElevated;
        colors[(int)ImGuiCol.Border]               = BorderSubtle;
        colors[(int)ImGuiCol.FrameBg]              = BgInput;
        colors[(int)ImGuiCol.FrameBgHovered]       = BgElevated;
        colors[(int)ImGuiCol.FrameBgActive]        = AccentPressed;
        colors[(int)ImGuiCol.TitleBg]              = BgBase;
        colors[(int)ImGuiCol.TitleBgActive]        = BgSurface;
        colors[(int)ImGuiCol.MenuBarBg]            = BgBase;
        colors[(int)ImGuiCol.ScrollbarBg]          = BgBase;
        colors[(int)ImGuiCol.ScrollbarGrab]        = BorderSubtle;
        colors[(int)ImGuiCol.ScrollbarGrabHovered] = AccentHover;
        colors[(int)ImGuiCol.ScrollbarGrabActive]  = AccentPrimary;
        colors[(int)ImGuiCol.CheckMark]            = AccentPrimary;
        colors[(int)ImGuiCol.SliderGrab]           = AccentPrimary;
        colors[(int)ImGuiCol.SliderGrabActive]     = AccentHover;
        colors[(int)ImGuiCol.Button]               = AccentPrimary;
        colors[(int)ImGuiCol.ButtonHovered]        = AccentHover;
        colors[(int)ImGuiCol.ButtonActive]         = AccentPressed;
        colors[(int)ImGuiCol.Header]               = SelectionBg;
        colors[(int)ImGuiCol.HeaderHovered]        = new Vector4(AccentHover.X, AccentHover.Y, AccentHover.Z, 0.40f);
        colors[(int)ImGuiCol.HeaderActive]         = AccentPrimary;
        colors[(int)ImGuiCol.Separator]            = BorderSubtle;
        colors[(int)ImGuiCol.SeparatorHovered]     = AccentHover;
        colors[(int)ImGuiCol.SeparatorActive]      = AccentPrimary;
        colors[(int)ImGuiCol.Tab]                  = BgSurface;
        colors[(int)ImGuiCol.TabHovered]           = AccentHover;
        colors[(int)ImGuiCol.TabActive]            = AccentPrimary;
        colors[(int)ImGuiCol.DockingPreview]       = new Vector4(AccentPrimary.X, AccentPrimary.Y, AccentPrimary.Z, 0.70f);
        colors[(int)ImGuiCol.DockingEmptyBg]       = BgBase;
        colors[(int)ImGuiCol.Text]                 = TextPrimary;
        colors[(int)ImGuiCol.TextDisabled]         = TextMuted;
        colors[(int)ImGuiCol.ResizeGrip]           = BorderSubtle;
        colors[(int)ImGuiCol.ResizeGripHovered]    = AccentHover;
        colors[(int)ImGuiCol.ResizeGripActive]     = AccentPrimary;
    }
}
