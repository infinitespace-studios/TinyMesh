# Changelog

## [Unreleased]

### Performance
- **EditorState: Conditional bone rendering** — BoneRenderer.Draw is now skipped in Object and Edit modes where bones aren't relevant. It only renders in ArmatureEdit, Pose, WeightPaint, and Animate modes, avoiding unnecessary GPU work when editing meshes.
- **MeshRenderer: Batch solid/wireframe draw passes** — Restructured `DrawScene` to draw all solid meshes first (one RasterizerState set), then all wireframes (one RasterizerState set), instead of switching rasterizer state per-object. Mirror previews are similarly batched into two additional passes. Reduces GPU state switches from 2×N (per object) to 4 total (solid, wire, mirror-solid, mirror-wire). Extracted `GetMirrorClipPlane` and `GetMirrorScale` helpers to eliminate duplicated mirror axis switch expressions.
