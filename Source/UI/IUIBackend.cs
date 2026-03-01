using System;
using Microsoft.Xna.Framework;

namespace TinyMesh.UI;

/// <summary>
/// Abstraction over the immediate-mode UI toolkit (e.g. ImGui).
/// Implementations own the full lifecycle: initialization, per-frame
/// begin/end calls, and input-capture queries. Individual widget calls
/// are intentionally left to the concrete backend so the interface
/// stays thin and toolkit-agnostic.
/// </summary>
public interface IUIBackend : IDisposable
{
    /// <summary>
    /// Initializes the UI backend, binding it to the given <see cref="Game"/> instance.
    /// Call once during application startup.
    /// </summary>
    void Initialize(Game game);

    /// <summary>
    /// Begins a new UI frame. Must be called once per frame before any UI
    /// drawing commands.
    /// </summary>
    void BeginFrame(GameTime gameTime);

    /// <summary>
    /// Ends the current UI frame, flushing all accumulated draw data to the
    /// graphics device.
    /// </summary>
    void EndFrame();

    /// <summary>
    /// Indicates whether the UI wants to capture keyboard input, preventing
    /// it from reaching the rest of the application.
    /// </summary>
    bool WantsCaptureKeyboard { get; }

    /// <summary>
    /// Indicates whether the UI wants to capture mouse input, preventing
    /// it from reaching the rest of the application.
    /// </summary>
    bool WantsCaptureMouse { get; }
}
