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
| `GET` | `/status` | Returns full editor state as JSON |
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
# Set up: add cube, enter edit mode, select face
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_cube"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_edit"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_face"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"select_all"}'

# Switch to remote input to press E (extrude hotkey) and drag
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_begin"}'

# Press E to start extrude
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_key_press", "args":{"key":"E"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_key_release", "args":{"key":"E"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Drag mouse to extrude
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_mouse_move", "args":{"x":400, "y":300}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_mouse_move", "args":{"x":400, "y":200}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Confirm with left click
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_mouse_button_press", "args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_mouse_button_release", "args":{"button":"left"}}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_frame"}'

# Return to hardware input and verify
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_end"}'
curl -s -H "Authorization: Bearer $TOKEN" $URL/screenshot -o extruded.png
```

## Notes

- The server binds to `localhost` only — not externally accessible
- Port `9823` is hardcoded in `Game1.cs` (change in the `new DebugServer(GraphicsDevice, port)` call)
- Screenshots capture the full window including ImGui panels, not just the 3D viewport
- Commands execute on the next game frame after being received (typically <16ms latency)
- If the app isn't running, all endpoints will refuse connection
- All debug server code is `#if DEBUG` guarded and stripped from Release builds
