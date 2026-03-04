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

    // Pre-allocated graph array to avoid per-frame allocation
    private readonly float[] _graphArray = new float[BufferSize];

    // Cached display strings
    private int _lastFpsTenths = int.MinValue;
    private string _cachedFpsStr = "";
    private int _lastAvgTenths = int.MinValue;
    private int _lastMinTenths = int.MinValue;
    private int _lastMaxTenths = int.MinValue;
    private string _cachedStatsStr = "";
    private int _lastDrawCalls = -1;
    private string _cachedDrawCallStr = "";
    private int _lastVertCount = -1;
    private string _cachedVertStr = "";
    private int _lastMemTenths = -1;
    private string _cachedMemStr = "";

    // GC memory query throttle (~500ms)
    private float _gcQueryTimer;
    private const float GcQueryInterval = 0.5f;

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

        int fpsTenths = (int)(_currentFps * 10);
        if (fpsTenths != _lastFpsTenths) { _lastFpsTenths = fpsTenths; _cachedFpsStr = $"FPS: {_currentFps:F1}"; }
        ImGui.Text(_cachedFpsStr);

        int avgT = (int)(_averageFps * 10), minT = (int)(_minFps * 10), maxT = (int)(_maxFps * 10);
        if (avgT != _lastAvgTenths || minT != _lastMinTenths || maxT != _lastMaxTenths)
        {
            _lastAvgTenths = avgT; _lastMinTenths = minT; _lastMaxTenths = maxT;
            _cachedStatsStr = $"Avg: {_averageFps:F1}  Min: {_minFps:F1}  Max: {_maxFps:F1}";
        }
        ImGui.Text(_cachedStatsStr);
        ImGui.Separator();

        // Frame time graph
        int count = _bufferFull ? BufferSize : _frameIndex;
        if (count > 0)
        {
            // Build ordered array from circular buffer (reuse pre-allocated array)
            if (_bufferFull)
            {
                int start = _frameIndex;
                for (int i = 0; i < BufferSize; i++)
                    _graphArray[i] = _frameTimes[(start + i) % BufferSize];
            }
            else
            {
                Array.Copy(_frameTimes, _graphArray, count);
            }

            ImGui.PlotLines("Frame ms", ref _graphArray[0], count, 0, null, 0f, 50f,
                new NumVector2(ImGui.GetContentRegionAvail().X, 60));
        }

        ImGui.Separator();
        if (DrawCallCount != _lastDrawCalls) { _lastDrawCalls = DrawCallCount; _cachedDrawCallStr = $"Draw calls: {DrawCallCount}"; }
        ImGui.Text(_cachedDrawCallStr);
        if (VertexCount != _lastVertCount) { _lastVertCount = VertexCount; _cachedVertStr = $"Vertices: {VertexCount}"; }
        ImGui.Text(_cachedVertStr);

        // Throttle GC.GetTotalMemory to once per ~500ms
        _gcQueryTimer += ImGui.GetIO().DeltaTime;
        if (_gcQueryTimer >= GcQueryInterval)
        {
            _gcQueryTimer = 0f;
            long memBytes = GC.GetTotalMemory(false);
            float memMB = memBytes / (1024f * 1024f);
            int memTenths = (int)(memMB * 10);
            if (memTenths != _lastMemTenths) { _lastMemTenths = memTenths; _cachedMemStr = $"Memory: {memMB:F1} MB"; }
        }
        ImGui.Text(_cachedMemStr);

        ImGui.End();
    }
}
