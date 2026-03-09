# Changelog

## [Unreleased]

### Features
- **Scene hierarchy support in file I/O** — TinyMesh format bumped to v4 with parent-child relationship serialization. Objects are saved depth-first so parents always precede children. GLTF export now builds a proper node tree preserving hierarchy with local transforms. GLTF import reads local transforms and populates `ParentName` on imported objects. Backward compatible: v1-v3 files load with all objects as roots.

### Performance
- **FlatShading.fx: Move normalize() out of pixel shader** — Normal is now normalized once in the vertex shader instead of per-pixel. Light direction normalize removed from PS since MeshRenderer already pre-normalizes it on the CPU. Saves ~2 rsqrt + 6 multiplies per pixel (~4M ops at 1080p).
- **EditorState: Conditional bone rendering** — BoneRenderer.Draw is now skipped in Object and Edit modes where bones aren't relevant. It only renders in ArmatureEdit, Pose, WeightPaint, and Animate modes, avoiding unnecessary GPU work when editing meshes.
- **MeshRenderer: Batch solid/wireframe draw passes** — Restructured `DrawScene` to draw all solid meshes first (one RasterizerState set), then all wireframes (one RasterizerState set), instead of switching rasterizer state per-object. Mirror previews are similarly batched into two additional passes. Reduces GPU state switches from 2×N (per object) to 4 total (solid, wire, mirror-solid, mirror-wire). Extracted `GetMirrorClipPlane` and `GetMirrorScale` helpers to eliminate duplicated mirror axis switch expressions.
