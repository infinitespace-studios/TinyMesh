---
name: debug-ui
description: Remote control the running TinyMesh editor via HTTP debug server. Use for taking screenshots, sending commands, checking editor status, and injecting keyboard/mouse input during development and debugging.
---

# Debug UI — Remote Control, Screenshots & Input Injection

## Overview

TinyMesh includes a built-in HTTP debug server (`DebugServer`) that allows external tools (including Copilot) to take screenshots, remotely control the editor, and inject keyboard/mouse input. It runs on **`http://localhost:9823/`** and starts automatically in DEBUG builds.

## Architecture

- **`Source/Debug/DebugServer.cs`** — HTTP listener with screenshot capture (render-to-texture) and a thread-safe command queue
- **`Source/Debug/RemoteCommandHandler.cs`** — Maps command strings to `EditorState` actions; executes on the game thread
- **`Source/Input/RemoteInputManager.cs`** — Injectable `InputManager` subclass for remote keyboard/mouse control
- **`Source/Game1.cs`** — Wires the server: `ProcessCommands()` in `Update()`, `BeginCapture()`/`EndCapture()` wrapping `Draw()`

Commands are enqueued from the HTTP listener thread and drained on the MonoGame game thread each frame, so all EditorState mutations are thread-safe. Everything is `#if DEBUG` guarded.

## Setup

The debug server starts automatically when the app runs in Debug mode. On startup it prints:

```
[DebugServer] Listening on http://localhost:9823/
[DebugServer] Auth token: <TOKEN>
```

**Get the auth token** from the app's stdout. All requests require the header:
```
Authorization: Bearer <TOKEN>
```

## Endpoints

| Method | Path | Description |
|--------|------|-------------|
| `GET` | `/screenshot` | Captures the full frame (3D viewport + ImGui UI) as PNG |
| `POST` | `/command` | Executes a command. JSON body: `{"command":"...", "args":{...}}` |
| `GET` | `/status` | Returns basic editor state as JSON |
| `GET` | `/status/full` | Returns comprehensive app state (vertices, faces, selection, undo stack) |
| `GET` | `/commands` | Lists all available commands with descriptions |

## Taking Screenshots

```bash
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:9823/screenshot -o screenshot.png
```

The response is a PNG image of the current frame (3D viewport + UI). The header `X-Screenshot-Number` contains an incrementing counter.

**Workflow tip:** Take a screenshot after each operation to verify visual results:
```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST http://localhost:9823/command \
  -d '{"command":"add_cube"}' | jq .
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:9823/screenshot -o after_cube.png
```

## Sending Commands

```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST http://localhost:9823/command \
  -d '{"command":"COMMAND_NAME", "args":{"key":"value"}}' | jq .
```

### Response Format

```json
{"success": true, "command": "add_cube", "message": "Added Cube", "data": {"objectName": "Cube"}}
```

On failure:
```json
{"success": false, "command": "extrude", "message": "No faces selected"}
```

## Available Commands

### Primitives
| Command | Description |
|---------|-------------|
| `add_cube` | Add a cube to the scene |
| `add_sphere` | Add a UV sphere |
| `add_cylinder` | Add a cylinder |
| `add_plane` | Add a plane |
| `add_cone` | Add a cone |
| `add_torus` | Add a torus |

### Mode Switching
| Command | Description |
|---------|-------------|
| `mode_object` | Switch to Object mode |
| `mode_edit` | Switch to Edit mode |
| `mode_vertex` | Switch to Vertex edit mode |
| `mode_edge` | Switch to Edge edit mode |
| `mode_face` | Switch to Face edit mode |

### Selection
| Command | Args | Description |
|---------|------|-------------|
| `select_all` | — | Select all elements (mode-dependent) |
| `deselect_all` | — | Deselect everything |
| `select_object` | `{"name":"Cube"}` | Select a scene object by name |
| `select_element` | `{"id":3}` | Select a vertex/edge/face by ID (respects current edit mode) |

The `select_element` command accepts an optional `"additive":"true"` arg to add to existing selection instead of replacing it.

### Tools
| Command | Description |
|---------|-------------|
| `tool_select` | Activate Select tool |
| `tool_move` | Activate Move tool (G) |
| `tool_rotate` | Activate Rotate tool (R) |
| `tool_scale` | Activate Scale tool (S) |

### Mesh Operations
| Command | Args | Description |
|---------|------|-------------|
| `extrude` | — | Extrude selected faces |
| `subdivide` | — | Subdivide selected faces |
| `delete_faces` | — | Delete selected faces |
| `flip_normals` | — | Flip normals on selected faces |
| `merge_vertices` | `{"mode":"center\|first\|last"}` | Merge selected vertices |
| `duplicate` | — | Duplicate selected faces |

### Undo/Redo
| Command | Description |
|---------|-------------|
| `undo` | Undo last action |
| `redo` | Redo last undone action |

### Camera
| Command | Args | Description |
|---------|------|-------------|
| `camera_orbit` | `{"yaw":degrees, "pitch":degrees}` | Orbit the camera |
| `camera_pan` | `{"x":float, "y":float}` | Pan the camera |
| `camera_zoom` | `{"delta":float}` | Zoom (positive = closer) |
| `camera_reset` | — | Reset to default position |
| `camera_front` | — | Front axis view |
| `camera_right` | — | Right axis view |
| `camera_top` | — | Top axis view |
| `camera_ortho` | — | Toggle orthographic projection |

### Scene
| Command | Args | Description |
|---------|------|-------------|
| `delete_object` | `{"name":"Cube"}` (optional) | Delete active or named object |
| `scene_clear` | — | Remove all objects |
| `toggle_wireframe` | — | Toggle wireframe rendering |

### Transform
| Command | Args | Description |
|---------|------|-------------|
| `set_position` | `{"name":"Cube", "x":0, "y":2, "z":0}` | Set object position (name optional, defaults to active; x/y/z optional, default to current) |
| `set_rotation` | `{"name":"Cube", "x":0, "y":45, "z":0}` | Set object rotation in degrees |
| `set_scale` | `{"name":"Cube", "x":2, "y":2, "z":2}` | Set object scale |

### Hierarchy
| Command | Args | Description |
|---------|------|-------------|
| `set_parent` | `{"child":"Cube", "parent":"Empty"}` | Set parent of an object (undoable) |
| `unparent` | `{"name":"Cube"}` (optional) | Remove parent from object (undoable) |
| `move_in_hierarchy` | `{"name":"Cube", "index":0}` | Reorder object among siblings |

## Checking Editor Status

```bash
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:9823/status | jq .
```

Returns:
```json
{
  "mode": "Object",
  "editMode": "Vertex",
  "activeTool": "Select",
  "activeObject": "Cube",
  "objectCount": 1,
  "objects": [
    {
      "name": "Cube",
      "isSelected": true,
      "isVisible": true,
      "vertices": 8,
      "faces": 6,
      "position": "0,0,0"
    }
  ],
  "camera": {
    "distance": 10,
    "yaw": 45,
    "pitch": 22.5,
    "target": "0,0,0",
    "isOrthographic": false
  },
  "selection": {
    "mode": "Vertex",
    "vertexCount": 0,
    "edgeCount": 0,
    "faceCount": 0
  },
  "undoCount": 0,
  "redoCount": 0
}
```

## Detailed Status for Integration Testing

Use `/status/full` for comprehensive app state including per-vertex/face details:

```bash
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:9823/status/full | jq .
```

### Query Parameters
| Parameter | Example | Description |
|-----------|---------|-------------|
| `object` | `?object=Cube` | Only include details for named object |
| `selection` | `?selection=true` | Only include selected elements with positions |

### Response Format
```json
{
  "mode": "Edit",
  "editMode": "Face",
  "activeTool": "Select",
  "displayMode": "Solid",
  "viewport": { "width": 1280, "height": 720 },
  "camera": {
    "distance": 10, "yaw": 45, "pitch": 22.5,
    "target": "0.0000,0.0000,0.0000",
    "position": "7.0711,3.5355,7.0711",
    "fov": 60, "nearClip": 0.1, "farClip": 1000,
    "isOrthographic": false
  },
  "scene": {
    "objectCount": 2,
    "objects": [
      {
        "name": "Cube",
        "isSelected": true, "isVisible": true, "isActive": true,
        "parent": null, "children": ["SmallCube"],
        "localPosition": "0.0000,0.0000,0.0000",
        "localRotation": "0.0000,0.0000,0.0000",
        "localScale": "1.0000,1.0000,1.0000",
        "worldPosition": "0.0000,0.0000,0.0000",
        "mesh": {
          "vertexCount": 8, "edgeCount": 12, "faceCount": 6,
          "vertices": [
            {"id": 0, "position": "-0.5000,-0.5000,-0.5000", "isSelected": false}
          ],
          "faces": [
            {"id": 0, "vertexCount": 4, "normal": "0.0000,1.0000,0.0000", "isSelected": true}
          ]
        },
        "mirror": { "enabled": false, "axis": "X" },
        "hasArmature": false
      }
    ]
  },
  "selection": {
    "mode": "Face",
    "selectedVertexIds": [], "selectedEdgeIds": [],
    "selectedFaceIds": [0, 2, 4],
    "selectedVertexPositions": [],
    "selectedFaceNormals": [{"id": 0, "normal": "0.0000,1.0000,0.0000"}]
  },
  "undo": { "count": 2, "descriptions": ["Extrude", "Subdivide"] },
  "redo": { "count": 0, "descriptions": [] },
  "tools": ["Select", "Move", "Rotate", "Scale", "Extrude", ...],
  "wireframeEnabled": false
}
```

**Notes:**
- Mesh vertex/face details are only included for the **active object** (to keep response size manageable)
- Non-active objects include only `vertexCount`, `edgeCount`, `faceCount`
- Selected element positions are useful for verifying spatial operations in integration tests

## Injecting Input (Remote Input Mode)

For operations that require interactive input (dragging, tool use, hotkeys), use the remote input system. This swaps the real keyboard/mouse with a programmable `RemoteInputManager`.

### Step 1: Enter remote input mode
```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_begin"}'
```
This disables hardware input and switches to remote-controlled input.

### Step 2: Inject inputs and advance frames

**Keyboard:**
```bash
# Press a key (use XNA Keys enum names)
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_press", "args":{"key":"E"}}'

# Advance a frame so the app processes the input
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_frame"}'

# Release the key
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_release", "args":{"key":"E"}}'

# Advance another frame
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_frame"}'
```

**Mouse:**
```bash
# Move mouse to position
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_move", "args":{"x":400, "y":300}}'

# Press left mouse button
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_button_press", "args":{"button":"left"}}'

# Advance frame
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_frame"}'

# Move mouse (simulates drag)
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_move", "args":{"x":450, "y":300}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_frame"}'

# Release
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_button_release", "args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_frame"}'
```

**Scroll wheel:**
```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_scroll", "args":{"value":120}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_frame"}'
```

**Release all keys:**
```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_release_all"}'
```

### Step 3: Exit remote input mode
```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_end"}'
```
This restores normal hardware input.

### Input Commands Reference

| Command | Args | Description |
|---------|------|-------------|
| `input_begin` | — | Switch to remote input mode |
| `input_end` | — | Restore hardware input |
| `input_key_press` | `{"key":"E"}` | Press a key (XNA `Keys` enum name) |
| `input_key_release` | `{"key":"E"}` | Release a key |
| `input_key_release_all` | — | Release all keys |
| `input_mouse_move` | `{"x":400, "y":300}` | Set mouse position (pixels) |
| `input_mouse_button_press` | `{"button":"left"}` | Press mouse button (left/right/middle) |
| `input_mouse_button_release` | `{"button":"left"}` | Release mouse button |
| `input_scroll` | `{"value":120}` | Set scroll wheel value |
| `input_frame` | `{"elapsed":0.016}` | Advance one frame (default 1/60s) |

### Common Key Names

`A`–`Z`, `D0`–`D9`, `Space`, `Enter`, `Escape`, `Tab`, `Back`, `Delete`, `LeftShift`, `RightShift`, `LeftControl`, `RightControl`, `LeftAlt`, `RightAlt`, `Up`, `Down`, `Left`, `Right`, `F1`–`F12`, `G` (move), `R` (rotate), `S` (scale), `E` (extrude), `X`/`Y`/`Z` (axis constraint)

### Important Notes

- **Always call `input_frame` after changing input state.** The app only processes input on frame boundaries.
- **Key presses persist until released.** If you press `E`, it stays pressed until you call `input_key_release` with `E` or `input_key_release_all`.
- **Mouse position is absolute** (screen pixels). Mouse delta is computed automatically between frames.
- **Double-tap detection** works — press a key, release it, then press again within 300ms (use `input_frame` with `{"elapsed":0.1}` between taps).
- **Commands still work** during remote input mode. You can mix `input_*` commands with regular commands like `add_cube` or `screenshot`.
- **CRITICAL: Establish mouse position BEFORE activating tools.** When entering remote input mode, the mouse starts at (0,0). If you press G (move) or E (extrude) without first setting the mouse position and advancing a frame, the first `input_mouse_move` creates a huge delta from (0,0) that the tool consumes. Always do:
  ```bash
  input_begin → input_mouse_move to starting position → input_frame → input_frame → THEN activate tool
  ```
- **Mouse clicks do NOT select faces/vertices.** Remote input only affects the game's `InputManager`, but ImGui reads mouse state directly from the OS. The `IsMouseOverUI()` guard blocks face/vertex selection clicks since ImGui always reports `WantCaptureMouse=true` during remote input. Use `select_element` or `select_all` commands instead.
- **Use commands for selection, input injection for tools.** The recommended pattern is: use commands (`select_element`, `select_all`, `mode_face`) to set up selection, then use input injection only for interactive tool operations (move/extrude/rotate drag).

## Common Workflows

### Add a primitive and position the camera to view it
```bash
TOKEN="<paste from stdout>"
URL="http://localhost:9823"

curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_sphere"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"camera_front"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"camera_zoom","args":{"delta":3}}'
curl -s -H "Authorization: Bearer $TOKEN" $URL/screenshot -o sphere_front.png
```

### Enter edit mode, select all faces, subdivide, screenshot
```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"select_object","args":{"name":"Cube"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_edit"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_face"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"select_all"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"subdivide"}'
curl -s -H "Authorization: Bearer $TOKEN" $URL/screenshot -o subdivided.png
```

### Extrude a face using input injection
```bash
# Set up: add cube, enter edit mode, select a single face by ID
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_cube"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_edit"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_face"}'

# Find the right face: use /status/full to see face normals and pick by ID
# Default cube face normals: 0=(-Z), 1=(+Z), 2=(-X), 3=(+X), 4=(-Y), 5=(+Y)
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"select_element", "args":{"id":3}}'

# Switch to remote input — establish mouse position FIRST
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_begin"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_move", "args":{"x":400, "y":300}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Press E to start extrude
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_press", "args":{"key":"E"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_release", "args":{"key":"E"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Press X to constrain extrude to X axis
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_press", "args":{"key":"X"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_release", "args":{"key":"X"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Drag mouse to extrude — check /status/full to measure displacement and adjust
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_move", "args":{"x":500, "y":300}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Confirm with left click
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_button_press", "args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_button_release", "args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Return to hardware input and verify
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_end"}'
curl -s -H "Authorization: Bearer $TOKEN" $URL/screenshot -o extruded.png
```

### Move an object up using input injection
```bash
# Select the object first
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"select_object","args":{"name":"Cube"}}'

# Enter remote input and establish mouse position
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_begin"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_move","args":{"x":400,"y":400}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# G to grab/move
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_press","args":{"key":"G"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_release","args":{"key":"G"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Y to constrain to vertical axis
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_press","args":{"key":"Y"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_key_release","args":{"key":"Y"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Drag mouse upward (screen Y decreases = up in world Y)
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_move","args":{"x":400,"y":290}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Confirm with left click
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_button_press","args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"input_mouse_button_release","args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Exit remote input
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_end"}'
```

### Move an object directly (no mouse input needed)
```bash
# set_position is simpler when you know the exact coordinates
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"set_position","args":{"name":"Cube","y":2}}'
```

### Build a parent-child hierarchy and verify
```bash
# Add two objects
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_cube"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_sphere"}'

# Parent the sphere under the cube
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"set_parent", "args":{"child":"Sphere", "parent":"Cube"}}'

# Verify hierarchy in status
curl -s -H "Authorization: Bearer $TOKEN" $URL/status/full | jq '.scene.objects[] | {name, parent, children}'

# Unparent
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command \
  -d '{"command":"unparent", "args":{"name":"Sphere"}}'
```

### Integration test pattern: verify mesh operations
```bash
# Add cube, enter face edit mode, select all, subdivide
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_cube"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_edit"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_face"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"select_all"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"subdivide"}'

# Check face count increased (6 → 24)
curl -s -H "Authorization: Bearer $TOKEN" $URL/status/full?object=Cube | jq '.scene.objects[0].mesh.faceCount'
# Expected: 24

# Undo and verify restored
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"undo"}'
curl -s -H "Authorization: Bearer $TOKEN" $URL/status/full?object=Cube | jq '.scene.objects[0].mesh.faceCount'
# Expected: 6
```

## Launching the App and Getting the Token

To use the debug server, launch the app in Debug mode and capture the auth token from stdout:

```bash
# Launch (async so you can continue sending commands)
cd /path/to/TinyMesh
dotnet run --project Source/TinyMesh.csproj 2>&1 &

# The token appears in output like:
# [DebugServer] Auth token: 2d126eb14a104341a6ff9ddb4c4888c7

# Set up shell variables for convenience
TOKEN="<paste token here>"
URL="http://localhost:9823"
H="Authorization: Bearer $TOKEN"
cmd() { curl -s -H "$H" -X POST $URL/command -d "$1"; }
```

## Default Cube Face IDs

The default cube's faces have predictable normals:

| Face ID | Normal | Direction |
|---------|--------|-----------|
| 0 | (0,0,-1) | Back (-Z) |
| 1 | (0,0,1) | Front (+Z) |
| 2 | (-1,0,0) | Left (-X) |
| 3 | (1,0,0) | Right (+X) |
| 4 | (0,-1,0) | Bottom (-Y) |
| 5 | (0,1,0) | Top (+Y) |

Use `/status/full` to verify: `curl -s -H "$H" $URL/status/full?object=Cube | jq '.scene.objects[0].mesh.faces'`

## Known Limitations

- **Mouse clicks cannot select faces/vertices in remote input mode.** ImGui reads OS mouse state directly (not from RemoteInputManager), so `WantCaptureMouse` stays true and blocks raycasted selection. Use `select_element`, `select_all`, or `select_object` commands instead.
- **Mouse drag distances are non-linear.** The tool sensitivity is `0.002 * camera.Distance` and movement is projected through camera-relative vectors. Use `/status/full` to check vertex positions during drag and adjust incrementally rather than trying to calculate exact pixel distances.
- **Viewport size is (0,0) in headless/test mode.** The `ViewportPanel.ViewportSize` only has real values when the app window is open and rendering.
- **Extrude all faces of a cube has no visible effect.** When all faces are selected, every edge is shared, so there are no boundary edges to create side walls. Select individual faces for meaningful extrusion.
- **Mesh operations go through CommandStack.** All mesh operations (extrude, subdivide, delete, flip normals, merge, duplicate) pushed through the debug server are undoable via the `undo` command.

## Notes

- The server binds to `localhost` only — not externally accessible
- Port `9823` is hardcoded in `Game1.cs` (change in the `new DebugServer(GraphicsDevice, port)` call)
- Screenshots capture the full window including ImGui panels, not just the 3D viewport
- Commands execute on the next game frame after being received (typically <16ms latency)
- If the app isn't running, all endpoints will refuse connection
- All debug server code is `#if DEBUG` guarded and stripped from Release builds
