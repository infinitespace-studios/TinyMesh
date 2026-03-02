# Debug UI — Remote Control & Screenshot Skill

## Overview

TinyMesh includes a built-in HTTP debug server (`DebugServer`) that allows external tools (including Copilot) to take screenshots and remotely control the editor. It runs on **`http://localhost:9823/`** and starts automatically with the app.

## Architecture

- **`Source/Debug/DebugServer.cs`** — HTTP listener with screenshot capture (render-to-texture) and a thread-safe command queue
- **`Source/Debug/RemoteCommandHandler.cs`** — Maps command strings to `EditorState` actions; executes on the game thread
- **`Source/Game1.cs`** — Wires the server: `ProcessCommands()` in `Update()`, `BeginCapture()`/`EndCapture()` wrapping `Draw()`

Commands are enqueued from the HTTP listener thread and drained on the MonoGame game thread each frame, so all EditorState mutations are thread-safe.

## Endpoints

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/screenshot` | `GET` | Captures the full frame (3D viewport + ImGui UI) as PNG |
| `/command` | `POST` | Executes a command. JSON body: `{"command":"...", "args":{...}}` |
| `/status` | `GET` | Returns full editor state as JSON |
| `/commands` | `GET` | Lists all available commands with descriptions |

## Taking Screenshots

```bash
# Save a screenshot to a file
curl http://localhost:9823/screenshot -o screenshot.png

# The response includes an X-Screenshot-Number header that increments
curl -I http://localhost:9823/screenshot
# X-Screenshot-Number: 1
```

The entire frame is rendered to a `RenderTarget2D`, saved via `Texture2D.SaveAsPng()`, then blitted back to the backbuffer so the user still sees the frame normally.

## Sending Commands

```bash
# Basic command (no args)
curl -X POST http://localhost:9823/command \
  -H "Content-Type: application/json" \
  -d '{"command":"add_cube"}'

# Command with args
curl -X POST http://localhost:9823/command \
  -H "Content-Type: application/json" \
  -d '{"command":"camera_orbit", "args":{"yaw":45, "pitch":-15}}'
```

### Response Format

```json
{
  "Success": true,
  "Command": "add_cube",
  "Message": "Added Cube",
  "Data": { "objectName": "Cube", "objectCount": 2 }
}
```

On failure:
```json
{
  "Success": false,
  "Command": "extrude",
  "Message": "No faces selected"
}
```

## Available Commands (35)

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
curl http://localhost:9823/status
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

## Common Workflows

### Add a primitive and position the camera to view it
```bash
curl -X POST localhost:9823/command -d '{"command":"add_sphere"}'
curl -X POST localhost:9823/command -d '{"command":"camera_front"}'
curl -X POST localhost:9823/command -d '{"command":"camera_zoom","args":{"delta":3}}'
curl localhost:9823/screenshot -o sphere_front.png
```

### Enter edit mode, select all faces, subdivide, screenshot
```bash
curl -X POST localhost:9823/command -d '{"command":"select_object","args":{"name":"Cube"}}'
curl -X POST localhost:9823/command -d '{"command":"mode_edit"}'
curl -X POST localhost:9823/command -d '{"command":"mode_face"}'
curl -X POST localhost:9823/command -d '{"command":"select_all"}'
curl -X POST localhost:9823/command -d '{"command":"subdivide"}'
curl localhost:9823/screenshot -o subdivided.png
```

### Undo/redo cycle
```bash
curl -X POST localhost:9823/command -d '{"command":"undo"}'
curl -X POST localhost:9823/command -d '{"command":"redo"}'
```

## Notes

- The server binds to `localhost` only — not externally accessible
- Port `9823` is hardcoded in `Game1.cs` (change in the `new DebugServer(GraphicsDevice, port)` call)
- Screenshots capture the full window including ImGui panels, not just the 3D viewport
- Commands execute on the next game frame after being received (typically <16ms latency)
- If the app isn't running, all endpoints will refuse connection
