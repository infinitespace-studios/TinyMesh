using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TinyMesh.Debug;

/// <summary>
/// HTTP debug server for remote control of TinyMesh.
/// Routes:
///   GET  /screenshot          — capture and return PNG of the current frame
///   POST /command             — execute a command (JSON body: {"command":"...", "args":{...}})
///   GET  /status              — return editor state as JSON
///   GET  /commands            — list available commands
/// </summary>
public class DebugServer : IDisposable
{
    private readonly HttpListener _listener;
    private Thread _listenerThread;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly int _port;

    // Screenshot state
    private volatile bool _screenshotRequested;
    private volatile bool _running;
    private HttpListenerContext _pendingScreenshotContext;
    private readonly object _screenshotLock = new();
    private RenderTarget2D _captureTarget;
    private int _screenshotCounter;

    // Command queue — filled by HTTP thread, drained by game thread
    private readonly ConcurrentQueue<PendingCommand> _commandQueue = new();

    public bool IsScreenshotRequested => _screenshotRequested;

    public DebugServer(GraphicsDevice graphicsDevice, int port = 9823)
    {
        _graphicsDevice = graphicsDevice;
        _port = port;

        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://localhost:{_port}/");
    }

    public void Start()
    {
        _running = true;
        _listener.Start();
        _listenerThread = new Thread(ListenLoop) { IsBackground = true, Name = "DebugServer" };
        _listenerThread.Start();
        Console.WriteLine($"[DebugServer] Listening on http://localhost:{_port}/");
        Console.WriteLine($"[DebugServer]   GET  /screenshot  — capture PNG");
        Console.WriteLine($"[DebugServer]   POST /command     — execute command");
        Console.WriteLine($"[DebugServer]   GET  /status      — editor state JSON");
        Console.WriteLine($"[DebugServer]   GET  /commands    — list commands");
    }

    private void ListenLoop()
    {
        while (_running)
        {
            try
            {
                var context = _listener.GetContext();
                var path = context.Request.Url?.AbsolutePath ?? "";
                var method = context.Request.HttpMethod;

                switch (path)
                {
                    case "/screenshot" when method == "GET":
                        lock (_screenshotLock)
                        {
                            _pendingScreenshotContext = context;
                            _screenshotRequested = true;
                        }
                        break;

                    case "/command" when method == "POST":
                        HandleCommandRequest(context);
                        break;

                    case "/status" when method == "GET":
                        // Status is filled on game thread, queue it like a command
                        _commandQueue.Enqueue(new PendingCommand("__status", null, context));
                        break;

                    case "/commands" when method == "GET":
                        SendCommandList(context);
                        break;

                    default:
                        SendJsonResponse(context, 404, new { error = "Not found", routes = new[]
                        {
                            "GET /screenshot", "POST /command", "GET /status", "GET /commands"
                        }});
                        break;
                }
            }
            catch (HttpListenerException) when (!_running) { break; }
            catch (ObjectDisposedException) { break; }
        }
    }

    private void HandleCommandRequest(HttpListenerContext context)
    {
        try
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var body = reader.ReadToEnd();
            var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            var command = root.GetProperty("command").GetString() ?? "";
            Dictionary<string, JsonElement> args = null;
            if (root.TryGetProperty("args", out var argsEl) && argsEl.ValueKind == JsonValueKind.Object)
            {
                args = new Dictionary<string, JsonElement>();
                foreach (var prop in argsEl.EnumerateObject())
                    args[prop.Name] = prop.Value.Clone();
            }

            _commandQueue.Enqueue(new PendingCommand(command, args, context));
        }
        catch (Exception ex)
        {
            SendJsonResponse(context, 400, new { error = "Invalid JSON", detail = ex.Message });
        }
    }

    private static void SendCommandList(HttpListenerContext context)
    {
        SendJsonResponse(context, 200, new { commands = RemoteCommandHandler.GetCommandDescriptions() });
    }

    /// <summary>
    /// Call from Update() on the game thread to execute queued commands.
    /// </summary>
    public void ProcessCommands(Editor.EditorState editorState)
    {
        while (_commandQueue.TryDequeue(out var pending))
        {
            if (pending.Command == "__status")
            {
                var status = RemoteCommandHandler.GetStatus(editorState);
                SendJsonResponse(pending.Context, 200, status);
            }
            else
            {
                var result = RemoteCommandHandler.Execute(editorState, pending.Command, pending.Args);
                SendJsonResponse(pending.Context, result.Success ? 200 : 400, result);
            }
        }
    }

    #region Screenshot capture

    public void BeginCapture()
    {
        if (!_screenshotRequested) return;

        int w = _graphicsDevice.PresentationParameters.BackBufferWidth;
        int h = _graphicsDevice.PresentationParameters.BackBufferHeight;

        if (_captureTarget == null || _captureTarget.Width != w || _captureTarget.Height != h)
        {
            _captureTarget?.Dispose();
            _captureTarget = new RenderTarget2D(_graphicsDevice, w, h,
                false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        }

        _graphicsDevice.SetRenderTarget(_captureTarget);
    }

    public void EndCapture(SpriteBatch spriteBatch)
    {
        if (!_screenshotRequested) return;
        _screenshotRequested = false;

        _graphicsDevice.SetRenderTarget(null);

        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);
        spriteBatch.Draw(_captureTarget, _captureTarget.Bounds, Color.White);
        spriteBatch.End();

        _screenshotCounter++;
        HttpListenerContext ctx;
        lock (_screenshotLock)
        {
            ctx = _pendingScreenshotContext;
            _pendingScreenshotContext = null;
        }

        if (ctx != null)
        {
            try
            {
                using var ms = new MemoryStream();
                _captureTarget.SaveAsPng(ms, _captureTarget.Width, _captureTarget.Height);
                var pngBytes = ms.ToArray();

                ctx.Response.ContentType = "image/png";
                ctx.Response.ContentLength64 = pngBytes.Length;
                ctx.Response.Headers.Add("X-Screenshot-Number", _screenshotCounter.ToString());
                ctx.Response.OutputStream.Write(pngBytes, 0, pngBytes.Length);
                ctx.Response.Close();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[DebugServer] Screenshot error: {ex.Message}");
                try { ctx.Response.StatusCode = 500; ctx.Response.Close(); } catch { }
            }
        }
    }

    #endregion

    internal static void SendJsonResponse(HttpListenerContext context, int statusCode, object data)
    {
        try
        {
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = false });
            var bytes = Encoding.UTF8.GetBytes(json);
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            context.Response.ContentLength64 = bytes.Length;
            context.Response.OutputStream.Write(bytes, 0, bytes.Length);
            context.Response.Close();
        }
        catch { try { context.Response.Close(); } catch { } }
    }

    public void Dispose()
    {
        _running = false;
        _listener.Stop();
        _listener.Close();
        _captureTarget?.Dispose();
    }
}

internal class PendingCommand
{
    public string Command { get; }
    public Dictionary<string, JsonElement> Args { get; }
    public HttpListenerContext Context { get; }

    public PendingCommand(string command, Dictionary<string, JsonElement> args, HttpListenerContext context)
    {
        Command = command;
        Args = args;
        Context = context;
    }
}
