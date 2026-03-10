# Changelog

## [Unreleased]

### Features
- **Snap to Grid** — Added a toggleable snap-to-grid system for precise modelling. When enabled, move operations snap vertex positions to grid increments (default 0.25 units), rotations snap to angle steps (default 15°), and scale snaps to size increments (default 0.1). Works across all transform contexts: Edit mode tools (Move/Rotate/Scale/Extrude/Inset), Object mode transforms, and Bone pose transforms. Toggle via Ctrl+Shift+S or the toolbar "Sn" button. Snap settings (enable/disable and increment values) are configurable in the Properties panel. Current snap status is shown in the StatusBar. All transform tools accumulate movement from the drag start and recompute from original positions, ensuring smooth snapping without excessive mouse movement.
- **Scene hierarchy support in file I/O** — TinyMesh format bumped to v4 with parent-child relationship serialization. Objects are saved depth-first so parents always precede children. GLTF export now builds a proper node tree preserving hierarchy with local transforms. GLTF import reads local transforms and populates `ParentName` on imported objects. Backward compatible: v1-v3 files load with all objects as roots.

### Performance
- **FlatShading.fx: Move normalize() out of pixel shader** — Normal is now normalized once in the vertex shader instead of per-pixel. Light direction normalize removed from PS since MeshRenderer already pre-normalizes it on the CPU. Saves ~2 rsqrt + 6 multiplies per pixel (~4M ops at 1080p).
- **EditorState: Conditional bone rendering** — BoneRenderer.Draw is now skipped in Object and Edit modes where bones aren't relevant. It only renders in ArmatureEdit, Pose, WeightPaint, and Animate modes, avoiding unnecessary GPU work when editing meshes.
- **MeshRenderer: Batch solid/wireframe draw passes** — Restructured `DrawScene` to draw all solid meshes first (one RasterizerState set), then all wireframes (one RasterizerState set), instead of switching rasterizer state per-object. Mirror previews are similarly batched into two additional passes. Reduces GPU state switches from 2×N (per object) to 4 total (solid, wire, mirror-solid, mirror-wire). Extracted `GetMirrorClipPlane` and `GetMirrorScale` helpers to eliminate duplicated mirror axis switch expressions.
