# Changelog

All notable changes to TinyMesh will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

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
