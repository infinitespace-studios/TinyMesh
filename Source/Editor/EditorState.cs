using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ImGuiNET;
using TinyMesh.Core.Commands;
using TinyMesh.Core.Mesh;
using TinyMesh.Core.Primitives;
using TinyMesh.Editor.Selection;
using TinyMesh.Editor.Texturing;
using TinyMesh.Editor.Tools;
using TinyMesh.Core.Animation;
using TinyMesh.Input;
using TinyMesh.Rendering;
using TinyMesh.UI;
using TinyMesh.UI.Panels;

using Ray = TinyMesh.Core.Math.Ray;

namespace TinyMesh.Editor;

public enum EditorMode
{
    Object,
    Edit,
    ArmatureEdit,
    Pose,
    WeightPaint,
    Animate
}

public enum MeshDisplayMode
{
    Solid,
    Wireframe,
    XRay
}

public enum EditMode
{
    Vertex,
    Edge,
    Face
}

public enum ViewportTab
{
    Viewport3D,
    UVEditor
}

public class EditorState : IDisposable
{
    public EditorMode CurrentMode { get; set; } = EditorMode.Object;
    public EditMode CurrentEditMode { get; set; } = EditMode.Vertex;
    public MeshDisplayMode DisplayMode { get; set; } = MeshDisplayMode.Solid;
    public ViewportTab ActiveViewportTab { get; set; } = ViewportTab.Viewport3D;

    /// <summary>
    /// Sets the edit mode, converting the current selection to match.
    /// Used by both keyboard shortcuts and toolbar buttons.
    /// </summary>
    public void SetEditMode(EditMode mode)
    {
        var selectionMode = mode switch
        {
            EditMode.Vertex => SelectionMode.Vertex,
            EditMode.Edge => SelectionMode.Edge,
            EditMode.Face => SelectionMode.Face,
            _ => SelectionMode.Vertex
        };

        var activeMesh = GetActiveMesh();
        if (activeMesh != null)
            SelectionManager.ConvertSelection(selectionMode, activeMesh);

        CurrentEditMode = mode;
        CurrentMode = EditorMode.Edit;
    }

    public SnapSettings SnapSettings { get; private set; }
    public bool SidebarVisible { get; set; } = true;

    public Camera Camera { get; private set; }
    public InputManager InputManager { get; private set; }
    public GridRenderer GridRenderer { get; private set; }
    public ViewportPanel ViewportPanel { get; private set; }
    public Scene Scene { get; private set; }
    public MeshRenderer MeshRenderer { get; private set; }
    public PaletteManager PaletteManager { get; private set; }
    public PalettePanel PalettePanel { get; private set; }
    public FaceColorPicker FaceColorPicker { get; private set; }
    public SelectionManager SelectionManager { get; private set; }
    public SelectionRenderer SelectionRenderer { get; private set; }
    public GizmoRenderer GizmoRenderer { get; private set; }
    public BoneRenderer BoneRenderer { get; private set; }
    public WeightOverlayRenderer WeightOverlayRenderer { get; private set; }
    public CommandStack CommandStack { get; private set; }
    public AnimationPlayer AnimationPlayer { get; private set; }

    // Tool system
    public List<ITool> Tools { get; private set; } = new();
    public ITool ActiveTool { get; private set; }
    private SelectTool _selectTool;
    private MoveTool _moveTool;
    private RotateTool _rotateTool;
    private ScaleTool _scaleTool;
    private ExtrudeTool _extrudeTool;
    private LoopCutTool _loopCutTool;
    private SlideTool _slideTool;
    private BevelTool _bevelTool;
    private InsetTool _insetTool;
    private BoxSelectTool _boxSelectTool;
    private CircleSelectTool _circleSelectTool;
    private WeightBrushTool _weightBrushTool;

    public WeightBrushTool WeightBrushTool => _weightBrushTool;
    private BoneSelectTool _boneSelectTool;
    private BoneEditTool _boneEditTool;

    public int SelectedBoneId
    {
        get => _boneSelectTool?.SelectedBoneId ?? -1;
        set { if (_boneSelectTool != null) _boneSelectTool.SelectedBoneId = value; }
    }

    // Object mode transform state
    private enum ObjectTransformMode { None, Move, Rotate, Scale }
    private ObjectTransformMode _objectTransformMode;
    private Vector3 _objectMoveStart;
    private Vector3 _objectRotateStart;
    private Vector3 _objectScaleStart;
    private Vector2 _objectTransformMouseStart;
    private Vector3? _objectAxisConstraint;

    // Display mode transition tracking
    private EditorMode _previousMode = EditorMode.Object;

    private Game _game;
#if DEBUG
    private InputManager _originalInputManager;

    /// <summary>
    /// Replaces the active InputManager. Used by the debug server to switch
    /// between real hardware input and remote-controlled input.
    /// Pass null to restore the original InputManager.
    /// </summary>
    public void SetInputManager(InputManager inputManager)
    {
        if (inputManager == null)
        {
            InputManager = _originalInputManager ?? new InputManager();
        }
        else
        {
            _originalInputManager ??= InputManager;
            InputManager = inputManager;
        }
    }
#endif

    public void Initialize(Game game)
    {
        _game = game;

        var gd = game.GraphicsDevice;
        float aspect = gd.Viewport.Width / (float)gd.Viewport.Height;

        InputManager = new InputManager();
#if DEBUG
        _originalInputManager = InputManager;
#endif
        SnapSettings = new SnapSettings();
        Camera = new Camera(aspect);
        GridRenderer = new GridRenderer(gd, game.Content);
        ViewportPanel = new ViewportPanel(gd);
        Scene = new Scene();
        MeshRenderer = new MeshRenderer(gd, game.Content);
        PaletteManager = new PaletteManager(gd);
        MeshRenderer.PaletteTexture = PaletteManager.PaletteTexture;
        PalettePanel = new PalettePanel();
        PalettePanel.OnColorApplied = ApplyPaletteColor;
        FaceColorPicker = new FaceColorPicker();
        SelectionManager = new SelectionManager();
        SelectionRenderer = new SelectionRenderer(gd);
        GizmoRenderer = new GizmoRenderer(gd, game.Content);
        BoneRenderer = new BoneRenderer(gd);
        WeightOverlayRenderer = new WeightOverlayRenderer(gd);
        CommandStack = new CommandStack();
        AnimationPlayer = new AnimationPlayer();

        // Initialize tools
        _selectTool = new SelectTool();
        _moveTool = new MoveTool();
        _rotateTool = new RotateTool();
        _scaleTool = new ScaleTool();
        _extrudeTool = new ExtrudeTool(CommandStack);
        _loopCutTool = new LoopCutTool(CommandStack);
        _slideTool = new SlideTool();
        _bevelTool = new BevelTool(CommandStack);
        _insetTool = new InsetTool(CommandStack);
        _boxSelectTool = new BoxSelectTool();
        _circleSelectTool = new CircleSelectTool();
        _boneSelectTool = new BoneSelectTool();
        _boneEditTool = new BoneEditTool();
        _weightBrushTool = new WeightBrushTool(CommandStack);

        // Wire mesh-modified callbacks
        Action markDirty = () =>
        {
            if (Scene.ActiveObject != null)
                MeshRenderer.MarkDirty(Scene.ActiveObject);
        };
        _moveTool.OnMeshModified = markDirty;
        _moveTool.SnapSettings = SnapSettings;
        _rotateTool.OnMeshModified = markDirty;
        _rotateTool.SnapSettings = SnapSettings;
        _scaleTool.OnMeshModified = markDirty;
        _scaleTool.SnapSettings = SnapSettings;
        _extrudeTool.OnMeshModified = markDirty;
        _extrudeTool.SnapSettings = SnapSettings;
        _loopCutTool.OnMeshModified = markDirty;
        _slideTool.OnMeshModified = markDirty;
        _bevelTool.OnMeshModified = markDirty;
        _insetTool.OnMeshModified = markDirty;
        _insetTool.SnapSettings = SnapSettings;
        _boneSelectTool.OnPoseModified = markDirty;
        _boneSelectTool.SnapSettings = SnapSettings;
        _boneEditTool.OnArmatureModified = markDirty;

        Tools.AddRange(new ITool[] { _selectTool, _moveTool, _rotateTool, _scaleTool, _extrudeTool, _loopCutTool, _slideTool, _bevelTool, _insetTool, _boxSelectTool, _circleSelectTool });
        ActivateTool(_selectTool);

        Scene.AddObject("Cube", PrimitiveFactory.CreateCube());

        // Auto-select the initial cube so painting works immediately
        if (Scene.Objects.Count > 0)
            Scene.SelectObject(Scene.Objects[0]);
    }

    public void ActivateTool(ITool tool)
    {
        ActiveTool?.OnDeactivate();
        ActiveTool = tool;
        ActiveTool?.OnActivate();
    }

    public void ActivateToolByName(string name)
    {
        var tool = Tools.Find(t => t.Name == name);
        if (tool != null)
            ActivateTool(tool);
    }

    public void Update(GameTime gameTime)
    {
        InputManager.Update(gameTime);

        // Update viewport size from game window
        ViewportPanel.UpdateSize();
        ViewportPanel.SuppressScrollZoom = ActiveTool == _circleSelectTool && _circleSelectTool.IsActive;
        var vpSize = ViewportPanel.ViewportSize;
        if (vpSize.X > 0 && vpSize.Y > 0)
        {
            float newAspect = vpSize.X / vpSize.Y;
            if (MathF.Abs(Camera.AspectRatio - newAspect) > 0.001f)
            {
                Camera.AspectRatio = newAspect;
                Camera.UpdateMatrices();
            }
        }

        // Camera input (handled by ViewportPanel, checks ImGui capture internally)
        ViewportPanel.HandleCameraInput(Camera, InputManager);

        var io = ImGui.GetIO();
        bool keyboardFree = !io.WantCaptureKeyboard;
        bool mouseFree = !DockLayout.IsMouseOverUI();

        // Undo/Redo keybinds
        if (keyboardFree)
        {
            bool ctrlHeld = InputManager.IsKeyDown(Keys.LeftControl) || InputManager.IsKeyDown(Keys.RightControl);
            bool shiftHeld = InputManager.IsKeyDown(Keys.LeftShift) || InputManager.IsKeyDown(Keys.RightShift);
            if (ctrlHeld && shiftHeld && InputManager.IsKeyPressed(Keys.Z))
            {
                CommandStack.Redo();
                if (Scene.ActiveObject != null)
                    MeshRenderer.MarkDirty(Scene.ActiveObject);
            }
            else if (ctrlHeld && InputManager.IsKeyPressed(Keys.Z))
            {
                CommandStack.Undo();
                if (Scene.ActiveObject != null)
                    MeshRenderer.MarkDirty(Scene.ActiveObject);
            }

            // Tab: cycle modes
            // Plain Tab: Object → Edit → Pose (if armature) → Object
            // Ctrl+Tab: jump to Pose mode (if armature exists)
            // Ctrl+Shift+Tab: jump to WeightPaint mode (if armature + mesh exist)
            if (InputManager.IsKeyPressed(Keys.Tab))
            {
                if (ctrlHeld && shiftHeld)
                {
                    // Ctrl+Shift+Tab → WeightPaint (if armature + mesh)
                    if (Scene.ActiveObject?.Armature != null && Scene.ActiveObject?.Mesh != null)
                        CurrentMode = CurrentMode == EditorMode.WeightPaint ? EditorMode.Object : EditorMode.WeightPaint;
                }
                else if (ctrlHeld)
                {
                    // Ctrl+Tab → Pose (if armature)
                    if (Scene.ActiveObject?.Armature != null)
                        CurrentMode = CurrentMode == EditorMode.Pose ? EditorMode.Object : EditorMode.Pose;
                }
                else
                {
                    // Plain Tab: smarter cycling
                    bool hasArmature = Scene.ActiveObject?.Armature != null;
                    CurrentMode = CurrentMode switch
                    {
                        EditorMode.Object => EditorMode.Edit,
                        EditorMode.Edit when hasArmature => EditorMode.ArmatureEdit,
                        EditorMode.Edit => EditorMode.Object,
                        EditorMode.ArmatureEdit when hasArmature => EditorMode.Pose,
                        EditorMode.ArmatureEdit => EditorMode.Object,
                        EditorMode.Pose => EditorMode.Object,
                        EditorMode.WeightPaint => EditorMode.Object,
                        EditorMode.Animate => EditorMode.Object,
                        _ => EditorMode.Object
                    };
                }

                if (CurrentMode == EditorMode.Object)
                    SelectionManager.DeselectAll();
            }

            // Z (no modifiers): cycle display mode Solid → XRay → Wireframe → Solid
            bool anyToolTransforming = _objectTransformMode != ObjectTransformMode.None
                || _moveTool.IsTransforming || _rotateTool.IsTransforming
                || _scaleTool.IsTransforming || _extrudeTool.IsTransforming || _slideTool.IsTransforming
                || _bevelTool.IsTransforming || _insetTool.IsTransforming || _boneEditTool.IsTransforming || _boneSelectTool.IsTransforming;
            if (!ctrlHeld && !shiftHeld && InputManager.IsKeyPressed(Keys.Z)
                && !anyToolTransforming)
            {
                DisplayMode = DisplayMode switch
                {
                    MeshDisplayMode.Solid => MeshDisplayMode.XRay,
                    MeshDisplayMode.XRay => MeshDisplayMode.Wireframe,
                    MeshDisplayMode.Wireframe => MeshDisplayMode.Solid,
                    _ => MeshDisplayMode.Solid
                };
            }

            // Ctrl+Shift+S: toggle snap to grid
            if (ctrlHeld && shiftHeld && InputManager.IsKeyPressed(Keys.S))
            {
                SnapSettings.IsEnabled = !SnapSettings.IsEnabled;
            }

            // Ctrl+T: toggle sidebar
            if (ctrlHeld && !shiftHeld && InputManager.IsKeyPressed(Keys.T))
            {
                SidebarVisible = !SidebarVisible;
            }
        }

        // Auto-switch display mode on editor mode transitions
        if (CurrentMode != _previousMode)
        {
            bool enteringOverlay = CurrentMode is EditorMode.ArmatureEdit or EditorMode.Pose or EditorMode.WeightPaint;
            bool leavingOverlay = _previousMode is EditorMode.ArmatureEdit or EditorMode.Pose or EditorMode.WeightPaint;

            if (enteringOverlay && DisplayMode == MeshDisplayMode.Solid)
                DisplayMode = MeshDisplayMode.XRay;
            else if (leavingOverlay && !enteringOverlay && DisplayMode == MeshDisplayMode.XRay)
                DisplayMode = MeshDisplayMode.Solid;

            _previousMode = CurrentMode;
        }

        switch (CurrentMode)
        {
            case EditorMode.Object:
                UpdateObjectMode(gameTime, keyboardFree, mouseFree);
                break;
            case EditorMode.Edit:
                UpdateEditMode(gameTime, keyboardFree, mouseFree);
                break;
            case EditorMode.ArmatureEdit:
                UpdateArmatureEditMode(gameTime, keyboardFree, mouseFree);
                break;
            case EditorMode.Pose:
                UpdatePoseMode(gameTime, keyboardFree, mouseFree);
                break;
            case EditorMode.WeightPaint:
                UpdateWeightPaintMode(gameTime, keyboardFree, mouseFree);
                break;
            case EditorMode.Animate:
                UpdateAnimateMode(gameTime, keyboardFree, mouseFree);
                break;
        }
    }

    private void UpdateObjectMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var active = Scene.ActiveObject;
        bool transforming = _objectTransformMode != ObjectTransformMode.None;

        // Left click: confirm transform or select object
        if (mouseFree && InputManager.IsMouseButtonPressed(Input.MouseButton.Left))
        {
            if (transforming)
            {
                _objectTransformMode = ObjectTransformMode.None;
                _objectAxisConstraint = null;
            }
            else
            {
                SelectObjectByRay();
            }
        }

        // Right click or Escape: cancel transform
        if (transforming && (InputManager.IsMouseButtonPressed(Input.MouseButton.Right) ||
            (keyboardFree && InputManager.IsKeyPressed(Keys.Escape))))
        {
            if (active != null)
            {
                active.Position = _objectMoveStart;
                active.Rotation = _objectRotateStart;
                active.Scale = _objectScaleStart;
                active.UpdateTransformFromComponents();
                MeshRenderer.MarkDirty(active);
            }
            _objectTransformMode = ObjectTransformMode.None;
            _objectAxisConstraint = null;
        }

        // Axis constraint during transform (X/Y/Z, Shift+X/Y/Z)
        if (keyboardFree && transforming)
        {
            bool shift = InputManager.IsKeyDown(Keys.LeftShift) || InputManager.IsKeyDown(Keys.RightShift);
            if (InputManager.IsKeyPressed(Keys.X))
                _objectAxisConstraint = shift ? new Vector3(0, 1, 1) : Vector3.UnitX;
            else if (InputManager.IsKeyPressed(Keys.Y))
                _objectAxisConstraint = shift ? new Vector3(1, 0, 1) : Vector3.UnitY;
            else if (InputManager.IsKeyPressed(Keys.Z))
                _objectAxisConstraint = shift ? new Vector3(1, 1, 0) : Vector3.UnitZ;
        }

        // Start transforms (G/R/S) or delete (X)
        if (keyboardFree && !transforming && active != null)
        {
            if (InputManager.IsKeyPressed(Keys.G))
            {
                StartObjectTransform(active, ObjectTransformMode.Move);
            }
            else if (InputManager.IsKeyPressed(Keys.R))
            {
                StartObjectTransform(active, ObjectTransformMode.Rotate);
            }
            else if (InputManager.IsKeyPressed(Keys.S))
            {
                StartObjectTransform(active, ObjectTransformMode.Scale);
            }
            else if (InputManager.IsKeyPressed(Keys.X) || InputManager.IsKeyPressed(Keys.Delete))
            {
                Scene.RemoveObject(active);
            }
        }

        // Apply transform
        if (transforming && active != null)
        {
            var mouseDelta = InputManager.MousePosition - _objectTransformMouseStart;

            switch (_objectTransformMode)
            {
                case ObjectTransformMode.Move:
                {
                    float sensitivity = 0.002f * Camera.Distance;
                    Vector3 forward = Vector3.Normalize(Camera.Target - Camera.Position);
                    Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.Up));
                    Vector3 up = Vector3.Cross(right, forward);
                    Vector3 movement = right * mouseDelta.X * sensitivity + up * -mouseDelta.Y * sensitivity;
                    if (_objectAxisConstraint.HasValue)
                        movement = ApplyAxisConstraint(movement, _objectAxisConstraint.Value);
                    var newPos = _objectMoveStart + movement;
                    if (SnapSettings.IsEnabled)
                        newPos = SnapSettings.SnapVector(newPos, SnapSettings.TranslationIncrement);
                    active.Position = newPos;
                    break;
                }
                case ObjectTransformMode.Rotate:
                {
                    float sensitivity = 0.3f;
                    var rotation = new Vector3(
                        -mouseDelta.Y * sensitivity,
                        mouseDelta.X * sensitivity,
                        mouseDelta.X * sensitivity);
                    if (_objectAxisConstraint.HasValue)
                        rotation = ApplyAxisConstraint(rotation, _objectAxisConstraint.Value);
                    else
                        rotation = new Vector3(rotation.X, rotation.Y, 0f);
                    var newRot = _objectRotateStart + rotation;
                    if (SnapSettings.IsEnabled)
                        newRot = SnapSettings.SnapVector(newRot, SnapSettings.RotationIncrementDegrees);
                    active.Rotation = newRot;
                    break;
                }
                case ObjectTransformMode.Scale:
                {
                    float scaleDelta = mouseDelta.X * 0.005f;
                    float factor = MathF.Max(0.01f, 1f + scaleDelta);
                    if (SnapSettings.IsEnabled)
                        factor = MathF.Max(0.01f, SnapSettings.Snap(factor, SnapSettings.ScaleIncrement));
                    if (_objectAxisConstraint.HasValue)
                    {
                        var c = _objectAxisConstraint.Value;
                        active.Scale = new Vector3(
                            _objectScaleStart.X * (c.X > 0 ? factor : 1f),
                            _objectScaleStart.Y * (c.Y > 0 ? factor : 1f),
                            _objectScaleStart.Z * (c.Z > 0 ? factor : 1f));
                    }
                    else
                    {
                        active.Scale = _objectScaleStart * factor;
                    }
                    break;
                }
            }

            active.UpdateTransformFromComponents();
            MeshRenderer.MarkDirty(active);
        }
    }

    private void StartObjectTransform(SceneObject obj, ObjectTransformMode mode)
    {
        _objectTransformMode = mode;
        _objectMoveStart = obj.Position;
        _objectRotateStart = obj.Rotation;
        _objectScaleStart = obj.Scale;
        _objectTransformMouseStart = InputManager.MousePosition;
        _objectAxisConstraint = null;
    }

    private static Vector3 ApplyAxisConstraint(Vector3 value, Vector3 constraint)
    {
        // constraint components are 0 or 1: 0 = locked out, 1 = allowed
        return new Vector3(value.X * constraint.X, value.Y * constraint.Y, value.Z * constraint.Z);
    }

    private void SelectObjectByRay()
    {
        var viewport = ViewportPanel.GetViewport();
        var ray = RayCaster.ScreenToWorldRay(InputManager.MousePosition, Camera.View, Camera.Projection, viewport);

        SceneObject closestObj = null;
        float closestDist = float.MaxValue;

        foreach (var obj in Scene.Objects)
        {
            var hit = RayCaster.CastAgainstMesh(ray, obj.Mesh, obj.WorldTransform, SelectionMode.Face);
            if (hit.HasValue && hit.Value.Distance < closestDist)
            {
                closestDist = hit.Value.Distance;
                closestObj = obj;
            }
        }

        bool shift = InputManager.IsKeyDown(Keys.LeftShift) || InputManager.IsKeyDown(Keys.RightShift);
        if (closestObj != null)
        {
            if (shift)
                closestObj.IsSelected = !closestObj.IsSelected;
            else
                Scene.SelectObject(closestObj);
        }
        else if (!shift)
        {
            Scene.DeselectAll();
        }
    }

    private void UpdateArmatureEditMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var active = Scene.ActiveObject;
        if (active?.Armature == null) return;

        var vp = ViewportPanel.GetViewport();
        _boneEditTool.SetViewport(vp);
        _boneEditTool.Update(InputManager, Camera, active.Armature, active.WorldTransform);
    }

    private void UpdatePoseMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var active = Scene.ActiveObject;
        if (active?.Armature == null) return;

        var vp = ViewportPanel.GetViewport();
        _boneSelectTool.SetViewport(vp);
        _boneSelectTool.UpdatePose(InputManager, Camera, active.Armature, active.WorldTransform,
            keyboardFree, mouseFree);
    }

    private void UpdateWeightPaintMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var active = Scene.ActiveObject;
        if (active?.Mesh == null || active.Armature == null) return;

        var vp = ViewportPanel.GetViewport();
        _weightBrushTool.SetViewport(vp);

        // Update brush tool for continuous painting
        if (mouseFree)
            _weightBrushTool.Update(InputManager, Camera, SelectionManager, active.Mesh, gameTime);

        // Mark mesh dirty to update weight visualization
        if (InputManager.IsMouseButtonDown(Input.MouseButton.Left))
            MeshRenderer.MarkDirty(active);
    }

    private void UpdateAnimateMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var active = Scene.ActiveObject;
        if (active?.Armature == null) return;

        // Tick animation player
        if (AnimationPlayer.IsPlaying)
        {
            AnimationPlayer.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
            AnimationPlayer.Apply(active.Armature);
            MeshRenderer.MarkDirty(active);
        }

        // Bone selection in animate mode (reuse bone select tool)
        var vp = ViewportPanel.GetViewport();
        _boneSelectTool.SetViewport(vp);
        if (mouseFree)
            _boneSelectTool.UpdateWithArmature(InputManager, Camera, active.Armature, active.WorldTransform);

        if (keyboardFree)
        {
            // I key: insert keyframe for selected bone
            if (InputManager.IsKeyPressed(Keys.I) && SelectedBoneId >= 0)
            {
                if (AnimationPlayer.CurrentClip == null)
                    AnimationPlayer.CurrentClip = new AnimationClip("Action");

                var bone = active.Armature.FindBone(SelectedBoneId);
                if (bone != null)
                {
                    var kf = new BoneKeyframe(AnimationPlayer.CurrentTime, bone.PoseRotation, bone.PoseTranslation, bone.PoseScale);
                    AnimationPlayer.CurrentClip.InsertKeyframe(bone.Id, bone.Name, kf);
                }
            }

            // Space: play/pause toggle
            if (InputManager.IsKeyPressed(Keys.Space))
                AnimationPlayer.TogglePlayPause();

            // Left/Right arrows: step frames
            if (InputManager.IsKeyPressed(Keys.Left))
                AnimationPlayer.PreviousFrame();
            if (InputManager.IsKeyPressed(Keys.Right))
                AnimationPlayer.NextFrame();
        }
    }

    private void UpdateEditMode(GameTime gameTime, bool keyboardFree, bool mouseFree)
    {
        var activeMesh = GetActiveMesh();

        if (keyboardFree)
        {
            // Selection mode switching
            if (InputManager.IsKeyPressed(Keys.D1))
                SetEditMode(EditMode.Vertex);
            else if (InputManager.IsKeyPressed(Keys.D2))
                SetEditMode(EditMode.Edge);
            else if (InputManager.IsKeyPressed(Keys.D3))
                SetEditMode(EditMode.Face);

            // Tool hotkeys (only when no tool is mid-transform)
            bool midTransform = (_moveTool.IsTransforming || _rotateTool.IsTransforming
                || _scaleTool.IsTransforming || _extrudeTool.IsTransforming || _slideTool.IsTransforming
                || _bevelTool.IsTransforming || _insetTool.IsTransforming);
            if (!midTransform)
            {
                bool ctrl = InputManager.IsKeyDown(Keys.LeftControl) || InputManager.IsKeyDown(Keys.RightControl);
                if (ctrl && InputManager.IsKeyPressed(Keys.R))
                    ActivateTool(_loopCutTool);
                else if (ctrl && InputManager.IsKeyPressed(Keys.B))
                    ActivateTool(_bevelTool);
                else if (InputManager.IsKeyDoubleTapped(Keys.G))
                    ActivateTool(_slideTool);
                else if (InputManager.IsKeyPressed(Keys.G))
                    ActivateTool(_moveTool);
                else if (InputManager.IsKeyPressed(Keys.R))
                    ActivateTool(_rotateTool);
                else if (InputManager.IsKeyPressed(Keys.S))
                    ActivateTool(_scaleTool);
                else if (InputManager.IsKeyPressed(Keys.E))
                    ActivateTool(_extrudeTool);
                else if (InputManager.IsKeyPressed(Keys.B))
                    ActivateTool(_boxSelectTool);
                else if (InputManager.IsKeyPressed(Keys.C))
                    ActivateTool(_circleSelectTool);
                else if (InputManager.IsKeyPressed(Keys.I))
                    ActivateTool(_insetTool);
                else if (InputManager.IsKeyPressed(Keys.X) && activeMesh != null)
                {
                    if (CurrentEditMode == EditMode.Face)
                    {
                        var faces = SelectionManager.GetSelectedFaces(activeMesh).ToList();
                        if (faces.Count > 0)
                        {
                            CommandStack.Execute(new DeleteCommand(activeMesh, faces));
                            MeshRenderer.MarkDirty(Scene.ActiveObject);
                        }
                    }
                    else if (CurrentEditMode == EditMode.Edge)
                    {
                        var edges = SelectionManager.GetSelectedEdges(activeMesh).ToList();
                        if (edges.Count > 0)
                        {
                            CommandStack.Execute(new DeleteCommand(activeMesh, edges, true));
                            MeshRenderer.MarkDirty(Scene.ActiveObject);
                        }
                    }
                    else if (CurrentEditMode == EditMode.Vertex)
                    {
                        var vertices = SelectionManager.GetSelectedVertices(activeMesh).ToList();
                        if (vertices.Count > 0)
                        {
                            CommandStack.Execute(new DeleteCommand(activeMesh, vertices, 0));
                            MeshRenderer.MarkDirty(Scene.ActiveObject);
                        }
                    }
                }
            }
        }

        // Update viewport for select tool and loop cut tool
        var vp = ViewportPanel.GetViewport();
        if (_selectTool != null)
        {
            _selectTool.SetViewport(vp);
            _selectTool.WorldTransform = Scene.ActiveObject?.WorldTransform ?? Matrix.Identity;
        }
        if (_loopCutTool != null)
            _loopCutTool.SetViewport(vp);
        if (_boxSelectTool != null)
        {
            _boxSelectTool.SetViewport(vp);
            _boxSelectTool.WorldTransform = Scene.ActiveObject?.WorldTransform ?? Matrix.Identity;
        }
        if (_circleSelectTool != null)
        {
            _circleSelectTool.SetViewport(vp);
            _circleSelectTool.WorldTransform = Scene.ActiveObject?.WorldTransform ?? Matrix.Identity;
        }

        // Always run select tool for click-picking when no transform is active
        bool anyTransform = _moveTool.IsTransforming || _rotateTool.IsTransforming
            || _scaleTool.IsTransforming || _extrudeTool.IsTransforming || _slideTool.IsTransforming
            || _bevelTool.IsTransforming || _insetTool.IsTransforming;
        if (!anyTransform && mouseFree && ActiveTool != _loopCutTool
            && ActiveTool != _boxSelectTool && ActiveTool != _circleSelectTool)
            _selectTool.Update(InputManager, Camera, SelectionManager, activeMesh, gameTime);

        // Update active tool (tools check mouse internally)
        if (ActiveTool != null && ActiveTool != _selectTool)
            ActiveTool.Update(InputManager, Camera, SelectionManager, activeMesh, gameTime);

        // Auto-return to select tool when loop cut finishes (confirm or cancel)
        if (ActiveTool == _loopCutTool && !_loopCutTool.IsPreview)
            ActivateTool(_selectTool);
        // Auto-return when box select finishes dragging (but not while idle awaiting a drag)
        if (ActiveTool == _boxSelectTool && !_boxSelectTool.IsActive)
            ActivateTool(_selectTool);
        // Auto-return when circle select is dismissed
        if (ActiveTool == _circleSelectTool && !_circleSelectTool.IsActive)
            ActivateTool(_selectTool);
    }

    private HalfEdgeMesh GetActiveMesh()
    {
        return Scene.ActiveObject?.Mesh;
    }

    public void Draw(GameTime gameTime)
    {
        var gd = _game.GraphicsDevice;

        ViewportPanel.Begin(gd);

        // Skip 3D rendering when UV Editor tab is active
        if (ActiveViewportTab == ViewportTab.UVEditor)
        {
            ViewportPanel.End(gd);
            return;
        }

        GridRenderer.Draw(Camera);
        MeshRenderer.DisplayMode = DisplayMode;
        MeshRenderer.DrawScene(Scene, Camera);

        // Draw selection highlights in edit mode
        if (CurrentMode == EditorMode.Edit && Scene.ActiveObject != null)
        {
            SelectionRenderer.Draw(gd, Camera, SelectionManager, Scene.ActiveObject.Mesh, Scene.ActiveObject.WorldTransform);

            // Draw loop cut preview line
            if (_loopCutTool.IsPreview && _loopCutTool.PreviewLoop.Count >= 2)
            {
                SelectionRenderer.DrawLoopCutPreview(gd, Camera, _loopCutTool.PreviewLoop, Scene.ActiveObject.WorldTransform);
            }
        }

        // Draw transform gizmo at active object
        if (Scene.ActiveObject != null)
        {
            Vector3? activeAxis = _objectAxisConstraint;
            GizmoRenderer.Draw(Camera, Scene.ActiveObject.Position, activeAxis);
        }

        // Draw pivot point indicator when pivot is set
        if (Scene.ActiveObject != null && Scene.ActiveObject.PivotOffset != Vector3.Zero)
        {
            var obj = Scene.ActiveObject;
            var pivotWorld = Vector3.Transform(obj.PivotOffset,
                Matrix.CreateScale(obj.Scale)
                * Matrix.CreateRotationX(MathHelper.ToRadians(obj.Rotation.X))
                * Matrix.CreateRotationY(MathHelper.ToRadians(obj.Rotation.Y))
                * Matrix.CreateRotationZ(MathHelper.ToRadians(obj.Rotation.Z))
                * Matrix.CreateTranslation(obj.Position)
                * (obj.Parent?.WorldTransform ?? Matrix.Identity));

            GizmoRenderer.Draw(Camera, pivotWorld);
        }

        // Draw weight overlay in WeightPaint mode
        if (CurrentMode == EditorMode.WeightPaint && Scene.ActiveObject?.Armature != null)
        {
            int activeBoneId = _weightBrushTool?.ActiveBoneId ?? -1;
            if (activeBoneId >= 0)
                WeightOverlayRenderer.Draw(Camera, Scene.ActiveObject.Mesh, Scene.ActiveObject.WorldTransform, activeBoneId);

            // Draw brush preview circle on mesh surface
            if (_weightBrushTool.BrushCursorPosition.HasValue && _weightBrushTool.BrushCursorNormal.HasValue)
            {
                SelectionRenderer.DrawBrushPreview(gd, Camera,
                    _weightBrushTool.BrushCursorPosition.Value,
                    _weightBrushTool.BrushCursorNormal.Value,
                    _weightBrushTool.Radius,
                    Scene.ActiveObject.WorldTransform);
            }
        }

        // Draw armature bones only in modes where they're relevant
        if (Scene.ActiveObject?.Armature != null &&
            (CurrentMode == EditorMode.ArmatureEdit || CurrentMode == EditorMode.Pose ||
             CurrentMode == EditorMode.WeightPaint || CurrentMode == EditorMode.Animate))
        {
            BoneRenderer.Draw(Camera, Scene.ActiveObject.Armature, Scene.ActiveObject.WorldTransform, SelectedBoneId, _boneSelectTool.HoveredBoneId);

            // Draw transform gizmo at selected bone in Pose mode
            if (CurrentMode == EditorMode.Pose && SelectedBoneId >= 0)
            {
                var bone = Scene.ActiveObject.Armature.FindBone(SelectedBoneId);
                if (bone != null)
                {
                    var boneWorldPos = Vector3.Transform(bone.HeadPosition, Scene.ActiveObject.WorldTransform);
                    Vector3? boneAxis = _boneSelectTool?.AxisConstraint;
                    GizmoRenderer.Draw(Camera, boneWorldPos, boneAxis);
                }
            }
        }

        // Draw box select / circle select overlays
        if (ActiveTool == _boxSelectTool && _boxSelectTool.IsDragging)
        {
            SelectionRenderer.DrawBoxSelectRect(gd, _boxSelectTool.BoxStart, _boxSelectTool.BoxEnd);
        }
        if (ActiveTool == _circleSelectTool && _circleSelectTool.IsActive)
        {
            SelectionRenderer.DrawCircleSelectPreview(gd, _circleSelectTool.CircleCenter, _circleSelectTool.CircleRadius);
        }

        ViewportPanel.End(gd);
    }

    /// <summary>
    /// Apply the currently selected palette color to the appropriate faces.
    /// In Object mode: paints all faces of the active object.
    /// In Edit/Face mode: paints only the selected faces.
    /// </summary>
    public void ApplyPaletteColor()
    {
        if (!PalettePanel.HasSelection)
        {
            PalettePanel.StatusMessage = "No color selected.";
            return;
        }

        var active = Scene.ActiveObject;
        if (active?.Mesh == null)
        {
            PalettePanel.StatusMessage = "No object selected.";
            return;
        }

        var mesh = active.Mesh;
        var color = new Color(
            PalettePanel.SelectedColor.R,
            PalettePanel.SelectedColor.G,
            PalettePanel.SelectedColor.B,
            PalettePanel.SelectedColor.A);
        var paletteUV = new Vector2(PalettePanel.SelectedPaletteUV.X, PalettePanel.SelectedPaletteUV.Y);

        List<Face> targetFaces;

        if (CurrentMode == EditorMode.Object)
        {
            // Object mode: paint all faces
            targetFaces = new List<Face>(mesh.Faces);
        }
        else if (CurrentMode == EditorMode.Edit && CurrentEditMode == EditMode.Face)
        {
            // Face mode: paint selected faces
            targetFaces = new List<Face>(SelectionManager.GetSelectedFaces(mesh));
        }
        else
        {
            PalettePanel.StatusMessage = "Switch to Object or Face mode.";
            return;
        }

        if (targetFaces.Count == 0)
        {
            PalettePanel.StatusMessage = "No faces to paint.";
            return;
        }

        var cmd = new PaintCommand(mesh, targetFaces, color, paletteUV);
        CommandStack.Execute(cmd);
        MeshRenderer.RebuildBuffers(active);
        PalettePanel.StatusMessage = $"Painted {targetFaces.Count} face(s).";
    }

    public void Dispose()
    {
        GizmoRenderer?.Dispose();
        BoneRenderer?.Dispose();
        WeightOverlayRenderer?.Dispose();
        SelectionRenderer?.Dispose();
        MeshRenderer?.Dispose();
        PaletteManager?.Dispose();
        GridRenderer?.Dispose();
        ViewportPanel?.Dispose();
    }
}
