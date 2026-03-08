# Changelog

## [Unreleased]

### Performance
- **MeshRenderer: Batch solid/wireframe draw passes** — Restructured `DrawScene` to draw all solid meshes first (one RasterizerState set), then all wireframes (one RasterizerState set), instead of switching rasterizer state per-object. Mirror previews are similarly batched into two additional passes. Reduces GPU state switches from 2×N (per object) to 4 total (solid, wire, mirror-solid, mirror-wire). Extracted `GetMirrorClipPlane` and `GetMirrorScale` helpers to eliminate duplicated mirror axis switch expressions.
