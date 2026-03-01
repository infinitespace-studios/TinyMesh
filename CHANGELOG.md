# Changelog

All notable changes to TinyMesh will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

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
