# Copilot Instructions — TinyMesh

TinyMesh is a 3D mesh editor built with C# / .NET 9, MonoGame 3.8.5 (DesktopGL), and ImGui.NET. It targets desktop platforms and Raspberry Pi (OpenGL ES 3.0).

## Build, Test, and Run

```bash
# Build
dotnet build TinyMesh.slnx

# Run
dotnet run --project Source/TinyMesh.csproj

# Run all tests (xUnit)
dotnet test Tests/TinyMeshTests.csproj

# Run a single test by name
dotnet test Tests/TinyMeshTests.csproj --filter "FullyQualifiedName~RenderTarget_ClearOperations"

# Run tests in a specific class
dotnet test Tests/TinyMeshTests.csproj --filter "FullyQualifiedName~RenderingTests"
```

The content pipeline (shaders, fonts, textures) builds automatically via `Content/BuildContent.targets` (with `Content/Builder.csproj`) before compilation — no separate step needed.

## Architecture

**Entry point:** `Source/Program.cs` → `Game1` (thin MonoGame shell) → `EditorState` (central orchestrator).

**EditorState** owns all subsystems and is the central hub. Key properties it manages:

- **Scene**, **CommandStack**, **SelectionManager**, **InputManager**, **Camera**
- **Renderers:** MeshRenderer, GridRenderer, SelectionRenderer, GizmoRenderer, BoneRenderer, WeightOverlayRenderer
- **Texturing:** PaletteManager, PalettePanel, FaceColorPicker
- **Animation:** AnimationPlayer
- **Tools:** List of ITool instances with one ActiveTool at a time
- **Settings:** SnapSettings, MeshDisplayMode (Solid/Wireframe/XRay), SidebarVisible
- **UI:** ViewportPanel

The MonoGame `Update()`/`Draw()` cycle delegates to EditorState, then ImGui panels overlay via `DockLayout.Render()`.

### Core Data Structure — Half-Edge Mesh

`HalfEdgeMesh` (in `Source/Core/Mesh/`) is the central data model. Every mesh operation works through this structure:

- **Vertex** → `Position`, one `OutgoingEdge`
- **HalfEdge** → `Origin`, `Twin`, `Next`, `Previous`, `Face` (circular linked list per face)
- **Face** → one `Edge`, cached `Normal`, iteration via `GetVertices()`/`GetEdges()`
- O(1) twin lookup via `_edgeLookup` dictionary keyed on `(originId, destId)`
- O(1) half-edge lookup by ID via `_halfEdgeById` dictionary
- Cached axis-aligned bounding box (auto-invalidated via dirty flag)
- Per-face attributes stored in dictionaries: `FaceColors`, `FacePaletteUVs`
- Per-vertex bone weights in `VertexWeights` dictionary (sparse storage)

Supporting classes in `Source/Core/Mesh/`: `MeshOperations` (topology operations), `MeshValidator` (integrity checks), `Armature`/`Bone` (skeletal data), `VertexWeights`.

**Primitives:** `PrimitiveFactory` in `Source/Core/Primitives/` generates built-in mesh shapes.

**Math utilities:** `Ray` and `Intersection` in `Source/Core/Math/` for raycasting support.

### Animation System

`Source/Core/Animation/` contains `AnimationClip`, `AnimationPlayer`, `Keyframe`, and `Skinning` for skeletal animation and playback.

### Rendering Pipeline

Renders to backbuffer with ImGui panels overlaid. Key renderers in `Source/Rendering/`:

- **MeshRenderer** — Converts HalfEdgeMesh → GPU vertex/index buffers (solid + wireframe). Caches per-SceneObject with dirty-flag invalidation.
- **GridRenderer** — Infinite grid overlay.
- **SelectionRenderer** — Highlights selected vertices/edges/faces.
- **GizmoRenderer** — Transform gizmo handles (move/rotate/scale).
- **BoneRenderer** — Armature bone visualization.
- **WeightOverlayRenderer** — Vertex weight heatmap visualization for weight painting.
- **Camera** — Orbit camera with view/projection matrix management.
- **VertexFormats** — Custom vertex format declarations for shaders.

Shaders live in `Content/Assets/Effects/*.fx` (Basic, FlatShading, Grid, Selection, EdgeOutline, Gizmo) using MonoGame effect format with dual-profile support:
```hlsl
#if OPENGL
    #define SV_POSITION POSITION
    #define VS_SHADERMODEL vs_3_0
    #define PS_SHADERMODEL ps_3_0
#else
    #define VS_SHADERMODEL vs_4_0_level_9_1
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif
```

### Scene Graph

`Scene` holds a list of `SceneObject`s. Each SceneObject has:

- `Name`, `Mesh` (HalfEdgeMesh), `Transform` (Matrix), optional `Armature`
- `Position`, `Rotation` (Euler degrees), `Scale` (Vector3) — decomposed transform components
- `IsSelected`, `IsVisible`
- `MirrorEnabled`, `MirrorAxis`, `PivotOffset`
- `Parent`/`Children` — parent-child hierarchy with `WorldTransform` computation

The scene tracks an `ActiveObject` for editing.

### Selection System

`Source/Editor/Selection/` contains `SelectionManager` (tracks selected vertices/edges/faces with mode conversion), `RayCaster` (viewport picking), and `SelectionHelper` (selection utilities).

### Texturing System

`Source/Editor/Texturing/` contains `PaletteManager` (palette texture management), `FaceColorPicker` (per-face color assignment), and `UVMapper` (UV coordinate generation).

## Key Conventions

### Command Pattern (Undo/Redo)

All state-mutating operations go through `ICommand`:
```csharp
public interface ICommand {
    string Description { get; }
    void Execute();
    void Undo();
}
```

`CommandStack` manages a 100-depth undo/redo history. Commands use `MeshSnapshot.Capture()`/`Restore()` for topology-safe rollback. Concrete commands live in `Source/Core/Commands/`:

ApplyMirrorCommand, BevelCommand, DeleteCommand, DuplicateCommand, ExtrudeCommand, FlipNormalsCommand, InsetCommand, LoopCutCommand, MergeCommand, PaintCommand, SetParentCommand, SubdivideCommand, TransformCommand, WeightPaintCommand.

### Tool Pattern

Editor tools implement `ITool`:
```csharp
public interface ITool {
    string Name { get; }
    void OnActivate();
    void OnDeactivate();
    void Update(InputManager input, Camera camera, SelectionManager selection,
                HalfEdgeMesh mesh, GameTime gameTime);
    void Draw();
    bool IsActive { get; }
}
```

Tools live in `Source/Editor/Tools/`. EditorState activates one tool at a time and calls `Update()`/`Draw()` each frame. Tools issue Commands for undoable operations.

Available tools: SelectTool, MoveTool, RotateTool, ScaleTool, ExtrudeTool, LoopCutTool, SlideTool, BevelTool, InsetTool, BoxSelectTool, CircleSelectTool, BoneEditTool, BoneSelectTool, WeightBrushTool.

### Editor Modes

Six top-level modes (`EditorMode` enum): Object, Edit, ArmatureEdit, Pose, WeightPaint, Animate. Edit mode has three sub-modes (`EditMode` enum): Vertex, Edge, Face. Mode determines which tools are available and how input is routed.

Display modes (`MeshDisplayMode` enum): Solid, Wireframe, XRay.

### UI System

ImGui panels in `Source/UI/Panels/` follow a pattern: each panel is a class with a `Render()` method called by `DockLayout`. Panels read from EditorState — they don't own state.

**Panels:** ViewportPanel, SidebarPanel, PropertiesPanel, SceneHierarchyPanel, ToolbarPanel, PalettePanel, WeightPaintPanel, TimelinePanel, ProfilerPanel, StatusBar.

**Dialogs:** `Source/UI/Dialogs/FileDialog.cs` for file open/save operations.

**Other UI:** `DockLayout` (panel layout manager), `IUIBackend`/`ImGuiBackend` (ImGui integration), `Theme` (color/style definitions).

Guard keyboard/mouse input with `IUIBackend.WantsCaptureKeyboard`/`WantsCaptureMouse` to prevent game input when UI is focused.

### Input System

`Source/Input/` contains `InputManager` (keyboard/mouse state), `KeyBindConfig` (configurable key bindings), `GamepadMapping` (controller support), and `RemoteInputManager` (remote input injection for testing/debugging).

### Debug Server

`Source/Debug/` contains `ScreenshotServer` (HTTP server for remote screenshots) and `RemoteCommandHandler` (remote command execution). Used for automated testing and development tooling.

### Namespaces

Namespaces mirror directory structure: `TinyMesh.Core.Mesh`, `TinyMesh.Core.Commands`, `TinyMesh.Core.Animation`, `TinyMesh.Core.Math`, `TinyMesh.Core.Primitives`, `TinyMesh.Editor`, `TinyMesh.Editor.Tools`, `TinyMesh.Editor.Selection`, `TinyMesh.Editor.Texturing`, `TinyMesh.Rendering`, `TinyMesh.UI`, `TinyMesh.UI.Panels`, `TinyMesh.UI.Dialogs`, `TinyMesh.IO`, `TinyMesh.Input`, `TinyMesh.Debug`.

### Test-Driven Development

Use TDD when developing new features: write failing tests first, implement the minimum code to pass, then refactor. This applies to mesh operations, commands, tools, and I/O — anything testable without a live GPU should have tests written before implementation.

### Testing

Tests use xUnit with `[Fact]` and `[Theory]`/`[InlineData]`. A shared `GraphicsTestFixture` (via xUnit collection fixture in `Tests/Fixtures/`) provides a headless MonoGame `GraphicsDevice` for rendering tests. Tests that need ImGui use a local `WithImGuiFrame()` helper method. Test files live alongside their domain folder (e.g., `Tests/Rendering/`, `Tests/Core/`, `Tests/IO/`, `Tests/Integration/`).

Integration tests in `Tests/Integration/` cover cross-system scenarios: camera, mesh operations, mode/selection, parenting, scene management, and undo/redo.

### File I/O

Three formats: `.tmesh` (custom binary, native), `.obj` (Wavefront with MTL), `.gltf`/`.glb` (via SharpGLTF). Importers/exporters live in `Source/IO/`. The custom `.tmesh` format uses magic bytes "TMSH" and version 4. Additionally, `PaletteTextureExporter` handles exporting palette textures.

### Platform Handling

The test project auto-detects OS and switches between `MonoGame.Framework.WindowsDX` (Windows) and `MonoGame.Framework.DesktopGL` (Linux/macOS). Shaders must maintain both OpenGL and DirectX profiles.

### Things to Note

Try to keep the code as simple as possibly, it should be readable and easy to understand. 
Try to avoid using external libraries apart from the ones already referenced. If you need to add a new one always ask permisson.
Keep a change log in changes.md 
make sure to commit each task once complete to git, with a changelog update in the same commit and a good commit message.

