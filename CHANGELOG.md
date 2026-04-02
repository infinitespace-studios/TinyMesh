# Changelog

All notable changes to TinyMesh will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed
- **Drag-drop crash in Scene Hierarchy** — null pointer dereference when dragging objects in the tree view (AcceptDragDropPayload returns null during preview frames)

### Added
- **Per-vertex UV system** — per-face-corner UVs stored on half-edges, supporting UV seams
  - `HalfEdgeUVs` dictionary with `GetCornerUV`/`SetCornerUV`/`GetFaceCornerUVs` helpers
  - Backward compatible: meshes without per-corner UVs fall back to palette mode
  - MeshSnapshot captures and restores corner UVs for undo/redo
- **Custom texture support** — per-object `Texture` property with `TextureManager` for loading arbitrary images
  - MeshRenderer binds custom textures with `LinearWrap` filtering, palette with `PointClamp`
- **UV unwrapping algorithms** — 5 projection methods in `UVUnwrapper`:
  - Planar (X/Y/Z axis), Box (auto-selects best axis per face), Cylindrical, Spherical, Per-face reset
  - `UVUnwrapCommand` for full undo/redo support
  - Debug server command: `uv_unwrap` with method and axis args
- **Viewport tab system** — main viewport area has "3D Viewport" and "UV Editor" tabs
  - UV Editor tab available in Edit mode, auto-reverts when leaving Edit mode
  - View menu toggle for UV Editor
- **2D UV Editor** — full-viewport interactive UV editing panel
  - Checkerboard background, UV wireframe overlay, vertex dots with selection highlighting
  - Pan/zoom navigation (MMB drag, scroll wheel)
  - Click/Shift+click/box-select for UV vertex selection
  - G (move), S (scale), R (rotate) transforms with live preview and undo/redo
  - P key to pin/unpin vertices (pinned vertices skip transforms)
  - UV coordinate status bar
- **Weight painting undo/redo** — `WeightPaintCommand` wired into `WeightBrushTool`, captures per-stroke
- **Symmetry weight painting** — mirror painting across X/Y/Z axis with automatic mirrored vertex lookup
- **Auto-weight from bones** — envelope method (inverse bone-segment distance) with configurable falloff
  - "Auto Weights" button in WeightPaintPanel
  - Debug server command: `auto_weights`
- **I/O updates for per-corner UVs**
  - `.tmesh` v5 format with per-corner UV serialization (backward compatible with v1-v4)
  - glTF export/import uses per-corner UVs in TEXCOORD_0
  - OBJ export/import supports `vt` lines and `f v/vt/vn` format
- **Transform commands** for debug server: `set_position`, `set_rotation`, `set_scale` — directly set object transforms by name or active object
- **Scene Hierarchy / Parenting** — parent meshes to one another for hierarchical scene organization
  - SceneObject now has Parent/Children properties with computed WorldTransform
  - Scene.SetParent(), Unparent(), GetRootObjects(), MoveInHierarchy() with cycle detection
  - SetParentCommand with full undo/redo support (preserves world position on reparent)
  - SceneHierarchyPanel rewritten as recursive tree with drag-drop reparenting
  - Debug server commands: set_parent, unparent, move_in_hierarchy
  - .tmesh format v4 with parent-child serialization (backward compatible with v1-v3)
  - glTF export/import preserves hierarchy via node tree
- **Enhanced debug status endpoint** (`/status/full`) for integration testing
  - Per-vertex positions and per-face normals for the active object
  - Full selection state with element IDs and positions
  - Undo/redo stack with command descriptions
  - Camera details (FOV, near/far clip, position)
  - Object hierarchy (parent/children, local/world transforms)
  - Query params: `?object=name` to filter, `?selection=true` for selection only
- **Integration test suite** — 49 tests exercising the editor through the debug server command API
  - Scene management, mode switching, mesh operations, undo/redo, camera, parenting
  - Mesh operations (extrude, subdivide, delete, flip normals, duplicate, merge) now go through CommandStack for proper undo/redo
- Inset Face tool (I key in Face edit mode) — creates smaller inner faces connected by side quads
- Interactive mouse-driven inset amount control (drag to adjust, left-click confirms, Escape/right-click cancels)
- InsetCommand for full undo/redo support
- Inset added to Mesh menu and right-click context menu
- Object mode: X or Delete key deletes the active scene object
- Box Select tool (B key in Edit mode) — drag a rectangle to select vertices/edges/faces within; Shift+drag for additive selection
- Circle Select tool (C key in Edit mode) — paint-style additive selection with adjustable radius (scroll wheel), left-click-drag to paint, Escape/right-click to exit
- 2D overlay rendering for box selection rectangle and circle selection cursor
- 7 unit tests for inset operations

### Changed
- Bevel tool hotkey moved from B to Ctrl+B (B now used for Box Select)
- Box Select now exits mode immediately after completing a selection
- Circle Select scroll wheel no longer simultaneously zooms the camera
- Palette now supports any texture size (was hardcoded to 16×16, cutting off larger palette images)
- Palette display auto-scales to fit panel width with scroll-wheel zoom (0.5x–10x)

### Performance
- Shaders: split FlatShading.fx and EdgeOutline.fx into clip/no-clip techniques — eliminates per-pixel branching, warp divergence, and restores early-Z when mirror is off
- Shaders: moved normalize() from pixel shader to vertex shader; LightDirection pre-normalized on CPU
- MeshRenderer: per-frame uniforms (View, Projection, LightDirection, PaletteTexture) set once before object loop instead of per-object
- MeshRenderer: pre-compute ViewProjection matrix; cache clip plane per object
- MeshRenderer: batch all solid draws then all wireframe draws — reduces RasterizerState switches from 2×N to ~4 total
- GridRenderer: cache DepthStencilState as field (was allocating new one every frame)
- GizmoRenderer: pre-allocate reusable vertex array (was allocating per draw call)
- SelectionRenderer: pre-allocate reusable vertex/index arrays for box/circle select overlays
- EditorState: skip BoneRenderer in Object/Edit modes (only draw in Armature/Pose/WeightPaint/Animate)
- Palette display auto-scales to fit panel width

### Fixed
- Mirror now properly cuts faces at the mirror plane instead of distorting them by clipping vertices — faces spanning the plane get split with new intersection vertices, producing clean geometry
- Mirror preview uses global world axis (not local mesh axis)
- Mirror preview clips the mesh at the mirror plane, showing source half plus ghost mirror
- Added clip plane support to FlatShading and EdgeOutline shaders
- "Origin to Geometry Center" now visually updates the viewport (missing MarkDirty call)
- "Origin to World Origin" now correctly moves the object origin to world (0,0,0), offsetting vertices so the mesh stays in place

### Added
- FileDialog utility (ImGui-based file browser for Open/Save/Export)
- File menu fully wired: New, Open (.tmesh/.obj/.gltf/.glb), Save, Save As, Export OBJ, Export glTF, Quit
- Edit menu Undo/Redo wired to CommandStack with enabled/disabled states
- Loop Cut wired to Mesh menu and context menu (Ctrl+R)
- Duplicate wired to Mesh menu and context menu (Shift+D)
- Object mode: left-click selects scene objects via raycasting
- Object mode: G/R/S transforms with confirm/cancel
- Object mode: X/Y/Z axis lock and Shift+X/Y/Z plane lock during transforms
- Selected object wireframe highlight (accent color)
- Edit mode visual indicators: vertex dots, edge highlights, and face overlay per sub-mode
- 3-axis transform gizmo at active object position (no depth test, constant screen size)
- GizmoRenderer with active axis brightening during constrained transforms
- Edit mode tools (Move/Rotate/Scale) support Shift+X/Y/Z plane constraints
- Edit mode Move/Rotate/Scale tools work in Face and Edge modes (not just Vertex)
- SelectionHelper utility for resolving selected faces/edges to affected vertices
- ExtrudeTool (E key in Face mode) with interactive normal-direction extrusion
- LoopCutTool (Ctrl+R) with edge hover detection and mouse-wheel cut count
- LoopCutCommand for undo/redo support
- Menu Extrude and Loop Cut now use Commands for undo support

### Fixed
- Object mode Z-axis rotation was broken (Z component was hardcoded to 0)

### Changed
- 3D viewport renders directly to backbuffer (fills entire window)
- ImGui panels overlay on top of 3D scene instead of containing it
- Toolbar pinned to left edge (non-movable)
- Window is now resizable
- Keyboard/mouse input guarded by ImGui WantCapture checks

## [0.12.0] — Stage 12: Performance

### Added
- ProfilerPanel with FPS graph and memory tracking
- Wireframe toggle for mesh rendering
- Buffer invalidation system for efficient GPU updates

## [0.11.0] — Stage 11: Gamepad Support

### Added
- GamepadMapping for controller input mapping
- Gamepad camera controls in ViewportPanel (sticks for orbit/pan, triggers for zoom)
- KeyBindConfig with JSON save/load for customizable key bindings

## [0.10.0] — Stage 10: UI Polish

### Added
- PropertiesPanel showing object transform, mesh stats, and material info
- SceneHierarchyPanel with tree view for scene objects
- ToolbarPanel with icon-style tool buttons
- StatusBar showing current mode, tool, selection counts, and FPS
- PalettePanel for color palette display and selection

## [0.9.0] — Stage 9: File I/O

### Added
- .tmesh binary format (TinyMeshFormat) for native save/load
- OBJ import/export with MTL material support
- glTF/GLB import/export via SharpGLTF
- Round-trip serialization tests for all formats

## [0.8.0] — Stage 8: Texturing & Color System

### Added
- PaletteManager with 256-color runtime palette
- Per-face color storage in HalfEdgeMesh
- UVMapper for single-point UV per face (palette-based texturing)
- FaceColorPicker tool for painting face colors
- PalettePanel UI for color selection
- MeshRenderer updated to support per-face colors

## [0.7.0] — Stage 7: Undo/Redo & Command System

### Added
- ICommand interface with Execute/Undo/Redo pattern
- CommandStack with 100-depth undo limit
- TransformCommand for move/rotate/scale undo
- MeshSnapshot for topology-safe undo snapshots
- ExtrudeCommand, SubdivideCommand, DeleteCommand, MergeCommand, FlipNormalsCommand, DuplicateCommand
- Ctrl+Z / Ctrl+Shift+Z keybinds wired into EditorState
- 17 unit tests for command stack and undo/redo

## [0.6.0] — Stage 6: Mesh Editing Operations

### Added
- MeshOperations: extrude faces, loop cut, subdivide, delete (faces/edges/vertices)
- Dissolve faces/edges, merge vertices (at center/first/last/by distance)
- Flip normals, recalculate normals, duplicate faces
- Mesh editing operations wired into Mesh menu and context menu
- 15 unit tests for mesh operations

## [0.5.0] — Stage 5: Selection & Transform Tools

### Added
- Ray-triangle intersection (Möller-Trumbore algorithm) and ray-edge/ray-vertex tests
- RayCaster for GPU-free mouse picking via ray-mesh intersection
- SelectionManager with click-select, Shift+click multi-select, and select all/deselect
- Vertex/Edge/Face selection modes with selection conversion between modes
- SelectTool for point-and-click selection in the viewport
- MoveTool (G key) with axis constraint (X/Y/Z) and mouse-driven translation
- RotateTool (R key) with axis constraint and mouse-driven rotation
- ScaleTool (S key) with axis constraint and mouse-driven scaling
- SelectionRenderer for highlighting selected vertices, edges, and faces
- All tools wired into EditorState with hotkey activation
- 18 new unit tests for ray casting and selection

## [0.4.0] — Stage 4: Mesh Rendering & Shaders

### Added
- FlatShading.fx: per-face diffuse lighting, ambient, per-vertex color, no specular
- EdgeOutline.fx: solid color line shader for mesh wireframe
- Selection.fx: configurable highlight shader with glow intensity
- VertexPositionNormalColor custom vertex format for flat-shaded rendering
- MeshRenderer: HalfEdgeMesh → GPU buffers with flat shading and edge outlines
- Per-object buffer caching with dirty flag for efficient updates
- Scene graph (SceneObject + Scene) with object CRUD and selection management
- Default cube rendered in viewport on startup
- Primitive creation via Mesh menu (Cube, Sphere, Cylinder, Plane, Cone, Torus)

## [0.3.0] — Stage 3: Core Mesh Data Structure & Primitives

### Added
- Half-edge mesh data structure (Vertex, HalfEdge, Face, HalfEdgeMesh)
- O(1) adjacency queries via edge lookup dictionary
- Vertex/face CRUD, neighbor queries, boundary detection, manifold validation
- PrimitiveFactory with 6 generators: Cube, Plane, UV Sphere, Cylinder, Cone, Torus
- All primitives output valid HalfEdgeMesh with CCW winding and computed normals
- MeshValidator with 9 integrity checks and duplicate vertex repair
- 38 unit tests for mesh data structure and primitive generation (50 total)

## [0.2.0] — Stage 2: 3D Viewport & Camera System

### Added
- Orbit camera with Blender-style controls (MMB orbit, Shift+MMB pan, scroll zoom)
- Axis-aligned view snapping via numpad (1=Front, 3=Right, 7=Top, 5=Ortho toggle)
- Orthographic/perspective projection toggle
- Infinite grid shader with antialiased lines and distance-based fade
- Color-coded axis lines (red=X, blue=Z) per visual style guide
- Gizmo shader with brightness/hover support (unlit, always-on-top)
- Unified input abstraction (keyboard, mouse, gamepad) with press/release detection
- GridRenderer drawing infinite XZ plane with grid shader
- 3D viewport ImGui panel with render-to-texture and dynamic resizing
- Full integration: camera + input + grid + viewport wired through EditorState

## [0.1.0] — Stage 1: Foundation

### Added
- Project structure with Core, Editor, Rendering, Input, UI, IO directory layers
- ImGui.NET integration with MonoGame via MonoGame.ImGuiNet NuGet package
- IUIBackend abstraction interface for future UI toolkit swapping
- ImGuiBackend implementation bridging ImGui.NET to MonoGame
- VS Code / GitHub-inspired dark theme with 17 UI + 16 viewport color tokens
- Full ImGui styling: 4px rounding, 10px padding, thin scrollbars, dark palette
- Dockable ImGui window layout (Viewport, Properties, Scene Hierarchy, Palette)
- Main menu bar with File, Edit, Mesh, View, Help menus
- EditorState skeleton with Object/Edit mode and Vertex/Edge/Face edit modes
- Refactored Game1.cs as thin editor shell delegating to EditorState and UI backend
