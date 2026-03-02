# TinyMesh — Lightweight Low-Poly 3D Modelling Application

## Progress Summary

**Last updated**: 2026-03-02 (Session 4) | **Current version**: v0.12.0 | **Tests**: 119 passing | **Build**: ✅ clean

### ✅ Completed Stages (all tagged)
| Stage | Version | Summary |
|-------|---------|---------|
| **Stage 1**: Foundation | v0.1.0 | Project structure, ImGui.NET integration, dark theme, dockable layout, EditorState, Game1 refactor |
| **Stage 2**: 3D Viewport | v0.2.0 | Orbit camera (Blender-style), grid/gizmo shaders, InputManager, GridRenderer, ViewportPanel with render-to-texture |
| **Stage 3**: Mesh Core | v0.3.0 | Half-edge mesh data structure, 6 primitive generators, MeshValidator, 38 mesh tests |
| **Stage 4**: Rendering | v0.4.0 | FlatShading/EdgeOutline/Selection shaders, MeshRenderer, Scene graph, primitive creation from menus |
| **Stage 5**: Selection & Transforms | v0.5.0 | Ray math (Möller-Trumbore), RayCaster, SelectionManager, SelectTool/MoveTool/RotateTool/ScaleTool, SelectionRenderer. 18 tests. |
| **Stage 6**: Mesh Editing | v0.6.0 | MeshOperations: extrude, loop cut, subdivide, delete, dissolve, merge, flip normals, duplicate. 15 tests. |
| **Stage 7**: Undo/Redo | v0.7.0 | ICommand, CommandStack (100-depth), TransformCommand, MeshSnapshot, 6 mesh editing commands, Ctrl+Z/Ctrl+Shift+Z. 17 tests. |
| **Stage 8**: Texturing | v0.8.0 | PaletteManager (256-color runtime palette), per-face color storage, UVMapper, FaceColorPicker, PalettePanel |
| **Stage 9**: File I/O | v0.9.0 | .tmesh binary format, OBJ import/export, glTF/GLB via SharpGLTF, round-trip tests |
| **Stage 10**: UI Polish | v0.10.0 | PropertiesPanel, SceneHierarchyPanel, ToolbarPanel, StatusBar, PalettePanel, ProfilerPanel |
| **Stage 11**: Gamepad | v0.11.0 | GamepadMapping, gamepad camera controls in ViewportPanel, KeyBindConfig with JSON save/load |
| **Stage 12**: Performance | v0.12.0 | ProfilerPanel (FPS graph, memory), wireframe toggle, buffer invalidation |

### 🔧 Debug Tooling
| Feature | Status | Summary |
|---------|--------|---------|
| **Debug Server** | ✅ Committed | HTTP debug server on `localhost:9823` — screenshot capture, 35 remote commands, status endpoint. See `.copilot/skills/debug_ui/SKILL.md` |

### ✅ Post-Stage Enhancements
| Feature | Status | Summary |
|---------|--------|---------|
| **Fullscreen viewport** | ✅ Committed | 3D renders to backbuffer, ImGui overlays on top, toolbar docked left |
| **Object mode transforms** | ✅ Committed | Click-to-select, G/R/S with confirm/cancel, sensitivity tuning |
| **Visual feedback** | ✅ Committed | Selected object highlight, edit mode indicators, 3-axis gizmo |
| **Axis constraints** | ✅ Committed | Object mode X/Y/Z lock + Shift+axis exclusion, edit mode Shift+axis |
| **Edit mode selection** | ✅ Committed | SelectTool always runs, IsWindowHovered mouse guard, face/edge/vertex click-select |
| **Edit mode tools** | ✅ Committed | Move/Rotate/Scale work in Face & Edge modes, ExtrudeTool (E), LoopCutTool (Ctrl+R) |
| **File dialogs** | ✅ Committed | Save/Export dialog filename persistence fix |
| **Scene hierarchy** | ✅ Committed | Fixed PopStyleColor underflow on object select |
| **Camera** | ✅ Committed | Fixed reversed horizontal orbit |
| **Extrude** | ✅ Committed | Only moves new vertices, camera-relative direction |

### 🔲 Session 6 Plan — Texture Color Assignment

#### Overview
Wire the existing palette system to mesh face colors. The palette panel displays colors and allows selection, but currently no color is applied to meshes. Phase 1 uses vertex colors (already working in the renderer). Palette UV is also stored for future texture-based rendering.

#### Current State
- **PaletteManager**: Generates 16×16 (256-color) palette texture, has `GetUV(x,y)` for cell centers, `LoadCustomPalette(path)` exists
- **PalettePanel**: Shows palette, tracks `SelectedColor`, `SelectedPaletteUV`, `HasSelection`
- **UVMapper.AssignFaceColor**: Stores both RGB color AND palette UV on the face
- **HalfEdgeMesh**: Has `FaceColors` dict (per-face Color) and `FacePaletteUVs` dict (per-face Vector2)
- **MeshRenderer**: Builds `VertexPositionNormalColor` — uses `mesh.GetFaceColor(face)` per-face, duplicates vertices for flat shading
- **FlatShading.fx**: Takes Position/Normal/Color, Lambertian lighting on vertex color. No texture sampling.

#### Tasks

**TEX-6: PaintCommand for undo/redo**
- Create `Source/Core/Commands/PaintCommand.cs` using MeshSnapshot pattern
- Capture mesh state before painting, restore on undo
- **File**: New `Source/Core/Commands/PaintCommand.cs`

**TEX-1: Wire palette color to face painting**
- Add `ApplyPaletteColor` method to EditorState
- When palette color selected + faces/object selected, call `UVMapper.AssignFaceColor` for each target face
- Mark mesh dirty after painting
- **Files**: `Source/Editor/EditorState.cs`

**TEX-2: Add "Apply Color" button in PalettePanel**
- Add "Apply to Selection" button below the palette
- Add `OnColorApplied` Action callback on PalettePanel
- Wire in EditorState to call `ApplyPaletteColor`
- **Files**: `Source/UI/Panels/PalettePanel.cs`, `Source/Editor/EditorState.cs`

**TEX-3: Object-level color assignment**
- In Object mode with active object, Apply sets ALL faces to selected color
- Iterate `mesh.Faces`, call `UVMapper.AssignFaceColor` for each
- Wrap in PaintCommand for undo
- **Files**: `Source/Editor/EditorState.cs`

**TEX-4: Face-level color assignment**
- In Edit/Face mode with selected faces, Apply sets only selected faces
- Use `selection.GetSelectedFaces(mesh)`, wrap in PaintCommand
- **Files**: `Source/Editor/EditorState.cs`

**TEX-5: Custom palette loading**
- Add "Load Palette" button to PalettePanel
- Opens FileDialog with `*.png` filter
- Calls `PaletteManager.LoadCustomPalette(path)` (already exists)
- **Files**: `Source/UI/Panels/PalettePanel.cs`, `Source/UI/DockLayout.cs`

**TEX-7: Verify visual feedback**
- After painting, verify mesh visually updates (MarkDirty called)
- Test via debug server: paint face, screenshot
- **Files**: Verification only

**TEX-8: Eyedropper color picker (nice-to-have)**
- Shift+click on face in Face mode reads face color → sets PalettePanel selection
- Find nearest palette cell match
- **Files**: `Source/Editor/EditorState.cs`, `Source/UI/Panels/PalettePanel.cs`

#### Implementation Order
```
TEX-6 (PaintCommand)              — standalone, create first
    ↓
TEX-1 (wire palette → faces)     — needs TEX-6
    ↓
TEX-2 (Apply button in UI)       — needs TEX-1
TEX-3 (object-level paint)       — needs TEX-1
TEX-4 (face-level paint)         — needs TEX-1
    ↓
TEX-5 (custom palette load)      — standalone, parallel
TEX-7 (visual verification)      — after TEX-3/4
TEX-8 (eyedropper)              — after TEX-4
```

#### Files to Create
- `Source/Core/Commands/PaintCommand.cs`

#### Files to Modify
- `Source/Editor/EditorState.cs` — paint methods, palette wiring
- `Source/UI/Panels/PalettePanel.cs` — Apply button, callback, Load Palette button
- `Source/UI/DockLayout.cs` — optional menu item for Load Palette

### ✅ Session 5 Work — Completed

#### Bug Fixes

**BF-1: Object mode Z-axis rotation does nothing**
- **Root cause**: In `EditorState.UpdateObjectMode`, the `ObjectTransformMode.Rotate` case builds `rotation = new Vector3(-mouseDelta.Y * sensitivity, mouseDelta.X * sensitivity, 0f)` — the Z component is hardcoded to 0. When user presses Z to lock, `ApplyAxisConstraint` multiplies `0 * 1 = 0`, so Z rotation is always zero.
- **Fix**: Map one mouse axis to Z rotation. When axis constraint is Z (`Vector3.UnitZ`), use `mouseDelta.X` for Z rotation instead of Y-axis. When no constraint or non-Z constraint, keep current X/Y mapping. The simplest approach:
  ```
  var rotation = new Vector3(-mouseDelta.Y * sensitivity, mouseDelta.X * sensitivity, mouseDelta.X * sensitivity);
  ```
  Then `ApplyAxisConstraint` will zero out the axes that aren't active. However this means unconstrained rotation would roll (Z) as well as pitch+yaw. A cleaner approach: compute all three components, but when unconstrained, zero out Z explicitly:
  ```csharp
  var rotation = new Vector3(-mouseDelta.Y * sensitivity, mouseDelta.X * sensitivity, mouseDelta.X * sensitivity);
  if (_objectAxisConstraint.HasValue)
      rotation = ApplyAxisConstraint(rotation, _objectAxisConstraint.Value);
  else
      rotation = new Vector3(rotation.X, rotation.Y, 0f); // no Z roll when unconstrained
  ```
- **File**: `Source/Editor/EditorState.cs` — `UpdateObjectMode`, `ObjectTransformMode.Rotate` case (~line 255)

---

#### Feature: Edit Mode Visual Distinction (VIZ)

**VIZ-1: Face mode needs visual indicators**
- **Problem**: In Face mode, `DrawModeIndicators` in `SelectionRenderer.cs` does nothing — there is no visual way to tell you're in Face mode vs just looking at the mesh in Object mode.
- **Fix**: In `SelectionRenderer.DrawModeIndicators`, add a Face mode case that draws a subtle translucent overlay on ALL faces (not just selected ones). Use a muted color like `(0.3, 0.4, 0.7, 0.08)` for unselected faces, and the existing `Theme.SelectFace` (alpha 0.30) for selected faces. This gives a visible "tint" over the whole mesh in Face mode.
- **Implementation**: Add a `DrawAllFaceOverlay` method that iterates `mesh.Faces`, fan-triangulates each face, and draws with alpha blending. Skip faces that are in `selection.SelectedFaceIds` (those get drawn brighter by existing code).
- **File**: `Source/Rendering/SelectionRenderer.cs` — add `case SelectionMode.Face:` to `DrawModeIndicators`, add `DrawAllFaceOverlay` method

**VIZ-2: Make mode indicators more distinct**
- **Problem**: Vertex dots and edge highlights are too subtle — hard to tell you've switched modes.
- **Fix**: Increase alpha/brightness of mode indicators slightly. Vertex mode dots: `(0.6, 0.65, 0.8, 0.85)` (up from 0.7 alpha). Edge mode lines: `(0.5, 0.55, 0.75, 0.75)` (up from 0.6 alpha). These are still muted but more visible.
- **File**: `Source/Rendering/SelectionRenderer.cs` — `DrawAllVertexDots` and `DrawAllEdgeHighlights` color constants

**VIZ-3: StatusBar or on-screen text showing current mode**
- **Problem**: Even with visual indicators, a text label confirming the current mode would help.
- **Fix**: In `StatusBar.cs`, add the current selection sub-mode (Vertex/Edge/Face) display next to the existing Object/Edit mode display. Format: `Edit Mode — Face` or `Object Mode`.
- **File**: `Source/UI/Panels/StatusBar.cs`

---

#### Feature: Edit Mode Selection Visual Feedback (SEL)

**SEL-1: Verify face/edge/vertex selection works correctly**
- **Problem**: User reports clicking doesn't seem to select elements. Need to verify that `SelectTool` + `RayCaster.CastAgainstMesh` is working for all three modes. The code exists but may have issues with raycasting accuracy, especially for edges and vertices where hit radii may be too small.
- **Investigation**: Test selection in each mode. If vertex/edge picking radii are too small, increase `VertexRadiusFactor` and `EdgeScreenThreshold` in `RayCaster.cs`.
- **Files**: `Source/Editor/Selection/RayCaster.cs`, `Source/Editor/Tools/SelectTool.cs`

**SEL-2: Selected face highlighting needs to be more visible**
- **Problem**: `Theme.SelectFace` is only 30% alpha blue overlay — very subtle, easy to miss.
- **Fix**: Increase face selection alpha to 0.45 and add a bright edge outline around selected faces. When a face is selected, also draw its boundary edges in `Theme.SelectEdge` color with thicker lines (if possible with BasicEffect, or just draw them).
- **File**: `Source/UI/Theme.cs` (alpha), `Source/Rendering/SelectionRenderer.cs` (edge outline for selected faces)

---

#### Feature: Edit Mode Transforms for Faces/Edges (XFORM)

**XFORM-1: MoveTool should work in Face and Edge modes**
- **Problem**: `MoveTool.Update` checks `selection.CurrentMode == SelectionMode.Vertex` and returns early otherwise. Moving faces and edges is essential.
- **Fix**: Remove the vertex-only check. For all modes, resolve selected elements to their vertices:
  - **Face mode**: `selection.SelectedFaceIds` → get each face's vertices via `face.GetVertices()`
  - **Edge mode**: `selection.SelectedEdgeIds` → get each edge's `Origin` and `Destination` vertices
  - **Vertex mode**: direct vertex access (current behavior)
  - Create a helper `GetAffectedVertices(SelectionManager selection, HalfEdgeMesh mesh)` that returns the unique set of vertices to transform regardless of mode.
- **Files**: `Source/Editor/Tools/MoveTool.cs`, and share the helper (could be a static method on `SelectionManager` or a new utility)

**XFORM-2: RotateTool should work in Face and Edge modes**
- Same pattern as XFORM-1. `RotateTool` also checks for Vertex mode only.
- **Fix**: Use the same `GetAffectedVertices` helper to resolve vertices from faces/edges.
- **File**: `Source/Editor/Tools/RotateTool.cs`

**XFORM-3: ScaleTool should work in Face and Edge modes**
- Same pattern as XFORM-1/2.
- **Fix**: Use `GetAffectedVertices` helper. Scale works the same — scale vertex positions relative to pivot.
- **File**: `Source/Editor/Tools/ScaleTool.cs`

**XFORM-4: Shared vertex resolution helper**
- Create `SelectionHelper.GetAffectedVertices(SelectionManager, HalfEdgeMesh)` that returns `List<Vertex>` from whatever is currently selected, regardless of mode.
- **File**: New file `Source/Editor/Selection/SelectionHelper.cs`

---

#### Feature: Extrude Faces (EXT)

**EXT-1: Create ExtrudeTool**
- **Problem**: No `ExtrudeTool.cs` exists. `MeshOperations.ExtrudeFaces` and `ExtrudeCommand` exist but aren't wired to any tool or hotkey.
- **Implementation**: Create `Source/Editor/Tools/ExtrudeTool.cs` implementing `ITool`:
  - Activated by pressing **E** key in Edit mode (Face mode only, or at least require face selection)
  - On activation: capture selected faces from `SelectionManager.SelectedFaceIds`
  - Execute `ExtrudeCommand` to create the extruded geometry
  - Immediately enter a "move along normal" mode: mouse Y movement extrudes the new faces along their averaged normal
  - Left-click confirms, Escape/right-click undoes (pop the command from CommandStack)
  - After confirm, select the newly created top faces
- **Files**: New `Source/Editor/Tools/ExtrudeTool.cs`, wire in `Source/Editor/EditorState.cs` (add E key binding in `UpdateEditMode`, initialize tool)

**EXT-2: Wire extrude to UI menus**
- The Mesh menu and context menu in `DockLayout.cs` already have Extrude entries but they call `MeshOperations.ExtrudeFaces` directly (from Session 3 wiring).
- **Verify**: Make sure menu extrude also uses `ExtrudeCommand` for undo support. If it doesn't, wrap it.
- **File**: `Source/UI/DockLayout.cs`

---

#### Feature: Loop Cut (LCUT)

**LCUT-1: Create LoopCutTool**
- **Problem**: No `LoopCutTool.cs` exists. `MeshOperations.LoopCut` exists but isn't wired.
- **Implementation**: Create `Source/Editor/Tools/LoopCutTool.cs` implementing `ITool`:
  - Activated by **Ctrl+R** in Edit mode
  - **Preview phase**: As user hovers over edges, highlight the edge loop that would be cut (walk the loop using the same algorithm as `MeshOperations.LoopCut`). Draw preview lines using `SelectionRenderer` or a simple line draw.
  - Left-click confirms: execute the loop cut via a `LoopCutCommand` (create if missing)
  - Mouse wheel (or number input) could adjust `numCuts` parameter (start with 1)
  - Escape cancels and returns to SelectTool
- **Files**: New `Source/Editor/Tools/LoopCutTool.cs`, new `Source/Core/Commands/LoopCutCommand.cs` (if missing — check first), wire in `Source/Editor/EditorState.cs`

**LCUT-2: Create LoopCutCommand**
- Wrap `MeshOperations.LoopCut` in a command for undo/redo support.
- Pattern: capture `MeshSnapshot` before, execute, capture after. Undo restores before, redo restores after.
- **File**: `Source/Core/Commands/LoopCutCommand.cs` (check if it exists first — the DockLayout wiring from Session 3 may reference it)

---

#### Implementation Order & Dependencies

```
BF-1 (Z rotation fix)                    — standalone, do first
    ↓
VIZ-1, VIZ-2, VIZ-3 (mode visuals)       — standalone, can be parallel
    ↓
SEL-1, SEL-2 (selection feedback)         — depends on VIZ for testing
    ↓
XFORM-4 (vertex helper)                  — needed by XFORM-1/2/3
    ↓
XFORM-1, XFORM-2, XFORM-3 (transforms)  — depends on XFORM-4
    ↓
EXT-1, EXT-2 (extrude tool)              — depends on XFORM (uses same patterns)
    ↓
LCUT-1, LCUT-2 (loop cut tool)           — depends on EXT patterns
    ↓
Final build verification + commit
```

#### Files to Create
- `Source/Editor/Selection/SelectionHelper.cs` (XFORM-4)
- `Source/Editor/Tools/ExtrudeTool.cs` (EXT-1)
- `Source/Editor/Tools/LoopCutTool.cs` (LCUT-1)
- `Source/Core/Commands/LoopCutCommand.cs` (LCUT-2, if missing)

#### Files to Modify
- `Source/Editor/EditorState.cs` — Z rotation fix, E/Ctrl+R bindings, new tool init
- `Source/Rendering/SelectionRenderer.cs` — face mode overlay, brighter indicators
- `Source/UI/Panels/StatusBar.cs` — sub-mode display
- `Source/UI/Theme.cs` — face selection alpha
- `Source/Editor/Tools/MoveTool.cs` — remove vertex-only check, use helper
- `Source/Editor/Tools/RotateTool.cs` — remove vertex-only check, use helper
- `Source/Editor/Tools/ScaleTool.cs` — remove vertex-only check, use helper
- `Source/Editor/Selection/RayCaster.cs` — possibly increase pick radii
- `Source/UI/DockLayout.cs` — verify extrude menu uses command

### ⚠️ Verification Protocol
Use the **debug_ui skill** (`.copilot/skills/debug_ui/SKILL.md`) to verify stages visually:

```bash
# 1. Start the app, then verify it's running
curl http://localhost:9823/status

# 2. Take a baseline screenshot
curl http://localhost:9823/screenshot -o baseline.png

# 3. Test a feature via remote command, then screenshot to verify
curl -X POST http://localhost:9823/command -d '{"command":"add_sphere"}'
curl http://localhost:9823/screenshot -o after_sphere.png

# 4. Verify mesh operations work
curl -X POST http://localhost:9823/command -d '{"command":"select_object","args":{"name":"Cube"}}'
curl -X POST http://localhost:9823/command -d '{"command":"mode_edit"}'
curl -X POST http://localhost:9823/command -d '{"command":"mode_face"}'
curl -X POST http://localhost:9823/command -d '{"command":"select_all"}'
curl -X POST http://localhost:9823/command -d '{"command":"subdivide"}'
curl http://localhost:9823/screenshot -o after_subdivide.png

# 5. Check state matches expectations
curl http://localhost:9823/status | python3 -m json.tool
```

**When to use verification**:
- After any rendering or UI change — screenshot before/after
- After wiring new features — send commands and check status JSON
- After mesh operation changes — subdivide/extrude/delete and screenshot the result
- Stage review points — run the full verification sequence above

### Key Files
```
Source/
├── Game1.cs                              (editor shell, wires DebugServer)
├── Core/Mesh/HalfEdgeMesh.cs             (half-edge data structure)
├── Core/Mesh/Vertex.cs, HalfEdge.cs, Face.cs, MeshValidator.cs
├── Core/Mesh/MeshOperations.cs           (13 mesh editing algorithms) [S3]
├── Core/Primitives/PrimitiveFactory.cs    (6 primitives)
├── Core/Math/Ray.cs, Intersection.cs      (ray math)
├── Core/Commands/ICommand.cs, CommandStack.cs, TransformCommand.cs [S3]
├── Core/Commands/MeshSnapshot.cs          (topology-safe undo snapshots) [S3]
├── Core/Commands/ExtrudeCommand.cs, SubdivideCommand.cs, DeleteCommand.cs,
│   MergeCommand.cs, FlipNormalsCommand.cs, DuplicateCommand.cs [S3]
├── Editor/EditorState.cs                  (central state + undo/redo keybinds)
├── Editor/Scene.cs                        (scene graph)
├── Editor/Selection/RayCaster.cs, SelectionManager.cs
├── Editor/Tools/ITool.cs, SelectTool.cs, MoveTool.cs, RotateTool.cs, ScaleTool.cs
├── Editor/Texturing/PaletteManager.cs, UVMapper.cs, FaceColorPicker.cs
├── Rendering/Camera.cs, GridRenderer.cs, MeshRenderer.cs, VertexFormats.cs
├── Rendering/SelectionRenderer.cs
├── Input/InputManager.cs, GamepadMapping.cs, KeyBindConfig.cs
├── IO/TinyMeshFormat.cs, ObjExporter.cs, ObjImporter.cs, GltfExporter.cs, GltfImporter.cs
├── Debug/ScreenshotServer.cs              (DebugServer — HTTP + screenshot) [S3]
├── Debug/RemoteCommandHandler.cs          (35 remote commands) [S3]
├── UI/IUIBackend.cs, ImGuiBackend.cs, Theme.cs, DockLayout.cs
└── UI/Panels/ViewportPanel.cs, PropertiesPanel.cs, SceneHierarchyPanel.cs,
    ToolbarPanel.cs, StatusBar.cs, PalettePanel.cs, ProfilerPanel.cs

Content/Assets/Effects/
├── FlatShading.fx, EdgeOutline.fx, Selection.fx, Grid.fx, Gizmo.fx, Basic.fx

Tests/ (119 tests total)
├── Core/HalfEdgeMeshTests.cs (25), PrimitiveFactoryTests.cs (13), RayCastingTests.cs
├── Core/MeshOperationsTests.cs (15) [S3]
├── Core/CommandStackTests.cs (17) [S3]
├── Editor/SelectionTests.cs
└── IO/TinyMeshFormatTests.cs, ObjImportExportTests.cs, GltfImportExportTests.cs

.copilot/skills/debug_ui/SKILL.md          (debug server skill documentation)
```
[S3] = Added in Session 3

### To Resume
1. Run `dotnet test` to confirm 119 tests pass
2. Run the app and use `curl http://localhost:9823/status` to verify debug server
3. Check remaining work table above for next tasks
4. All stages (1-12) are tagged v0.1.0 through v0.12.0
5. Use the verification protocol to confirm any visual changes

---

## Overview
TinyMesh is a lightweight, low-poly 3D modelling application built on MonoGame, targeting low-end hardware (Raspberry Pi). Inspired by MilkShape 3D and Blender, it provides essential modelling tools with Blender-style controls, flat-shaded rendering with edge outlines, and single-color-per-face texturing.

## Key Design Decisions
- **UI**: ImGui.NET (abstracted behind an interface for future swappability)
- **File Formats**: Custom `.tmesh` native format + OBJ/glTF/GLB import/export
- **Rendering**: Flat shaded + edge outline custom shaders
- **Viewport**: Single 3D viewport (quad-view in later phase)
- **Editing Modes**: Vertex/Edge/Face selection modes (Blender-style)
- **Texturing**: Built-in color palette + custom texture import (single-point UV per face)
- **Theme**: VS Code / GitHub-inspired dark theme (see Visual Style Guide below)
- **Viewport Style**: Slightly stylized — soft glow on selection, subtle bloom on gizmos
- **Animation**: Deferred (skeletal rigging in a future phase)
- **Input**: Mouse, Keyboard, Gamepad

## Architecture

```
TinyMesh/
├── Source/
│   ├── TinyMesh.csproj              # Main application entry point
│   ├── Program.cs
│   ├── Game1.cs                     # MonoGame Game class (thin shell)
│   │
│   ├── Core/                        # Pure math/data, no MonoGame deps
│   │   ├── Mesh/
│   │   │   ├── HalfEdgeMesh.cs      # Half-edge mesh data structure
│   │   │   ├── Vertex.cs
│   │   │   ├── HalfEdge.cs
│   │   │   ├── Face.cs
│   │   │   ├── MeshOperations.cs    # Extrude, loop cut, subdivide, merge
│   │   │   └── MeshValidator.cs
│   │   ├── Primitives/
│   │   │   └── PrimitiveFactory.cs  # Cube, sphere, cylinder, plane, cone, torus
│   │   ├── Math/
│   │   │   ├── Ray.cs
│   │   │   ├── BoundingShapes.cs
│   │   │   └── Intersection.cs      # Ray-triangle, ray-edge, ray-vertex
│   │   └── Commands/
│   │       ├── ICommand.cs          # Undo/redo command interface
│   │       ├── CommandStack.cs
│   │       ├── TransformCommand.cs
│   │       ├── ExtrudeCommand.cs
│   │       ├── LoopCutCommand.cs
│   │       └── DeleteCommand.cs
│   │
│   ├── Editor/                      # Editor logic (selection, tools, modes)
│   │   ├── EditorState.cs           # Global editor state machine
│   │   ├── Scene.cs                 # Scene graph (objects, selection)
│   │   ├── Selection/
│   │   │   ├── SelectionManager.cs
│   │   │   ├── RayCaster.cs         # GPU-free picking via ray-mesh tests
│   │   │   └── SelectionMode.cs     # Vertex/Edge/Face enum + logic
│   │   ├── Tools/
│   │   │   ├── ITool.cs
│   │   │   ├── SelectTool.cs
│   │   │   ├── MoveTool.cs          # G key
│   │   │   ├── RotateTool.cs        # R key
│   │   │   ├── ScaleTool.cs         # S key
│   │   │   ├── ExtrudeTool.cs       # E key
│   │   │   └── LoopCutTool.cs       # Ctrl+R
│   │   └── Texturing/
│   │       ├── PaletteManager.cs    # Built-in palette + custom import
│   │       ├── FaceColorPicker.cs   # Pick color from palette for face
│   │       └── UVMapper.cs          # Single-point UV per face
│   │
│   ├── Rendering/                   # MonoGame rendering layer
│   │   ├── Viewport.cs             # 3D viewport (camera, render loop)
│   │   ├── Camera.cs               # Orbit/pan/zoom camera
│   │   ├── GridRenderer.cs         # Infinite grid
│   │   ├── MeshRenderer.cs         # Renders HalfEdgeMesh with shaders
│   │   ├── GizmoRenderer.cs        # Transform gizmos (translate/rotate/scale)
│   │   ├── OutlineRenderer.cs      # Edge outline pass
│   │   ├── SelectionRenderer.cs    # Highlight selected verts/edges/faces
│   │   └── VertexFormats.cs        # Custom vertex declarations
│   │
│   ├── Input/                       # Input abstraction
│   │   ├── InputManager.cs          # Unified input (mouse+kb+gamepad)
│   │   ├── InputAction.cs           # Action mapping (e.g., "Grab" → G key or gamepad)
│   │   ├── MouseState.cs            # Delta tracking, button combos
│   │   ├── KeyboardShortcuts.cs     # Blender-style keybinds
│   │   └── GamepadMapping.cs        # Gamepad-specific controls
│   │
│   ├── UI/                          # UI layer (ImGui.NET, abstracted)
│   │   ├── IUIBackend.cs            # Interface for UI backend swapping
│   │   ├── ImGuiBackend.cs          # ImGui.NET implementation
│   │   ├── ImGuiRenderer.cs         # MonoGame <-> ImGui bridge
│   │   ├── Theme.cs                 # Dark theme configuration
│   │   ├── Panels/
│   │   │   ├── ViewportPanel.cs     # 3D viewport ImGui window
│   │   │   ├── PropertiesPanel.cs   # Object/mesh properties
│   │   │   ├── SceneHierarchy.cs    # Scene tree view
│   │   │   ├── ToolbarPanel.cs      # Top toolbar (primitives, tools)
│   │   │   ├── PalettePanel.cs      # Color palette / texture panel
│   │   │   └── StatusBar.cs         # Bottom status bar
│   │   └── Dialogs/
│   │       ├── FileDialog.cs        # Open/Save/Export
│   │       └── PreferencesDialog.cs # Settings
│   │
│   └── IO/                          # File I/O
│       ├── TinyMeshFormat.cs        # .tmesh native binary format
│       ├── ObjExporter.cs           # OBJ import/export
│       ├── ObjImporter.cs
│       ├── GltfExporter.cs          # glTF/GLB export
│       └── GltfImporter.cs          # glTF/GLB import
│
├── Content/
│   └── Assets/
│       ├── Effects/
│       │   ├── FlatShading.fx       # Flat shaded + lighting
│       │   ├── EdgeOutline.fx       # Edge outline post-process
│       │   ├── Grid.fx              # Infinite grid shader
│       │   ├── Gizmo.fx             # Unlit gizmo shader
│       │   └── Selection.fx         # Selection highlight shader
│       ├── Textures/
│       │   └── default_palette.png  # Built-in color palette
│       └── Fonts/
│           └── editor_font.spritefont
│
└── Tests/
    ├── Core/
    │   ├── HalfEdgeMeshTests.cs
    │   ├── PrimitiveFactoryTests.cs
    │   ├── MeshOperationsTests.cs
    │   ├── RayCastingTests.cs
    │   └── CommandStackTests.cs
    ├── IO/
    │   ├── TinyMeshFormatTests.cs
    │   ├── ObjImportExportTests.cs
    │   └── GltfImportExportTests.cs
    └── Editor/
        ├── SelectionTests.cs
        └── ToolTests.cs
```

---

## Visual Style Guide

### Design Philosophy
**Clean. Minimal. Professional.** Every pixel earns its place. No decorative clutter — use whitespace, contrast, and subtle color to guide the eye. The editor should feel like a precision instrument, not a toy.

### Color Palette — UI (VS Code / GitHub-inspired)

| Token | Hex | Usage |
|-------|-----|-------|
| `bg-base` | `#1E1E2E` | Main background (deepest layer) |
| `bg-surface` | `#252536` | Panel backgrounds, sidebars |
| `bg-elevated` | `#2D2D40` | Hovered panels, popups, tooltips |
| `bg-input` | `#1A1A2A` | Input fields, text boxes |
| `border-subtle` | `#333348` | Panel borders, separators (barely visible) |
| `border-focused` | `#5568D4` | Focused input borders, active panel edge |
| `text-primary` | `#D4D4E0` | Primary text (not pure white — less strain) |
| `text-secondary` | `#8888A0` | Secondary text, labels, disabled |
| `text-muted` | `#555568` | Hints, placeholders |
| `accent-primary` | `#5568D4` | Primary accent — buttons, active tabs, focus rings |
| `accent-hover` | `#6B7FE8` | Hovered accent elements |
| `accent-pressed` | `#4455B0` | Pressed/active accent |
| `accent-secondary` | `#8B5CF6` | Secondary accent — selected items, badges |
| `success` | `#4ADE80` | Success states, confirmed actions |
| `warning` | `#FBBF24` | Warnings, unsaved indicators |
| `error` | `#F87171` | Errors, destructive actions |
| `selection-bg` | `#5568D4` at 20% opacity | Selected list items, highlighted rows |

### Color Palette — 3D Viewport

| Token | Hex | Usage |
|-------|-----|-------|
| `viewport-bg` | `#1A1A28` | Viewport background (slightly different from UI) |
| `grid-major` | `#3A3A50` at 60% | Major grid lines |
| `grid-minor` | `#2A2A3C` at 30% | Minor grid lines |
| `grid-x-axis` | `#F87171` at 70% | X axis line (red) |
| `grid-z-axis` | `#60A5FA` at 70% | Z axis line (blue) |
| `grid-y-axis` | `#4ADE80` at 70% | Y axis line (green, for vertical ref) |
| `mesh-edge` | `#1A1A28` | Default edge outline color (near-black) |
| `mesh-face-default` | `#6B7280` | Default uncolored face |
| `gizmo-x` | `#FF6B6B` | X gizmo axis (warm red) |
| `gizmo-y` | `#6BCB77` | Y gizmo axis (green) |
| `gizmo-z` | `#6BA3FF` | Z gizmo axis (cool blue) |
| `gizmo-center` | `#FFFFFF` | Gizmo center sphere |
| `select-vertex` | `#FFFFFF` | Selected vertex dot |
| `select-edge` | `#6B7FE8` | Selected edge highlight |
| `select-face` | `#5568D4` at 30% | Selected face tint overlay |
| `hover-highlight` | `#FBBF24` at 25% | Hovered element pre-selection |

### Typography

- **Font**: Use a clean monospace or semi-monospace font for the UI — `JetBrains Mono`, `Cascadia Code`, or `IBM Plex Mono` (pick one that ships well as a bitmap font in MonoGame)
- **Size hierarchy**:
  - Panel titles: 14px, `text-primary`, semi-bold
  - Body/labels: 12px, `text-secondary`
  - Input values: 12px, `text-primary`, monospace
  - Status bar: 11px, `text-muted`
- **No ALL CAPS** except for section headers in the toolbar
- Generous line spacing (1.4x) in property panels

### ImGui Styling Rules

```
// Rounding
WindowRounding     = 4.0
ChildRounding      = 4.0
FrameRounding      = 3.0
PopupRounding      = 4.0
ScrollbarRounding  = 6.0
GrabRounding       = 3.0
TabRounding        = 4.0

// Spacing
WindowPadding      = (10, 10)
FramePadding       = (6, 4)
ItemSpacing        = (8, 6)
ItemInnerSpacing   = (6, 4)

// Borders
WindowBorderSize   = 1.0
ChildBorderSize    = 0.0   // No inner borders — use spacing
FrameBorderSize    = 0.0   // Borderless inputs (use bg contrast)
PopupBorderSize    = 1.0
TabBorderSize      = 0.0

// Scrollbar
ScrollbarSize      = 10.0  // Thin scrollbars
GrabMinSize        = 8.0
```

### 3D Viewport Visual Rules

1. **Grid**: Infinite ground plane. Minor lines fade in as camera zooms closer. Major lines every 10 units. Axis lines (X=red, Z=blue) are always visible but not overpowering — use 70% opacity. Grid fades to transparent at distance.

2. **Flat Shading**: Single directional light from upper-right-front (normalized direction `(0.4, 0.7, 0.5)`). Ambient light at 25% intensity. No specular — keep it matte and clean.

3. **Edge Outlines**: Thin (1-2px) near-black outlines on all mesh edges. Gives geometry clean definition without being heavy. Edges darken slightly based on angle to camera (silhouette edges slightly thicker).

4. **Selection Glow**: Selected vertices, edges, and faces get a subtle soft glow effect:
   - Vertices: White dot with a 2px soft glow halo
   - Edges: Accent blue with 1px soft bloom on each side
   - Faces: Translucent accent blue overlay with soft edge falloff
   - Glow is additive blended, not heavy — think "precision highlight" not "neon"

5. **Gizmo Style**: Clean geometric gizmos:
   - Translate: Arrow tips with thin shafts, color-coded per axis
   - Rotate: Thin arc rings around object, color-coded
   - Scale: Small cubes at axis tips with thin shafts
   - Active/hovered axis brightens + slight bloom
   - Always rendered on top (no depth test), constant screen size

6. **Hover Preview**: When hovering over geometry, show a subtle warm highlight (`#FBBF24` at 25%) to preview what will be selected.

7. **Background Gradient**: Optional subtle vertical gradient from `#1A1A28` (top) to `#141420` (bottom) — gives depth without distraction. Can toggle to solid color.

### UI Layout Spacing

```
┌─────────────────────────────────────────────────────────┐
│ Menu Bar (File, Edit, Mesh, View, Help)        24px h   │
├──────────┬──────────────────────────────┬───────────────┤
│          │                              │               │
│ Toolbar  │     3D Viewport              │  Properties   │
│  48px w  │     (fills remaining)        │   260px w     │
│          │                              │               │
│  icons   │                              │  Transform    │
│  only,   │                              │  Mesh Stats   │
│  tooltip │                              │  Material     │
│  on      │                              │               │
│  hover   │                              │               │
├──────────┴──────────────────────────────┴───────────────┤
│ Status Bar (mode, tool, counts, FPS)           20px h   │
└─────────────────────────────────────────────────────────┘
```

- **Toolbar**: Icon-only with tooltips. Vertical strip on the left. 48px wide. Grouped: Selection tools | Transform tools | Mesh edit tools | Primitive creation.
- **Properties**: Right panel, 260px. Collapsible sections with subtle headers. Clean numeric inputs with drag-to-adjust.
- **Scene Hierarchy**: Dockable, defaults to left side below toolbar or as a tab. Minimal tree with indent lines.
- **Palette Panel**: Dockable, defaults below Properties. Grid of color swatches.
- All panels: 1px `border-subtle` separator, no heavy borders. Panels feel like zones, not boxes.

### Animation & Transitions
- Panel resize: instant (no animation — keep it snappy)
- Button hover: 100ms color transition
- Selection change: instant highlight
- Gizmo hover: 150ms bloom fade-in
- Camera movement: smooth lerp (configurable smoothing factor)

### Iconography
- Use simple geometric/line-art icons (no filled heavy icons)
- Monochrome `text-secondary` by default, `accent-primary` when active
- 16×16 or 20×20 pixel grid
- Consider generating programmatically with ImGui draw primitives to avoid asset dependencies

---

## Implementation Stages

Each stage is a reviewable milestone. Stages are designed so that multiple todos within a stage can be parallelized across agents.

**Per-task commit rule**: Every task (todo ID) must produce at least one well-formed conventional commit. Update CHANGELOG.md at each stage review point. See the Git Conventions & Changelog section for format and examples.

---

### Stage 1: Foundation & Project Structure
**Goal**: Restructure the project, integrate ImGui.NET, get a blank editor window with an ImGui dark-themed UI running.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s1-project-structure` | Create project structure | Create all directories and placeholder files. Update .csproj with ImGui.NET NuGet package (`MonoGame.ImGuiNet` or `ImGui.NET`). Keep existing content pipeline. | No (do first) |
| `s1-imgui-integration` | Integrate ImGui.NET with MonoGame | Set up ImGuiRenderer that bridges MonoGame's GraphicsDevice with ImGui. Handle input forwarding (keyboard/mouse → ImGui). Render ImGui draw data each frame. | Depends on s1-project-structure |
| `s1-dark-theme` | Configure dark theme | Create `Theme.cs` implementing the full Visual Style Guide above: VS Code/GitHub-inspired color palette, all ImGui style vars (rounding, spacing, borders, scrollbar), font loading (JetBrains Mono or Cascadia Code as bitmap font). Every color token from the palette table must be defined as a constant. | Depends on s1-imgui-integration |
| `s1-ui-backend-interface` | Create IUIBackend abstraction | Define `IUIBackend` interface so UI implementation can be swapped later. Wrap ImGui calls behind this abstraction. Keep it thin — don't over-abstract. | Depends on s1-project-structure |
| `s1-dockable-layout` | Set up dockable window layout | Configure ImGui docking (viewport panel, properties, hierarchy, toolbar, status bar). Use ImGui DockSpace for the main window layout. | Depends on s1-imgui-integration |
| `s1-game-refactor` | Refactor Game1.cs | Strip demo code from Game1.cs. Set up proper Initialize/Update/Draw cycle that delegates to EditorState. Create EditorState skeleton. | Depends on s1-project-structure |

**Review Point**: At this point we should have a running application with a dark-themed ImGui UI, dockable panels (empty), and clean project structure. This is the point to verify ImGui performance on target hardware.
**Git**: Tag `v0.1.0`. Update CHANGELOG.md with all Stage 1 entries under `## [0.1.0]`.

---

### Stage 2: 3D Viewport & Camera System
**Goal**: Render a 3D grid in the viewport with orbit/pan/zoom camera using Blender-style controls.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s2-camera` | Implement Camera system | Orbit camera with: MMB drag = orbit, Shift+MMB = pan, Scroll = zoom. Store position, target, up, FOV, near/far. Smooth interpolation. Numpad shortcuts for axis-aligned views (1=front, 3=side, 7=top, 5=ortho toggle). | Yes |
| `s2-grid-shader` | Create grid shader | Write `Grid.fx` — infinite ground plane grid per Visual Style Guide: minor lines at `grid-minor` fading in on zoom, major lines at `grid-major` every 10 units, axis lines (X=`#F87171` 70%, Z=`#60A5FA` 70%). Grid fades to transparent at distance. Viewport background `#1A1A28` with optional subtle vertical gradient to `#141420`. | Yes |
| `s2-grid-renderer` | Implement GridRenderer | Render the infinite grid using the grid shader. Handle camera distance-based LOD for grid density. | Depends on s2-grid-shader |
| `s2-viewport-panel` | Wire viewport to ImGui panel | Render the 3D scene to a RenderTarget2D, display as ImGui image in the viewport panel. Handle viewport resize. Forward mouse events only when viewport is focused/hovered. | Depends on s2-camera |
| `s2-input-system` | Input abstraction layer | Create InputManager with action mapping. Track mouse deltas, button states, key combos. Support simultaneous mouse+keyboard. Gamepad stubs. | Yes |
| `s2-gizmo-shader` | Create gizmo shader | Write `Gizmo.fx` — unlit, always-on-top (no depth test), constant screen-size. Per Visual Style Guide: clean geometric style, color-coded axes (`gizmo-x/y/z`), active/hovered axis brightens with slight bloom effect (additive pass). | Yes |

**Review Point**: We should now see a 3D grid with smooth Blender-style camera navigation. The viewport renders inside an ImGui panel. Time to verify camera feel and grid rendering.
**Git**: Tag `v0.2.0`. Update CHANGELOG.md with Stage 2 entries.

---

### Stage 3: Core Mesh Data Structure & Primitives
**Goal**: Implement the half-edge mesh data structure and generate primitive shapes.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s3-halfedge-mesh` | Implement HalfEdgeMesh | Half-edge data structure with Vertex, HalfEdge, Face classes. Support: add/remove vertices/edges/faces, adjacency queries (vertex neighbors, face neighbors, edge loop traversal), boundary detection. This is the foundation of everything. | No (do first) |
| `s3-halfedge-tests` | Write HalfEdgeMesh tests | Thorough unit tests: construction, topology queries, Euler operations, boundary detection, manifold validation. | Depends on s3-halfedge-mesh |
| `s3-primitive-cube` | Primitive: Cube | Generate a unit cube as HalfEdgeMesh. Parameterize: width, height, depth, segments per axis. | Depends on s3-halfedge-mesh |
| `s3-primitive-sphere` | Primitive: UV Sphere | Generate UV sphere. Parameterize: radius, rings, segments. | Depends on s3-halfedge-mesh |
| `s3-primitive-cylinder` | Primitive: Cylinder | Generate cylinder. Parameterize: radius, height, segments, capped. | Depends on s3-halfedge-mesh |
| `s3-primitive-plane` | Primitive: Plane | Generate subdivided plane. Parameterize: width, height, subdivisions X/Y. | Depends on s3-halfedge-mesh |
| `s3-primitive-cone` | Primitive: Cone | Generate cone. Parameterize: radius, height, segments, capped. | Depends on s3-halfedge-mesh |
| `s3-primitive-torus` | Primitive: Torus | Generate torus. Parameterize: major radius, minor radius, major segments, minor segments. | Depends on s3-halfedge-mesh |
| `s3-primitive-tests` | Write primitive tests | Test each primitive: vertex count, face count, topology validity, manifold check. | Depends on s3-primitive-* |
| `s3-mesh-validator` | Mesh validation | Validate mesh integrity: manifold check, no duplicate vertices, consistent winding, no degenerate faces. Repair utilities. | Depends on s3-halfedge-mesh |

**Review Point**: All primitives generate valid half-edge meshes. Tests pass. No rendering yet — pure data.
**Git**: Tag `v0.3.0`. Update CHANGELOG.md with Stage 3 entries.

---

### Stage 4: Mesh Rendering & Shaders
**Goal**: Render HalfEdgeMesh objects in the viewport with flat shading and edge outlines.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s4-vertex-formats` | Define custom vertex formats | `VertexPositionNormalColor` for flat shading (per-face normals, per-face color). Flat shading requires duplicated vertices per face so each face has its own normal. | Yes |
| `s4-flat-shader` | Create flat shading shader | Write `FlatShading.fx`: per-face flat shading with single directional light from upper-right-front `(0.4, 0.7, 0.5)`, ambient at 25% intensity, no specular (matte finish). Accept world/view/projection matrices. Support per-vertex color (from palette). Point-sampled texture support. | Yes |
| `s4-edge-outline-shader` | Create edge outline shader | Write `EdgeOutline.fx`: thin (1-2px) near-black (`#1A1A28`) edge outlines per Visual Style Guide. Geometry-based line list approach (Pi-friendly). Silhouette edges slightly thicker based on angle to camera. | Yes |
| `s4-mesh-renderer` | Implement MeshRenderer | Convert HalfEdgeMesh → vertex/index buffers. Rebuild buffers on mesh change (dirty flag). Draw with flat shader. Handle per-face colors. | Depends on s4-vertex-formats, s4-flat-shader |
| `s4-outline-renderer` | Implement OutlineRenderer | Render mesh wireframe/edges as lines on top of solid mesh. Configurable color (black default). | Depends on s4-edge-outline-shader |
| `s4-selection-shader` | Create selection highlight shader | Write `Selection.fx` per Visual Style Guide: vertices = white dot + 2px soft glow halo, edges = accent blue + 1px soft bloom, faces = translucent accent blue overlay with soft edge falloff. Additive blended glow — subtle "precision highlight" not neon. Hover preview = warm `#FBBF24` at 25%. | Yes |
| `s4-selection-renderer` | Implement SelectionRenderer | Render selection highlights using selection shader. Different visuals per mode (vertex dots, edge highlights, face tint). | Depends on s4-selection-shader |
| `s4-scene` | Implement Scene | Scene class holding a list of mesh objects with transforms. Add/remove objects. Track active/selected object. | Yes |

**Review Point**: Can render primitive meshes with flat shading and edge outlines. Looks like a proper low-poly editor. Verify visual quality and performance.
**Git**: Tag `v0.4.0`. Update CHANGELOG.md with Stage 4 entries.

---

### Stage 5: Selection & Transform Tools
**Goal**: Implement Blender-style selection and transform (G/R/S) with ray-casting picking.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s5-ray-math` | Ray intersection math | Ray-triangle, ray-edge (closest point within threshold), ray-vertex (sphere test). BVH or brute force (fine for low-poly). | Yes |
| `s5-ray-tests` | Ray intersection tests | Unit tests for all intersection types with known geometry. | Depends on s5-ray-math |
| `s5-raycaster` | Implement RayCaster | Screen-to-world ray from mouse position. Test against mesh geometry based on selection mode (vertex/edge/face). Return closest hit. | Depends on s5-ray-math |
| `s5-selection-manager` | Selection system | SelectionManager: click-select, Shift+click multi-select, box select (drag rectangle), select all (A), deselect (Alt+A). Track selected vertices/edges/faces per mesh. | Depends on s5-raycaster |
| `s5-selection-modes` | Selection mode switching | 1=Vertex, 2=Edge, 3=Face mode switching. Convert selection between modes (e.g., selecting a face selects its vertices when switching to vertex mode). Tab = toggle edit mode. | Depends on s5-selection-manager |
| `s5-move-tool` | Move/Grab tool (G key) | Press G → enter grab mode → mouse moves selection → click to confirm, Esc/RMB to cancel. Axis constraint: G then X/Y/Z. Numeric input for precise values. | Depends on s5-selection-manager |
| `s5-rotate-tool` | Rotate tool (R key) | Press R → enter rotate mode → mouse rotates → confirm/cancel. Axis constraint: R then X/Y/Z. Rotate around selection center. | Depends on s5-selection-manager |
| `s5-scale-tool` | Scale tool (S key) | Press S → enter scale mode → mouse scales → confirm/cancel. Axis constraint. Uniform and non-uniform scaling. | Depends on s5-selection-manager |
| `s5-gizmo-renderer` | Transform gizmos | Render translate/rotate/scale gizmos at selection pivot. Click-drag on gizmo axis to constrain. Color-coded axes (R/G/B = X/Y/Z). | Depends on s5-selection-manager |
| `s5-snapping` | Grid snapping | Hold Ctrl during transform for grid snap. Configurable snap increment. Vertex snapping (snap to nearby vertex). | Depends on s5-move-tool |

**Review Point**: Full Blender-style selection and G/R/S transforms working. Test the "feel" — this is critical UX.
**Git**: Tag `v0.5.0`. Update CHANGELOG.md with Stage 5 entries.

---

### Stage 6: Mesh Editing Operations
**Goal**: Implement core mesh editing tools: extrude, loop cut, subdivide, delete, merge.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s6-extrude` | Extrude faces/edges | E key: extrude selected faces along normals (or selected edges). Creates new geometry, immediately enters grab mode along normal. Support extrude region (connected faces) and individual faces. | Yes |
| `s6-loop-cut` | Loop cut (Ctrl+R) | Ctrl+R: hover over edge → show preview loop → scroll to adjust cuts → click to confirm. Insert edge loop across mesh. Slide to adjust position. | Yes |
| `s6-subdivide` | Subdivide | Right-click menu → Subdivide. Split selected faces into smaller faces. Support 1-level subdivision. | Yes |
| `s6-delete` | Delete (X/Delete key) | Delete selected vertices/edges/faces. Options: vertices, edges, faces, dissolve (remove without creating holes). | Yes |
| `s6-merge` | Merge vertices | M key: merge selected vertices. Options: at center, at first, at last, by distance (remove doubles). | Yes |
| `s6-normals` | Recalculate normals | Ctrl+N: recalculate face normals to point outward. Flip normals for selected faces. | Yes |
| `s6-duplicate` | Duplicate (Shift+D) | Duplicate selected geometry, immediately enter grab mode. | Yes |
| `s6-mesh-op-tests` | Mesh operation tests | Unit tests for each operation: topology correctness, vertex counts, face counts, manifold preservation. | Depends on all s6-* |

**Review Point**: Core editing tools work correctly. Test workflow: create cube → extrude face → loop cut → adjust. Verify topology stays clean.
**Git**: Tag `v0.6.0`. Update CHANGELOG.md with Stage 6 entries.

---

### Stage 7: Undo/Redo & Command System
**Goal**: Full undo/redo for all operations.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s7-command-interface` | ICommand interface | Define ICommand with Execute(), Undo(), Redo(). CommandStack with push/pop, undo depth limit. | No (do first) |
| `s7-transform-command` | Transform commands | Wrap move/rotate/scale in commands. Store before/after positions. | Depends on s7-command-interface |
| `s7-mesh-edit-commands` | Mesh editing commands | Wrap extrude/loop-cut/subdivide/delete/merge in commands. Store mesh state snapshots (or reverse operations). | Depends on s7-command-interface |
| `s7-command-tests` | Command system tests | Test undo/redo sequences. Verify mesh state is correctly restored. Test undo stack depth limit. | Depends on s7-transform-command, s7-mesh-edit-commands |
| `s7-keybinds` | Wire Ctrl+Z / Ctrl+Shift+Z | Connect undo/redo to keyboard shortcuts. Show undo history in UI (optional). | Depends on s7-command-interface |

**Review Point**: Undo/redo works for all operations. Critical for usability.
**Git**: Tag `v0.7.0`. Update CHANGELOG.md with Stage 7 entries.

---

### Stage 8: Texturing & Color System
**Goal**: Per-face color assignment using palette textures with single-point UVs.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s8-palette-texture` | Create default palette | Generate a default color palette texture (e.g., 16×16 grid of 256 colors — basic hues, shades, skin tones, metallic colors). Ship as `default_palette.png`. | Yes |
| `s8-palette-manager` | PaletteManager | Load/manage palette textures. Map palette grid positions to UV coordinates. Support custom texture import (PNG). | Yes |
| `s8-uv-mapper` | Single-point UV mapping | When a face is assigned a color from the palette, set all face vertex UVs to the center of that palette cell. This gives a single solid color per face. | Depends on s8-palette-manager |
| `s8-face-color-picker` | Face color picker tool | UI panel showing the palette grid. Click a color, then click faces to paint. Alt+click to sample color from face. Support painting multiple faces (drag paint). | Depends on s8-palette-manager, s8-uv-mapper |
| `s8-palette-panel` | Palette UI panel | ImGui panel showing the palette as an image grid. Color preview, current color indicator. Sliders for custom color entry. | Depends on s8-palette-manager |
| `s8-texture-import` | Custom texture import | Load user PNG textures as palette sources. Display in palette panel. | Depends on s8-palette-manager |

**Review Point**: Can paint faces with colors from a palette. Verify the single-point UV approach renders correctly with point-sampling.
**Git**: Tag `v0.8.0`. Update CHANGELOG.md with Stage 8 entries.

---

### Stage 9: File I/O
**Goal**: Save/load projects and export to standard formats.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s9-tmesh-format` | .tmesh native format | Binary format: header (version, counts), vertices, half-edges, faces, UV data, palette reference, editor state (camera pos, selection). Fast load/save. | Yes |
| `s9-obj-export` | OBJ export | Export mesh as Wavefront OBJ. Include MTL file with palette colors. Handle triangulation of n-gon faces. | Yes |
| `s9-obj-import` | OBJ import | Import OBJ files into HalfEdgeMesh. Parse vertices, faces, normals, UVs. Build half-edge topology. | Yes |
| `s9-gltf-export` | glTF/GLB export | Export as glTF 2.0 (JSON+bin) or GLB (single binary). Include mesh, materials (palette colors), textures. Use a glTF library (SharpGLTF NuGet). | Yes |
| `s9-gltf-import` | glTF/GLB import | Import glTF/GLB files. Convert to HalfEdgeMesh. Handle materials → palette mapping. | Yes |
| `s9-file-dialog` | File dialog UI | ImGui file browser dialog. Open, Save, Save As, Export. Recent files list. File type filters. | Yes |
| `s9-io-tests` | I/O round-trip tests | Test: create mesh → save .tmesh → load → verify identical. Same for OBJ and glTF round-trips. | Depends on all s9-* |

**Review Point**: Full save/load/export pipeline. Test round-trip integrity.
**Git**: Tag `v0.9.0`. Update CHANGELOG.md with Stage 9 entries.

---

### Stage 10: UI Polish & Editor Panels
**Goal**: Complete the editor UI with all panels, menus, and polish.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s10-properties-panel` | Properties panel | Right panel (260px) per Visual Style Guide: collapsible sections with subtle headers, clean numeric inputs with drag-to-adjust. Show selected object name, position, rotation, scale. Mesh stats (verts, edges, faces). 1px `border-subtle` separators, no heavy borders. | Yes |
| `s10-scene-hierarchy` | Scene hierarchy | Tree view of scene objects. Click to select. Drag to reparent (if we support hierarchy). Right-click context menu (rename, delete, duplicate). | Yes |
| `s10-toolbar` | Toolbar panel | Left-side vertical toolbar per Visual Style Guide: 48px wide, icon-only with tooltips on hover. Grouped sections: Selection tools | Transform tools | Mesh edit tools | Primitive creation. Icons monochrome `text-secondary`, `accent-primary` when active. Programmatic ImGui draw-primitive icons (no asset deps). | Yes |
| `s10-status-bar` | Status bar | Bottom bar (20px h) per Visual Style Guide: vertex/edge/face count, selection count, current tool, current mode, FPS counter, memory usage. 11px `text-muted` font. | Yes |
| `s10-menu-bar` | Main menu bar | File (New, Open, Save, Export, Quit), Edit (Undo, Redo, Preferences), Mesh (Primitives, Operations), View (toggle panels, viewport options). | Yes |
| `s10-right-click-menu` | Context menu | Right-click context menu with context-sensitive options based on selection mode and current state. | Yes |
| `s10-keyboard-help` | Keyboard shortcut overlay | Popup/panel showing all keyboard shortcuts. Help → Keyboard Shortcuts. | Yes |

**Review Point**: Full editor UI. Test complete workflow end-to-end.
**Git**: Tag `v0.10.0`. Update CHANGELOG.md with Stage 10 entries.

---

### Stage 11: Gamepad Support & Input Polish
**Goal**: Full gamepad support and input refinement.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s11-gamepad-camera` | Gamepad camera controls | Left stick = orbit, Right stick = pan, Triggers = zoom. Button to reset camera. | Yes |
| `s11-gamepad-tools` | Gamepad tool controls | D-pad = select tool, A = confirm, B = cancel, X = extrude, Y = delete. Bumpers = cycle selection mode. | Yes |
| `s11-gamepad-navigation` | Gamepad UI navigation | Navigate ImGui panels with gamepad. Focus management between 3D viewport and UI panels. | Yes |
| `s11-input-config` | Configurable keybinds | Allow users to remap keyboard and gamepad controls. Save/load keybind config. | Depends on s11-gamepad-* |

**Review Point**: Full gamepad workflow tested. Verify all tools accessible without keyboard.
**Git**: Tag `v0.11.0`. Update CHANGELOG.md with Stage 11 entries.

---

### Stage 12: Performance & Pi Optimization
**Goal**: Optimize for Raspberry Pi performance.

| ID | Task | Description | Parallelizable |
|----|------|-------------|----------------|
| `s12-mesh-batching` | Mesh draw batching | Batch multiple mesh objects into single draw calls where possible. Reduce state changes. | Yes |
| `s12-buffer-management` | Efficient buffer updates | Only rebuild vertex/index buffers for modified meshes (dirty flag). Partial buffer updates if possible. | Yes |
| `s12-shader-optimization` | Shader optimization | Profile shaders on Pi. Reduce instruction count, minimize texture samples. Use OpenGL ES compatible features. | Yes |
| `s12-memory` | Memory optimization | Pool allocations for mesh operations. Minimize GC pressure. Object pooling for frequently created/destroyed objects. | Yes |
| `s12-profiler` | Built-in profiler | Simple ImGui profiler window: frame time breakdown, draw call count, vertex count, memory usage. | Yes |

**Review Point**: Performance verified on Raspberry Pi. Target: 30+ FPS with 10K triangle scene.
**Git**: Tag `v1.0.0` — first full release. Update CHANGELOG.md with Stage 12 entries and stamp `## [1.0.0]`.

---

## Future Phases (Not in this plan)
- **Skeletal rigging**: Bone creation, weight painting, basic animation
- **Quad-view**: Split viewport into 4 orthographic/perspective views
- **Plugin system**: Allow user extensions
- **Procedural generation**: Noise-based terrain, L-systems
- **UV unwrapping**: Full UV editor for traditional texturing

---

## NuGet Packages Required
- `MonoGame.Framework.DesktopGL` (already present)
- `MonoGame.ImGuiNet` or `ImGui.NET` + custom MonoGame renderer
- `SharpGLTF.Toolkit` (for glTF/GLB import/export)
- Existing content pipeline packages (already present)

## Key Technical Notes
1. **Half-edge mesh** is chosen over simple vertex/index because it enables efficient adjacency queries needed for loop cuts, extrude, edge loops, and topology operations.
2. **Flat shading** requires duplicating vertices per-face so each face can have its own normal — this is fine for low-poly (minimal memory impact).
3. **Single-point UV** texturing: all vertices of a face share the same UV coordinate pointing to the center of a palette cell, giving a solid color per face with point-sampling.
4. **ImGui abstraction**: Keep a thin `IUIBackend` interface, but don't over-abstract. Focus on swapping the whole UI layer, not individual widgets.
5. **Gamepad**: MonoGame has built-in `GamePad.GetState()` — leverage this directly through the input abstraction.
6. **Raspberry Pi**: Target OpenGL ES 3.0 via MonoGame's DesktopGL backend. Keep shader model to vs_3_0/ps_3_0 minimum.

---

## Git Conventions & Changelog

### Commit Strategy
Every task (todo ID) produces **at least one git commit**. Larger tasks may produce multiple logical commits. Never bundle unrelated changes in a single commit.

### Commit Message Format
Use [Conventional Commits](https://www.conventionalcommits.org/) with a scope matching the area of work:

```
<type>(<scope>): <short summary>

<detailed body — what changed and why>

<optional footer with breaking changes, issue refs>

Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>
```

**Types**:
| Type | When to use |
|------|-------------|
| `feat` | New feature or capability |
| `refactor` | Restructuring without changing behavior |
| `fix` | Bug fix |
| `style` | Visual/theme changes (no logic change) |
| `shader` | Shader additions or modifications |
| `test` | Adding or updating tests |
| `docs` | Documentation changes |
| `chore` | Build config, dependencies, tooling |
| `perf` | Performance improvements |

**Scopes**: `core`, `mesh`, `primitives`, `rendering`, `shaders`, `ui`, `input`, `editor`, `tools`, `selection`, `texturing`, `io`, `camera`, `gizmo`, `commands`, `gamepad`

**Examples**:
```
feat(mesh): implement half-edge mesh data structure

Add HalfEdgeMesh, Vertex, HalfEdge, and Face classes supporting:
- Add/remove vertices, edges, and faces
- Adjacency queries (vertex neighbors, face neighbors, edge loops)
- Boundary edge detection
- Manifold validation

The half-edge structure enables efficient topology operations needed
for loop cuts, extrude, and edge loop selection.

Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>
```

```
shader(rendering): add flat shading with directional light

Create FlatShading.fx with per-face flat shading:
- Single directional light from (0.4, 0.7, 0.5)
- 25% ambient intensity, no specular (matte finish)
- Per-vertex color support for palette texturing
- Point-sampled texture mode
- VS 3.0 / PS 3.0 for Raspberry Pi compatibility

Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>
```

```
style(ui): configure VS Code-inspired dark theme

Implement Theme.cs with full Visual Style Guide:
- 18 UI color tokens (bg-base #1E1E2E through error #F87171)
- 16 viewport color tokens (grid, gizmo, selection colors)
- ImGui style vars: 4px rounding, 10px padding, thin scrollbars
- JetBrains Mono font at 12px base size

Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>
```

### Commit Frequency Per Stage

Each stage should produce commits in this order:
1. **Structure commit** — new files, directories, interfaces (if applicable)
2. **Implementation commits** — one per logical unit of work (one per todo ID minimum)
3. **Test commit** — tests for that stage's features
4. **Integration commit** — wiring everything together, verifying it works

### CHANGELOG.md

Maintain a `CHANGELOG.md` at the repository root using [Keep a Changelog](https://keepachangelog.com/) format. Update it with **every stage completion**.

```markdown
# Changelog

All notable changes to TinyMesh will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- (entries added here as work progresses)

### Changed

### Fixed

## [0.1.0] — Stage 1: Foundation
### Added
- Project structure with Core, Editor, Rendering, Input, UI, IO layers
- ImGui.NET integration with MonoGame renderer bridge
- VS Code / GitHub-inspired dark theme (18 UI + 16 viewport color tokens)
- IUIBackend abstraction for future UI toolkit swapping
- Dockable ImGui window layout (viewport, properties, hierarchy, toolbar, status)
- EditorState skeleton with proper game loop delegation
```

**Changelog update rules**:
- Every `feat` commit adds to `### Added`
- Every `fix` commit adds to `### Fixed`
- Every `refactor`/`style`/`perf` commit adds to `### Changed`
- When a stage review point is reached, stamp a version: `0.1.0` (Stage 1), `0.2.0` (Stage 2), etc.
- Keep entries concise — one line per feature, link to commit if useful

### Git Tags
Tag each stage completion:
- `v0.1.0` — Stage 1 complete
- `v0.2.0` — Stage 2 complete
- etc.

This lets us roll back to any stage boundary cleanly.

### Branch Strategy
Work on `main` with atomic commits. If a stage introduces risk, create a `stage-N` branch and merge via a squash-merge or regular merge when the review point passes.
