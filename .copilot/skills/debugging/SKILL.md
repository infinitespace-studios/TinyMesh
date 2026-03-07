# Skill: TinyMesh Debug Server

Use the debug server to interact with the running TinyMesh editor — capture screenshots, execute commands, and inject keyboard/mouse input. Only available in DEBUG builds.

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

| Method | Path | Purpose |
|--------|------|---------|
| GET | `/screenshot` | Capture current frame as PNG |
| POST | `/command` | Execute a command |
| GET | `/status` | Get editor state as JSON |
| GET | `/commands` | List all available commands |

## Grabbing Screenshots

```bash
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:9823/screenshot -o screenshot.png
```

The response is a PNG image of the current frame (3D viewport + UI). The header `X-Screenshot-Number` contains an incrementing counter.

**Workflow tip:** Take a screenshot after each operation to verify visual results:
```bash
# Do something, then screenshot
curl -s -H "Authorization: Bearer $TOKEN" -X POST http://localhost:9823/command \
  -d '{"command":"add_cube"}' | jq .
curl -s -H "Authorization: Bearer $TOKEN" http://localhost:9823/screenshot -o after_cube.png
```

## Sending Commands

```bash
curl -s -H "Authorization: Bearer $TOKEN" -X POST http://localhost:9823/command \
  -d '{"command":"COMMAND_NAME", "args":{"key":"value"}}' | jq .
```

Response format:
```json
{"success": true, "command": "add_cube", "message": "Added Cube", "data": {"objectName": "Cube"}}
```

### Available Commands

**Primitives:** `add_cube`, `add_sphere`, `add_cylinder`, `add_plane`, `add_cone`, `add_torus`

**Mode switching:** `mode_object`, `mode_edit`, `mode_vertex`, `mode_edge`, `mode_face`

**Selection:** `select_all`, `deselect_all`, `select_object` (args: `{"name":"Cube"}`)

**Tools:** `tool_select`, `tool_move`, `tool_rotate`, `tool_scale`

**Mesh operations:** `extrude`, `subdivide`, `delete_faces`, `flip_normals`, `merge_vertices` (args: `{"mode":"center|first|last"}`), `duplicate`

**Undo/Redo:** `undo`, `redo`

**Camera:** `camera_orbit` (args: `{"yaw":45, "pitch":10}`), `camera_pan` (args: `{"x":1, "y":0}`), `camera_zoom` (args: `{"delta":-2}`), `camera_reset`, `camera_front`, `camera_right`, `camera_top`, `camera_ortho`

**Scene:** `delete_object` (args: `{"name":"Cube"}`), `scene_clear`

**View:** `toggle_wireframe`

### Example: Create a cube and switch to edit mode

```bash
TOKEN="<paste from stdout>"
URL="http://localhost:9823"

curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"add_cube"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_edit"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"mode_face"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"select_all"}'
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"subdivide"}'
curl -s -H "Authorization: Bearer $TOKEN" $URL/screenshot -o result.png
```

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
  "objects": [{"name": "Cube", "vertices": 8, "faces": 6, "position": "0,0,0"}],
  "camera": {"distance": 10, "yaw": 45, "pitch": 22.5},
  "selection": {"mode": "Vertex", "vertexCount": 0, "edgeCount": 0, "faceCount": 0},
  "undoCount": 0,
  "redoCount": 0
}
```

## Injecting Input (Remote Input Mode)

For operations that require interactive input (dragging, tool use, hotkeys), use the remote input system. This swaps the real keyboard/mouse with a programmable one.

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

### Example: Extrude a face using input injection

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

# Return to hardware input
curl -s -H "Authorization: Bearer $TOKEN" -X POST $URL/command -d '{"command":"input_end"}'

# Verify with screenshot
curl -s -H "Authorization: Bearer $TOKEN" $URL/screenshot -o extruded.png
```
