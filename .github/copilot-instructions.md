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

The content pipeline (shaders, fonts, textures) builds automatically via `Content/BuildContent.targets` before compilation — no separate step needed.

## Architecture

**Entry point:** `Source/Program.cs` → `Game1` (thin MonoGame shell) → `EditorState` (central orchestrator).

**EditorState** owns all subsystems: Scene, CommandStack, SelectionManager, InputManager, Camera, and all renderers/tools. The MonoGame `Update()`/`Draw()` cycle delegates to EditorState, then ImGui panels overlay via `DockLayout.Render()`.

### Core Data Structure — Half-Edge Mesh

`HalfEdgeMesh` (in `Source/Core/`) is the central data model. Every mesh operation works through this structure:

- **Vertex** → `Position`, one `OutgoingEdge`
- **HalfEdge** → `Origin`, `Twin`, `Next`, `Previous`, `Face` (circular linked list per face)
- **Face** → one `Edge`, cached `Normal`, iteration via `GetVertices()`/`GetEdges()`
- O(1) twin lookup via `_edgeLookup` dictionary keyed on `(originId, destId)`
- Per-face attributes stored in dictionaries: `FaceColors`, `FacePaletteUVs`
- Per-vertex bone weights in `VertexWeights` dictionary (sparse storage)

### Rendering Pipeline

Renders to backbuffer with ImGui panels overlaid. Key renderers:

- **MeshRenderer** — Converts HalfEdgeMesh → GPU vertex/index buffers (solid + wireframe). Caches per-SceneObject with dirty-flag invalidation.
- **GridRenderer**, **SelectionRenderer**, **GizmoRenderer**, **BoneRenderer** — Specialized overlay renderers.

Shaders live in `Content/Assets/Effects/*.fx` using MonoGame effect format with dual-profile support:
```hlsl
#if OPENGL
    #define VS_SHADERMODEL vs_3_0
    #define PS_SHADERMODEL ps_3_0
#else
    #define VS_SHADERMODEL vs_4_0_level_9_1
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif
```

### Scene Graph

`Scene` holds a list of `SceneObject`s. Each SceneObject has a `Name`, `Transform` (Matrix), `HalfEdgeMesh`, and optional `Armature`. The scene tracks an `ActiveObject` for editing.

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

`CommandStack` manages a 100-depth undo/redo history. Commands use `MeshSnapshot.Capture()`/`Restore()` for topology-safe rollback. Concrete commands live in `Source/Core/Commands/`.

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

### Editor Modes

Six top-level modes: Object, Edit, ArmatureEdit, Pose, WeightPaint, Animate. Edit mode has three sub-modes: Vertex, Edge, Face. Mode determines which tools are available and how input is routed.

### UI Panels

ImGui panels in `Source/UI/Panels/` follow a pattern: each panel is a class with a `Render()` method called by `DockLayout`. Panels read from EditorState — they don't own state. Guard keyboard/mouse input with `IUIBackend.WantsCaptureKeyboard`/`WantsCaptureMouse` to prevent game input when UI is focused.

### Namespaces

Namespaces mirror directory structure: `TinyMesh.Core.Mesh`, `TinyMesh.Editor.Tools`, `TinyMesh.Rendering`, `TinyMesh.UI.Panels`, `TinyMesh.IO`, `TinyMesh.Input`.

### Test-Driven Development

Use TDD when developing new features: write failing tests first, implement the minimum code to pass, then refactor. This applies to mesh operations, commands, tools, and I/O — anything testable without a live GPU should have tests written before implementation.

### Testing

Tests use xUnit with `[Fact]` and `[Theory]`/`[InlineData]`. A shared `GraphicsTestFixture` (via xUnit collection fixture) provides a headless MonoGame `GraphicsDevice` for rendering tests. Tests that need ImGui use a `WithImGuiFrame()` helper. Test files live alongside their domain folder (e.g., `Tests/Rendering/`, `Tests/Core/`).

### File I/O

Three formats: `.tmesh` (custom binary, native), `.obj` (Wavefront with MTL), `.gltf`/`.glb` (via SharpGLTF). Importers/exporters live in `Source/IO/`. The custom format uses magic bytes "TMSH" and version 2.

### Platform Handling

The test project auto-detects OS and switches between `MonoGame.Framework.WindowsDX` (Windows) and `MonoGame.Framework.DesktopGL` (Linux/macOS). Shaders must maintain both OpenGL and DirectX profiles.

### Things to Note

Try to keep the code as simple as possibly, it should be readable and easy to understand. 
Try to avoid using external libraries apart from the ones already referenced. If you need to add a new one always ask permisson.
Keep a change log in changes.md 
make sure to commit each task once complete to git, with a changelog update in the same commit and a good commit message.

