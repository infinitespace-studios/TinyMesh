using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Texturing;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.UI.Panels;

namespace TinyMesh.Debug;

public class CommandResult
{
    public bool Success { get; set; }
    public string Command { get; set; }
    public string Message { get; set; }
    public object Data { get; set; }
}

/// <summary>
/// Maps remote command strings to EditorState actions.
/// All commands execute on the game thread via DebugServer.ProcessCommands().
/// </summary>
public static class RemoteCommandHandler
{
    public static CommandResult Execute(EditorState state, string command, Dictionary<string, JsonElement> args)
    {
        try
        {
            return command switch
            {
                // --- Primitives ---
                "add_cube"     => AddPrimitive(state, "Cube", PrimitiveFactory.CreateCube()),
                "add_sphere"   => AddPrimitive(state, "Sphere", PrimitiveFactory.CreateUVSphere()),
                "add_cylinder" => AddPrimitive(state, "Cylinder", PrimitiveFactory.CreateCylinder()),
                "add_plane"    => AddPrimitive(state, "Plane", PrimitiveFactory.CreatePlane()),
                "add_cone"     => AddPrimitive(state, "Cone", PrimitiveFactory.CreateCone()),
                "add_torus"    => AddPrimitive(state, "Torus", PrimitiveFactory.CreateTorus()),

                // --- Mode switching ---
                "mode_object"  => SetMode(state, EditorMode.Object),
                "mode_edit"    => SetMode(state, EditorMode.Edit),
                "mode_vertex"  => SetEditMode(state, EditMode.Vertex),
                "mode_edge"    => SetEditMode(state, EditMode.Edge),
                "mode_face"    => SetEditMode(state, EditMode.Face),

                // --- Selection ---
                "select_all"    => SelectAll(state),
                "deselect_all"  => DeselectAll(state),
                "select_object" => SelectObject(state, args),
                "select_element" => SelectElement(state, args),

                // --- Tools ---
                "tool_select"  => ActivateTool(state, "Select"),
                "tool_move"    => ActivateTool(state, "Move"),
                "tool_rotate"  => ActivateTool(state, "Rotate"),
                "tool_scale"   => ActivateTool(state, "Scale"),

                // --- Mesh operations ---
                "extrude"      => MeshOp_Extrude(state),
                "subdivide"    => MeshOp_Subdivide(state),
                "delete_faces" => MeshOp_DeleteFaces(state),
                "flip_normals" => MeshOp_FlipNormals(state),
                "merge_vertices" => MeshOp_Merge(state, args),
                "duplicate"    => MeshOp_Duplicate(state),
                "uv_unwrap"    => MeshOp_UVUnwrap(state, args),

                // --- Undo/Redo ---
                "undo"         => DoUndo(state),
                "redo"         => DoRedo(state),

                // --- Camera ---
                "camera_orbit"  => CameraOrbit(state, args),
                "camera_pan"    => CameraPan(state, args),
                "camera_zoom"   => CameraZoom(state, args),
                "camera_reset"  => CameraReset(state),
                "camera_front"  => CameraView(state, AxisView.Front),
                "camera_right"  => CameraView(state, AxisView.Right),
                "camera_top"    => CameraView(state, AxisView.Top),
                "camera_ortho"  => CameraOrthoToggle(state),

                // --- Scene ---
                "delete_object" => DeleteObject(state, args),
                "scene_clear"   => SceneClear(state),

                // --- Transform ---
                "set_position" => SetPosition(state, args),
                "set_rotation" => SetRotation(state, args),
                "set_scale"    => SetScale(state, args),

                // --- Wireframe ---
                "toggle_wireframe" => ToggleWireframe(state),

                // --- Weights ---
                "auto_weights" => AutoWeightsCmd(state, args),

                // --- Hierarchy ---
                "set_parent"        => SetParentCmd(state, args),
                "unparent"          => UnparentCmd(state, args),
                "move_in_hierarchy" => MoveInHierarchyCmd(state, args),

#if DEBUG
                // --- Remote Input ---
                "input_begin"              => InputBegin(state),
                "input_end"                => InputEnd(state),
                "input_key_press"          => InputKeyPress(state, args),
                "input_key_release"        => InputKeyRelease(state, args),
                "input_key_release_all"    => InputKeyReleaseAll(state),
                "input_mouse_move"         => InputMouseMove(state, args),
                "input_mouse_button_press" => InputMouseButtonPress(state, args),
                "input_mouse_button_release" => InputMouseButtonRelease(state, args),
                "input_scroll"             => InputScroll(state, args),
                "input_frame"              => InputFrame(state, args),
#endif

                _ => new CommandResult { Success = false, Command = command, Message = $"Unknown command: {command}" }
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Debug server error: {ex}");
            return new CommandResult { Success = false, Command = command, Message = "Internal error" };
        }
    }

    #region Primitives

    private static CommandResult AddPrimitive(EditorState state, string name, HalfEdgeMesh mesh)
    {
        var obj = state.Scene.AddObject(name, mesh);
        state.Scene.SelectObject(obj);
        return Ok("add_" + name.ToLower(), $"Added {name}", new { objectName = obj.Name, objectCount = state.Scene.ObjectCount });
    }

    #endregion

    #region Mode switching

    private static CommandResult SetMode(EditorState state, EditorMode mode)
    {
        state.CurrentMode = mode;
        if (mode == EditorMode.Object) state.SelectionManager.DeselectAll();
        return Ok("mode_" + mode.ToString().ToLower(), $"Switched to {mode} mode");
    }

    private static CommandResult SetEditMode(EditorState state, EditMode mode)
    {
        state.CurrentMode = EditorMode.Edit;
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh != null)
            state.SelectionManager.ConvertSelection((SelectionMode)(int)mode, mesh);
        state.CurrentEditMode = mode;
        return Ok("mode_" + mode.ToString().ToLower(), $"Switched to {mode} edit mode");
    }

    #endregion

    #region Selection

    private static CommandResult SelectAll(EditorState state)
    {
        if (state.CurrentMode == EditorMode.Edit)
        {
            var mesh = state.Scene.ActiveObject?.Mesh;
            if (mesh != null) state.SelectionManager.SelectAll(mesh);
        }
        else
        {
            foreach (var obj in state.Scene.Objects)
                obj.IsSelected = true;
        }
        return Ok("select_all", "Selected all");
    }

    private static CommandResult DeselectAll(EditorState state)
    {
        if (state.CurrentMode == EditorMode.Edit)
            state.SelectionManager.DeselectAll();
        else
            state.Scene.DeselectAll();
        return Ok("deselect_all", "Deselected all");
    }

    private static CommandResult SelectObject(EditorState state, Dictionary<string, JsonElement> args)
    {
        var name = GetStringArg(args, "name");
        if (name == null)
            return Fail("select_object", "Missing 'name' arg");

        var obj = state.Scene.Objects.FirstOrDefault(o =>
            o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (obj == null)
            return Fail("select_object", $"Object '{name}' not found");

        state.Scene.SelectObject(obj);
        return Ok("select_object", $"Selected '{obj.Name}'");
    }

    private static CommandResult SelectElement(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (state.CurrentMode != EditorMode.Edit)
            return Fail("select_element", "Must be in Edit mode");
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null)
            return Fail("select_element", "No active mesh");

        int id = (int)GetFloatArg(args, "id", -1f);
        if (id < 0) return Fail("select_element", "Missing 'id' arg");

        bool additive = GetStringArg(args, "additive") == "true";
        if (!additive)
            state.SelectionManager.DeselectAll();

        state.SelectionManager.Select(id);
        return Ok("select_element", $"Selected element {id}",
            new { id, mode = state.CurrentEditMode.ToString() });
    }

    #endregion

    #region Tools

    private static CommandResult ActivateTool(EditorState state, string toolName)
    {
        var tool = state.Tools.FirstOrDefault(t =>
            t.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));
        if (tool != null) state.ActivateTool(tool);
        return Ok("tool_" + toolName.ToLower(), $"Activated {toolName} tool");
    }

    #endregion

    #region Mesh operations

    private static CommandResult MeshOp_Extrude(EditorState state)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("extrude", "No active mesh");
        var faces = state.SelectionManager.GetSelectedFaces(mesh).ToList();
        if (faces.Count == 0) return Fail("extrude", "No faces selected");
        var cmd = new ExtrudeCommand(mesh, faces);
        state.CommandStack.Execute(cmd);
        MarkDirty(state);
        return Ok("extrude", $"Extruded {faces.Count} face(s)", new { newFaceCount = mesh.Faces.Count });
    }

    private static CommandResult MeshOp_Subdivide(EditorState state)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("subdivide", "No active mesh");
        var faces = state.SelectionManager.GetSelectedFaces(mesh).ToList();
        if (faces.Count == 0) return Fail("subdivide", "No faces selected");
        var cmd = new SubdivideCommand(mesh, faces);
        state.CommandStack.Execute(cmd);
        MarkDirty(state);
        return Ok("subdivide", $"Subdivided {faces.Count} face(s)", new { newFaceCount = mesh.Faces.Count });
    }

    private static CommandResult MeshOp_DeleteFaces(EditorState state)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("delete_faces", "No active mesh");
        var faces = state.SelectionManager.GetSelectedFaces(mesh).ToList();
        if (faces.Count == 0) return Fail("delete_faces", "No faces selected");
        var cmd = new DeleteCommand(mesh, faces);
        state.CommandStack.Execute(cmd);
        state.SelectionManager.DeselectAll();
        MarkDirty(state);
        return Ok("delete_faces", $"Deleted {faces.Count} face(s)");
    }

    private static CommandResult MeshOp_FlipNormals(EditorState state)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("flip_normals", "No active mesh");
        var faces = state.SelectionManager.GetSelectedFaces(mesh).ToList();
        if (faces.Count == 0) return Fail("flip_normals", "No faces selected");
        var cmd = new FlipNormalsCommand(mesh, faces);
        state.CommandStack.Execute(cmd);
        MarkDirty(state);
        return Ok("flip_normals", $"Flipped normals on {faces.Count} face(s)");
    }

    private static CommandResult MeshOp_Merge(EditorState state, Dictionary<string, JsonElement> args)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("merge_vertices", "No active mesh");
        var verts = state.SelectionManager.GetSelectedVertices(mesh).ToList();
        if (verts.Count < 2) return Fail("merge_vertices", "Need at least 2 vertices selected");

        var modeStr = GetStringArg(args, "mode") ?? "center";
        var mode = modeStr.ToLower() switch
        {
            "first" => MergeMode.AtFirst,
            "last" => MergeMode.AtLast,
            _ => MergeMode.AtCenter
        };
        var cmd = new MergeCommand(mesh, verts, mode);
        state.CommandStack.Execute(cmd);
        MarkDirty(state);
        return Ok("merge_vertices", $"Merged {verts.Count} vertices ({mode})");
    }

    private static CommandResult MeshOp_Duplicate(EditorState state)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("duplicate", "No active mesh");
        var faces = state.SelectionManager.GetSelectedFaces(mesh).ToList();
        if (faces.Count == 0) return Fail("duplicate", "No faces selected");
        var cmd = new DuplicateCommand(mesh, faces);
        state.CommandStack.Execute(cmd);
        MarkDirty(state);
        return Ok("duplicate", $"Duplicated {faces.Count} face(s)", new { newFaceCount = mesh.Faces.Count });
    }

    private static CommandResult MeshOp_UVUnwrap(EditorState state, Dictionary<string, JsonElement> args)
    {
        var mesh = state.Scene.ActiveObject?.Mesh;
        if (mesh == null) return Fail("uv_unwrap", "No active mesh");

        var method = GetStringArg(args, "method") ?? "box";
        var axisStr = GetStringArg(args, "axis") ?? "y";
        var axis = axisStr.ToLower() switch
        {
            "x" => ProjectionAxis.X,
            "z" => ProjectionAxis.Z,
            _ => ProjectionAxis.Y
        };

        var faces = state.CurrentMode == EditorMode.Edit
            ? state.SelectionManager.GetSelectedFaces(mesh).ToList()
            : new List<Face>();
        if (faces.Count == 0)
            faces = mesh.Faces.ToList();

        var cmd = new UVUnwrapCommand(mesh, faces, method, axis);
        state.CommandStack.Execute(cmd);
        MarkDirty(state);
        return Ok("uv_unwrap", $"UV unwrap ({method}) applied to {faces.Count} face(s)");
    }

    private static void MarkDirty(EditorState state)
    {
        if (state.Scene.ActiveObject != null)
            state.MeshRenderer.MarkDirty(state.Scene.ActiveObject);
    }

    #endregion

    #region Undo/Redo

    private static CommandResult DoUndo(EditorState state)
    {
        if (!state.CommandStack.CanUndo) return Fail("undo", "Nothing to undo");
        state.CommandStack.Undo();
        return Ok("undo", "Undone");
    }

    private static CommandResult DoRedo(EditorState state)
    {
        if (!state.CommandStack.CanRedo) return Fail("redo", "Nothing to redo");
        state.CommandStack.Redo();
        return Ok("redo", "Redone");
    }

    #endregion

    #region Camera

    private static CommandResult CameraOrbit(EditorState state, Dictionary<string, JsonElement> args)
    {
        float yaw = GetFloatArg(args, "yaw", 0f);
        float pitch = GetFloatArg(args, "pitch", 0f);
        state.Camera.Orbit(MathHelper.ToRadians(yaw), MathHelper.ToRadians(pitch));
        return Ok("camera_orbit", $"Orbited yaw={yaw}° pitch={pitch}°");
    }

    private static CommandResult CameraPan(EditorState state, Dictionary<string, JsonElement> args)
    {
        float x = GetFloatArg(args, "x", 0f);
        float y = GetFloatArg(args, "y", 0f);
        state.Camera.Pan(x, y);
        return Ok("camera_pan", $"Panned x={x} y={y}");
    }

    private static CommandResult CameraZoom(EditorState state, Dictionary<string, JsonElement> args)
    {
        float delta = GetFloatArg(args, "delta", 1f);
        state.Camera.Zoom(delta);
        return Ok("camera_zoom", $"Zoomed delta={delta}");
    }

    private static CommandResult CameraReset(EditorState state)
    {
        state.Camera.Target = Vector3.Zero;
        state.Camera.Distance = 10f;
        state.Camera.Yaw = MathHelper.PiOver4;
        state.Camera.Pitch = MathHelper.PiOver4 * 0.5f;
        state.Camera.UpdateMatrices();
        return Ok("camera_reset", "Camera reset to default");
    }

    private static CommandResult CameraView(EditorState state, AxisView view)
    {
        state.Camera.SetAxisView(view);
        return Ok("camera_" + view.ToString().ToLower(), $"Camera set to {view} view");
    }

    private static CommandResult CameraOrthoToggle(EditorState state)
    {
        state.Camera.ToggleOrthographic();
        return Ok("camera_ortho", $"Orthographic: {state.Camera.IsOrthographic}");
    }

    #endregion

    #region Scene

    private static CommandResult DeleteObject(EditorState state, Dictionary<string, JsonElement> args)
    {
        var name = GetStringArg(args, "name");
        SceneObject obj;
        if (name != null)
            obj = state.Scene.Objects.FirstOrDefault(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        else
            obj = state.Scene.ActiveObject;

        if (obj == null) return Fail("delete_object", "No object found");
        state.Scene.RemoveObject(obj);
        return Ok("delete_object", $"Deleted '{obj.Name}'");
    }

    private static CommandResult SceneClear(EditorState state)
    {
        var count = state.Scene.Objects.Count;
        state.Scene.Objects.Clear();
        state.Scene.DeselectAll();
        return Ok("scene_clear", $"Cleared {count} object(s)");
    }

    private static CommandResult ToggleWireframe(EditorState state)
    {
        state.MeshRenderer.EnableWireframe = !state.MeshRenderer.EnableWireframe;
        return Ok("toggle_wireframe", $"Wireframe: {state.MeshRenderer.EnableWireframe}");
    }

    #endregion

    #region Weights

    private static CommandResult AutoWeightsCmd(EditorState state, Dictionary<string, JsonElement> args)
    {
        var obj = state.Scene.ActiveObject;
        if (obj == null) return Fail("auto_weights", "No active object");
        if (obj.Mesh == null) return Fail("auto_weights", "Active object has no mesh");
        if (obj.Armature == null) return Fail("auto_weights", "Active object has no armature");

        float falloff = GetFloatArg(args, "falloff", 2.0f);
        AutoWeights.Generate(obj.Mesh, obj.Armature, null, falloff);
        state.MeshRenderer.MarkDirty(obj);

        int vertCount = obj.Mesh.VertexWeights.Count;
        return Ok("auto_weights", $"Generated weights for {vertCount} vertices", new { vertices = vertCount });
    }

    #endregion

    #region Transform

    private static SceneObject ResolveObject(EditorState state, Dictionary<string, JsonElement> args, string cmdName)
    {
        var name = GetStringArg(args, "name");
        if (name != null)
            return state.Scene.Objects.FirstOrDefault(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        return state.Scene.ActiveObject;
    }

    private static CommandResult SetPosition(EditorState state, Dictionary<string, JsonElement> args)
    {
        var obj = ResolveObject(state, args, "set_position");
        if (obj == null) return Fail("set_position", "No object found");
        float x = GetFloatArg(args, "x", obj.Position.X);
        float y = GetFloatArg(args, "y", obj.Position.Y);
        float z = GetFloatArg(args, "z", obj.Position.Z);
        obj.Position = new Vector3(x, y, z);
        obj.UpdateTransformFromComponents();
        MarkDirty(state);
        return Ok("set_position", $"Position set to ({x:F2},{y:F2},{z:F2})",
            new { x, y, z });
    }

    private static CommandResult SetRotation(EditorState state, Dictionary<string, JsonElement> args)
    {
        var obj = ResolveObject(state, args, "set_rotation");
        if (obj == null) return Fail("set_rotation", "No object found");
        float x = GetFloatArg(args, "x", obj.Rotation.X);
        float y = GetFloatArg(args, "y", obj.Rotation.Y);
        float z = GetFloatArg(args, "z", obj.Rotation.Z);
        obj.Rotation = new Vector3(x, y, z);
        obj.UpdateTransformFromComponents();
        MarkDirty(state);
        return Ok("set_rotation", $"Rotation set to ({x:F2},{y:F2},{z:F2})",
            new { x, y, z });
    }

    private static CommandResult SetScale(EditorState state, Dictionary<string, JsonElement> args)
    {
        var obj = ResolveObject(state, args, "set_scale");
        if (obj == null) return Fail("set_scale", "No object found");
        float x = GetFloatArg(args, "x", obj.Scale.X);
        float y = GetFloatArg(args, "y", obj.Scale.Y);
        float z = GetFloatArg(args, "z", obj.Scale.Z);
        obj.Scale = new Vector3(x, y, z);
        obj.UpdateTransformFromComponents();
        MarkDirty(state);
        return Ok("set_scale", $"Scale set to ({x:F2},{y:F2},{z:F2})",
            new { x, y, z });
    }

    #endregion

    #region Hierarchy

    private static CommandResult SetParentCmd(EditorState state, Dictionary<string, JsonElement> args)
    {
        var childName = GetStringArg(args, "child");
        var parentName = GetStringArg(args, "parent");
        if (childName == null)
            return Fail("set_parent", "Missing 'child' arg");
        if (parentName == null)
            return Fail("set_parent", "Missing 'parent' arg");

        var child = state.Scene.Objects.FirstOrDefault(o =>
            o.Name.Equals(childName, StringComparison.OrdinalIgnoreCase));
        if (child == null)
            return Fail("set_parent", $"Child '{childName}' not found");

        var parent = state.Scene.Objects.FirstOrDefault(o =>
            o.Name.Equals(parentName, StringComparison.OrdinalIgnoreCase));
        if (parent == null)
            return Fail("set_parent", $"Parent '{parentName}' not found");

        var cmd = new Core.Commands.SetParentCommand(state.Scene, child, parent);
        state.CommandStack.Execute(cmd);
        return Ok("set_parent", $"Set parent of '{child.Name}' to '{parent.Name}'");
    }

    private static CommandResult UnparentCmd(EditorState state, Dictionary<string, JsonElement> args)
    {
        var name = GetStringArg(args, "name");
        SceneObject obj;
        if (name != null)
            obj = state.Scene.Objects.FirstOrDefault(o =>
                o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        else
            obj = state.Scene.ActiveObject;

        if (obj == null)
            return Fail("unparent", "No object found");
        if (obj.Parent == null)
            return Fail("unparent", $"'{obj.Name}' has no parent");

        var cmd = new Core.Commands.SetParentCommand(state.Scene, obj, null);
        state.CommandStack.Execute(cmd);
        return Ok("unparent", $"Unparented '{obj.Name}'");
    }

    private static CommandResult MoveInHierarchyCmd(EditorState state, Dictionary<string, JsonElement> args)
    {
        var name = GetStringArg(args, "name");
        if (name == null)
            return Fail("move_in_hierarchy", "Missing 'name' arg");

        var obj = state.Scene.Objects.FirstOrDefault(o =>
            o.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (obj == null)
            return Fail("move_in_hierarchy", $"Object '{name}' not found");

        int index = (int)GetFloatArg(args, "index", 0f);
        state.Scene.MoveInHierarchy(obj, index);
        return Ok("move_in_hierarchy", $"Moved '{obj.Name}' to index {index}");
    }

    #endregion

    #region Remote Input
#if DEBUG

    private static RemoteInputManager _remoteInput;

    private static CommandResult InputBegin(EditorState state)
    {
        _remoteInput = new RemoteInputManager();
        state.SetInputManager(_remoteInput);
        return Ok("input_begin", "Remote input mode active. Use input_* commands to inject input, input_frame to advance frames.");
    }

    private static CommandResult InputEnd(EditorState state)
    {
        state.SetInputManager(null);
        _remoteInput = null;
        return Ok("input_end", "Restored hardware input");
    }

    private static CommandResult InputKeyPress(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_key_press", "Remote input not active. Call input_begin first.");
        var keyName = GetStringArg(args, "key");
        if (keyName == null || !Enum.TryParse<Keys>(keyName, true, out var key))
            return Fail("input_key_press", $"Invalid or missing 'key' arg. Use XNA Keys enum names (e.g. 'E', 'LeftShift', 'Space').");
        _remoteInput.InjectKeyPress(key);
        return Ok("input_key_press", $"Key pressed: {key}");
    }

    private static CommandResult InputKeyRelease(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_key_release", "Remote input not active. Call input_begin first.");
        var keyName = GetStringArg(args, "key");
        if (keyName == null || !Enum.TryParse<Keys>(keyName, true, out var key))
            return Fail("input_key_release", $"Invalid or missing 'key' arg.");
        _remoteInput.InjectKeyRelease(key);
        return Ok("input_key_release", $"Key released: {key}");
    }

    private static CommandResult InputKeyReleaseAll(EditorState state)
    {
        if (_remoteInput == null)
            return Fail("input_key_release_all", "Remote input not active. Call input_begin first.");
        _remoteInput.InjectKeyReleaseAll();
        return Ok("input_key_release_all", "All keys released");
    }

    private static CommandResult InputMouseMove(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_mouse_move", "Remote input not active. Call input_begin first.");
        float x = GetFloatArg(args, "x", 0);
        float y = GetFloatArg(args, "y", 0);
        _remoteInput.InjectMousePosition(x, y);
        return Ok("input_mouse_move", $"Mouse position: ({x}, {y})");
    }

    private static CommandResult InputMouseButtonPress(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_mouse_button_press", "Remote input not active. Call input_begin first.");
        var btn = ParseMouseButton(GetStringArg(args, "button"));
        if (btn == null)
            return Fail("input_mouse_button_press", "Invalid or missing 'button' arg. Use 'left', 'right', or 'middle'.");
        _remoteInput.InjectMouseButtonPress(btn.Value);
        return Ok("input_mouse_button_press", $"Mouse button pressed: {btn.Value}");
    }

    private static CommandResult InputMouseButtonRelease(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_mouse_button_release", "Remote input not active. Call input_begin first.");
        var btn = ParseMouseButton(GetStringArg(args, "button"));
        if (btn == null)
            return Fail("input_mouse_button_release", "Invalid or missing 'button' arg. Use 'left', 'right', or 'middle'.");
        _remoteInput.InjectMouseButtonRelease(btn.Value);
        return Ok("input_mouse_button_release", $"Mouse button released: {btn.Value}");
    }

    private static CommandResult InputScroll(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_scroll", "Remote input not active. Call input_begin first.");
        int value = (int)GetFloatArg(args, "value", 0);
        _remoteInput.InjectScrollValue(value);
        return Ok("input_scroll", $"Scroll value: {value}");
    }

    private static CommandResult InputFrame(EditorState state, Dictionary<string, JsonElement> args)
    {
        if (_remoteInput == null)
            return Fail("input_frame", "Remote input not active. Call input_begin first.");
        double elapsed = GetFloatArg(args, "elapsed", 1f / 60f);
        _remoteInput.NextFrame(elapsed);
        return Ok("input_frame", $"Frame advanced ({elapsed:F4}s)");
    }

    private static MouseButton? ParseMouseButton(string name)
    {
        return name?.ToLower() switch
        {
            "left" => MouseButton.Left,
            "right" => MouseButton.Right,
            "middle" => MouseButton.Middle,
            _ => null
        };
    }

#endif
    #endregion

    #region Status & listing

    public static object GetStatus(EditorState state)
    {
        return new
        {
            mode = state.CurrentMode.ToString(),
            editMode = state.CurrentEditMode.ToString(),
            activeTool = state.ActiveTool?.Name,
            activeObject = state.Scene.ActiveObject?.Name,
            objectCount = state.Scene.ObjectCount,
            objects = state.Scene.Objects.Select(o => new
            {
                name = o.Name,
                isSelected = o.IsSelected,
                isVisible = o.IsVisible,
                vertices = o.Mesh?.Vertices.Count ?? 0,
                faces = o.Mesh?.Faces.Count ?? 0,
                position = $"{o.Position.X},{o.Position.Y},{o.Position.Z}",
                parent = o.Parent?.Name,
                children = o.Children.Select(c => c.Name).ToArray()
            }).ToArray(),
            camera = new
            {
                distance = state.Camera.Distance,
                yaw = MathHelper.ToDegrees(state.Camera.Yaw),
                pitch = MathHelper.ToDegrees(state.Camera.Pitch),
                target = $"{state.Camera.Target.X},{state.Camera.Target.Y},{state.Camera.Target.Z}",
                isOrthographic = state.Camera.IsOrthographic
            },
            selection = new
            {
                mode = state.SelectionManager.CurrentMode.ToString(),
                vertexCount = state.SelectionManager.SelectedVertexIds.Count,
                edgeCount = state.SelectionManager.SelectedEdgeIds.Count,
                faceCount = state.SelectionManager.SelectedFaceIds.Count
            },
            undoCount = state.CommandStack.UndoCount,
            redoCount = state.CommandStack.RedoCount
        };
    }

    /// <summary>
    /// Returns comprehensive app state for integration testing and debugging.
    /// Includes per-vertex/face details for the active object and full selection info.
    /// </summary>
    public static object GetFullStatus(EditorState state, string filterObject = null, bool selectionOnly = false)
    {
        var activeObj = state.Scene.ActiveObject;
        var selMgr = state.SelectionManager;

        return new
        {
            mode = state.CurrentMode.ToString(),
            editMode = state.CurrentEditMode.ToString(),
            activeTool = state.ActiveTool?.Name,
            displayMode = state.DisplayMode.ToString(),
            viewport = new
            {
                width = (int)state.ViewportPanel.ViewportSize.X,
                height = (int)state.ViewportPanel.ViewportSize.Y
            },
            camera = new
            {
                distance = state.Camera.Distance,
                yaw = MathHelper.ToDegrees(state.Camera.Yaw),
                pitch = MathHelper.ToDegrees(state.Camera.Pitch),
                target = FormatVec3(state.Camera.Target),
                position = FormatVec3(state.Camera.Position),
                fov = state.Camera.FieldOfView,
                nearClip = state.Camera.NearPlane,
                farClip = state.Camera.FarPlane,
                isOrthographic = state.Camera.IsOrthographic
            },
            scene = new
            {
                objectCount = state.Scene.ObjectCount,
                objects = state.Scene.Objects
                    .Where(o => filterObject == null || o.Name.Equals(filterObject, StringComparison.OrdinalIgnoreCase))
                    .Select(o => BuildObjectDetail(o, state, selectionOnly))
                    .ToArray()
            },
            selection = BuildSelectionDetail(state, selectionOnly),
            undo = new
            {
                count = state.CommandStack.UndoCount,
                descriptions = state.CommandStack.UndoStack.Select(c => c.Description).ToArray()
            },
            redo = new
            {
                count = state.CommandStack.RedoCount,
                descriptions = state.CommandStack.RedoStack.Select(c => c.Description).ToArray()
            },
            tools = state.Tools.Select(t => t.Name).ToArray(),
            wireframeEnabled = state.MeshRenderer?.EnableWireframe ?? false
        };
    }

    private static object BuildObjectDetail(SceneObject o, EditorState state, bool selectionOnly)
    {
        var isActive = o == state.Scene.ActiveObject;
        var mesh = o.Mesh;
        var selMgr = state.SelectionManager;

        object meshDetail = null;
        if (mesh != null && isActive && !selectionOnly)
        {
            meshDetail = new
            {
                vertexCount = mesh.Vertices.Count,
                edgeCount = mesh.HalfEdges.Count / 2,
                faceCount = mesh.Faces.Count,
                vertices = mesh.Vertices.Select(v => new
                {
                    id = v.Id,
                    position = FormatVec3(v.Position),
                    isSelected = selMgr.SelectedVertexIds.Contains(v.Id)
                }).ToArray(),
                faces = mesh.Faces.Select(f => new
                {
                    id = f.Id,
                    vertexCount = f.GetVertices().Count(),
                    normal = FormatVec3(f.Normal),
                    isSelected = selMgr.SelectedFaceIds.Contains(f.Id)
                }).ToArray()
            };
        }
        else if (mesh != null)
        {
            meshDetail = new
            {
                vertexCount = mesh.Vertices.Count,
                edgeCount = mesh.HalfEdges.Count / 2,
                faceCount = mesh.Faces.Count
            };
        }

        return new
        {
            name = o.Name,
            isSelected = o.IsSelected,
            isVisible = o.IsVisible,
            isActive,
            parent = o.Parent?.Name,
            children = o.Children.Select(c => c.Name).ToArray(),
            localPosition = FormatVec3(o.Position),
            localRotation = FormatVec3(o.Rotation),
            localScale = FormatVec3(o.Scale),
            worldPosition = FormatVec3(o.WorldTransform.Translation),
            mesh = meshDetail,
            mirror = new { enabled = o.MirrorEnabled, axis = o.MirrorAxis.ToString() },
            hasArmature = o.Armature != null
        };
    }

    private static object BuildSelectionDetail(EditorState state, bool selectionOnly)
    {
        var selMgr = state.SelectionManager;
        var activeObj = state.Scene.ActiveObject;
        var mesh = activeObj?.Mesh;

        var selectedVertexPositions = new List<object>();
        var selectedFaceNormals = new List<object>();

        if (mesh != null)
        {
            foreach (var vid in selMgr.SelectedVertexIds)
            {
                var v = mesh.Vertices.FirstOrDefault(vx => vx.Id == vid);
                if (v != null)
                    selectedVertexPositions.Add(new { id = vid, position = FormatVec3(v.Position) });
            }
            foreach (var fid in selMgr.SelectedFaceIds)
            {
                var f = mesh.Faces.FirstOrDefault(fx => fx.Id == fid);
                if (f != null)
                    selectedFaceNormals.Add(new { id = fid, normal = FormatVec3(f.Normal) });
            }
        }

        return new
        {
            mode = selMgr.CurrentMode.ToString(),
            selectedVertexIds = selMgr.SelectedVertexIds.ToArray(),
            selectedEdgeIds = selMgr.SelectedEdgeIds.ToArray(),
            selectedFaceIds = selMgr.SelectedFaceIds.ToArray(),
            selectedVertexPositions = selectedVertexPositions.ToArray(),
            selectedFaceNormals = selectedFaceNormals.ToArray()
        };
    }

    private static string FormatVec3(Vector3 v) => $"{v.X:F4},{v.Y:F4},{v.Z:F4}";

    public static object[] GetCommandDescriptions()
    {
        return new object[]
        {
            new { command = "add_cube", description = "Add a cube to the scene" },
            new { command = "add_sphere", description = "Add a UV sphere" },
            new { command = "add_cylinder", description = "Add a cylinder" },
            new { command = "add_plane", description = "Add a plane" },
            new { command = "add_cone", description = "Add a cone" },
            new { command = "add_torus", description = "Add a torus" },
            new { command = "mode_object", description = "Switch to Object mode" },
            new { command = "mode_edit", description = "Switch to Edit mode" },
            new { command = "mode_vertex", description = "Switch to Vertex edit mode" },
            new { command = "mode_edge", description = "Switch to Edge edit mode" },
            new { command = "mode_face", description = "Switch to Face edit mode" },
            new { command = "select_all", description = "Select all elements/objects" },
            new { command = "deselect_all", description = "Deselect everything" },
            new { command = "select_object", description = "Select object by name", args = new { name = "string" } },
            new { command = "tool_select", description = "Activate Select tool" },
            new { command = "tool_move", description = "Activate Move tool (G)" },
            new { command = "tool_rotate", description = "Activate Rotate tool (R)" },
            new { command = "tool_scale", description = "Activate Scale tool (S)" },
            new { command = "extrude", description = "Extrude selected faces" },
            new { command = "subdivide", description = "Subdivide selected faces" },
            new { command = "delete_faces", description = "Delete selected faces" },
            new { command = "flip_normals", description = "Flip normals on selected faces" },
            new { command = "merge_vertices", description = "Merge selected vertices", args = new { mode = "center|first|last" } },
            new { command = "duplicate", description = "Duplicate selected faces" },
            new { command = "uv_unwrap", description = "UV unwrap selected/all faces", args = new { method = "box|planar|cylindrical|spherical|reset", axis = "x|y|z (for planar)" } },
            new { command = "undo", description = "Undo last action" },
            new { command = "redo", description = "Redo last undone action" },
            new { command = "camera_orbit", description = "Orbit camera", args = new { yaw = "degrees", pitch = "degrees" } },
            new { command = "camera_pan", description = "Pan camera", args = new { x = "float", y = "float" } },
            new { command = "camera_zoom", description = "Zoom camera", args = new { delta = "float" } },
            new { command = "camera_reset", description = "Reset camera to default position" },
            new { command = "camera_front", description = "Set camera to front view" },
            new { command = "camera_right", description = "Set camera to right view" },
            new { command = "camera_top", description = "Set camera to top view" },
            new { command = "camera_ortho", description = "Toggle orthographic projection" },
            new { command = "delete_object", description = "Delete active or named object", args = new { name = "string (optional)" } },
            new { command = "scene_clear", description = "Remove all objects from scene" },
            new { command = "toggle_wireframe", description = "Toggle wireframe rendering" },
            new { command = "auto_weights", description = "Auto-assign vertex weights from bone proximity", args = new { falloff = "float (default 2.0, higher = sharper)" } },
            new { command = "set_position", description = "Set object position", args = new { name = "string (optional, defaults to active)", x = "float", y = "float", z = "float" } },
            new { command = "set_rotation", description = "Set object rotation (degrees)", args = new { name = "string (optional)", x = "float", y = "float", z = "float" } },
            new { command = "set_scale", description = "Set object scale", args = new { name = "string (optional)", x = "float", y = "float", z = "float" } },
            new { command = "set_parent", description = "Set parent of an object", args = new { child = "string", parent = "string" } },
            new { command = "unparent", description = "Remove parent from object", args = new { name = "string (optional, defaults to active)" } },
            new { command = "move_in_hierarchy", description = "Reorder object among siblings", args = new { name = "string", index = "int" } },
#if DEBUG
            new { command = "input_begin", description = "Switch to remote input mode (disables hardware input)" },
            new { command = "input_end", description = "Restore hardware input mode" },
            new { command = "input_key_press", description = "Press a keyboard key", args = new { key = "Keys enum name (e.g. 'E', 'LeftShift', 'Tab')" } },
            new { command = "input_key_release", description = "Release a keyboard key", args = new { key = "Keys enum name" } },
            new { command = "input_key_release_all", description = "Release all keyboard keys" },
            new { command = "input_mouse_move", description = "Set mouse position", args = new { x = "float", y = "float" } },
            new { command = "input_mouse_button_press", description = "Press a mouse button", args = new { button = "left|right|middle" } },
            new { command = "input_mouse_button_release", description = "Release a mouse button", args = new { button = "left|right|middle" } },
            new { command = "input_scroll", description = "Set scroll wheel value", args = new { value = "int" } },
            new { command = "input_frame", description = "Advance one input frame", args = new { elapsed = "seconds (default 1/60)" } },
#endif
        };
    }

    #endregion

    #region Helpers

    private static CommandResult Ok(string command, string message, object data = null) =>
        new() { Success = true, Command = command, Message = message, Data = data };

    private static CommandResult Fail(string command, string message) =>
        new() { Success = false, Command = command, Message = message };

    private static string GetStringArg(Dictionary<string, JsonElement> args, string key)
    {
        if (args != null && args.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.String)
            return el.GetString();
        return null;
    }

    private static float GetFloatArg(Dictionary<string, JsonElement> args, string key, float defaultValue)
    {
        if (args != null && args.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.Number)
        {
            var val = el.GetSingle();
            if (float.IsNaN(val) || float.IsInfinity(val)) return defaultValue;
            return Math.Clamp(val, -10000f, 10000f);
        }
        return defaultValue;
    }

    #endregion
}
