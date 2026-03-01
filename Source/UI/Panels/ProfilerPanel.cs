using System;
using Microsoft.Xna.Framework;
using ImGuiNET;

using NumVector2 = System.Numerics.Vector2;

namespace TinyMesh.UI.Panels;

/// <summary>
/// Built-in profiler panel showing FPS, frame time graph, and memory usage.
/// </summary>
public class ProfilerPanel
{
    private const int BufferSize = 120;
    private readonly float[] _frameTimes = new float[BufferSize];
    private int _frameIndex;
    private bool _bufferFull;

    // Stats over last 2 seconds
    private float _statsTimer;
    private float _currentFps;
    private float _averageFps;
    private float _minFps = float.MaxValue;
    private float _maxFps;
    private int _frameCount;
    private float _frameTimeAccum;
    private const float StatsInterval = 2.0f;

    // Placeholder counters (set externally)
    public int DrawCallCount { get; set; }
    public int VertexCount { get; set; }

    public void Update(GameTime gameTime)
    {
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (dt <= 0f) dt = 0.0001f;

        float frameTimeMs = dt * 1000f;
        _frameTimes[_frameIndex] = frameTimeMs;
        _frameIndex = (_frameIndex + 1) % BufferSize;
        if (_frameIndex == 0) _bufferFull = true;

        float fps = 1f / dt;
        _currentFps = fps;
        _frameCount++;
        _frameTimeAccum += dt;

        _statsTimer += dt;
        if (_statsTimer >= StatsInterval)
        {
            _averageFps = _frameCount / _frameTimeAccum;
            _minFps = MathF.Min(_minFps, fps);
            _maxFps = MathF.Max(_maxFps, fps);

            // Reset for next interval
            _statsTimer = 0f;
            _frameCount = 0;
            _frameTimeAccum = 0f;
            _minFps = fps;
            _maxFps = fps;
        }
        else
        {
            _minFps = MathF.Min(_minFps, fps);
            _maxFps = MathF.Max(_maxFps, fps);
        }
    }

    public void Render()
    {
        ImGui.Begin("Profiler");

        ImGui.Text($"FPS: {_currentFps:F1}");
        ImGui.Text($"Avg: {_averageFps:F1}  Min: {_minFps:F1}  Max: {_maxFps:F1}");
        ImGui.Separator();

        // Frame time graph
        int count = _bufferFull ? BufferSize : _frameIndex;
        if (count > 0)
        {
            // Build ordered array from circular buffer
            float[] ordered = new float[count];
            if (_bufferFull)
            {
                int start = _frameIndex;
                for (int i = 0; i < BufferSize; i++)
                    ordered[i] = _frameTimes[(start + i) % BufferSize];
            }
            else
            {
                Array.Copy(_frameTimes, ordered, count);
            }

            ImGui.PlotLines("Frame ms", ref ordered[0], count, 0, null, 0f, 50f,
                new NumVector2(ImGui.GetContentRegionAvail().X, 60));
        }

        ImGui.Separator();
        ImGui.Text($"Draw calls: {DrawCallCount}");
        ImGui.Text($"Vertices: {VertexCount}");

        long memBytes = GC.GetTotalMemory(false);
        float memMB = memBytes / (1024f * 1024f);
        ImGui.Text($"Memory: {memMB:F1} MB");

        ImGui.End();
    }
}
