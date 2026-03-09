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
    private int _screenshotCounter;
    private Texture2D _screenshotTexture;

    // Auth token for bearer authentication
    private readonly string _authToken = Guid.NewGuid().ToString("N");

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
        Console.WriteLine($"[DebugServer] Auth token: {_authToken}");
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

                // S2: Bearer token authentication
                var authHeader = context.Request.Headers["Authorization"];
                if (authHeader != $"Bearer {_authToken}")
                {
                    SendJsonResponse(context, 401, new { error = "Unauthorized" });
                    continue;
                }

                switch (path)
                {
                    case "/screenshot" when method == "GET":
                        lock (_screenshotLock)
                        {
                            if (_pendingScreenshotContext != null)
                            {
                                SendJsonResponse(context, 429, new { error = "Screenshot already pending" });
                                break;
                            }
                            _pendingScreenshotContext = context;
                            _screenshotRequested = true;
                        }
                        break;

                    case "/command" when method == "POST":
                        HandleCommandRequest(context);
                        break;

                    case "/status" when method == "GET":
                        // Status is filled on game thread, queue it like a command
                        if (_commandQueue.Count >= 100)
                        {
                            SendJsonResponse(context, 429, new { error = "Too many pending commands" });
                            break;
                        }
                        _commandQueue.Enqueue(new PendingCommand("__status", null, context));
                        break;

                    case "/status/full" when method == "GET":
                        if (_commandQueue.Count >= 100)
                        {
                            SendJsonResponse(context, 429, new { error = "Too many pending commands" });
                            break;
                        }
                        // Parse query params and pass as args
                        var queryArgs = new Dictionary<string, System.Text.Json.JsonElement>();
                        var query = context.Request.QueryString;
                        if (query["object"] != null)
                            queryArgs["object"] = System.Text.Json.JsonDocument.Parse($"\"{query["object"]}\"").RootElement.Clone();
                        if (query["selection"] != null)
                            queryArgs["selection"] = System.Text.Json.JsonDocument.Parse($"\"{query["selection"]}\"").RootElement.Clone();
                        _commandQueue.Enqueue(new PendingCommand("__status_full", queryArgs.Count > 0 ? queryArgs : null, context));
                        break;

                    case "/commands" when method == "GET":
                        SendCommandList(context);
                        break;

                    default:
                        SendJsonResponse(context, 404, new { error = "Not found", routes = new[]
                        {
                            "GET /screenshot", "POST /command", "GET /status", "GET /status/full", "GET /commands"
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
            const int MaxBodySize = 64 * 1024;
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var buffer = new char[MaxBodySize + 1];
            int charsRead = reader.Read(buffer, 0, buffer.Length);
            if (charsRead > MaxBodySize)
            {
                SendJsonResponse(context, 413, new { error = "Request body too large" });
                return;
            }
            var body = new string(buffer, 0, charsRead);

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            var command = root.GetProperty("command").GetString() ?? "";
            Dictionary<string, JsonElement> args = null;
            if (root.TryGetProperty("args", out var argsEl) && argsEl.ValueKind == JsonValueKind.Object)
            {
                args = new Dictionary<string, JsonElement>();
                foreach (var prop in argsEl.EnumerateObject())
                    args[prop.Name] = prop.Value.Clone();
            }

            if (_commandQueue.Count >= 100)
            {
                SendJsonResponse(context, 429, new { error = "Too many pending commands" });
                return;
            }
            _commandQueue.Enqueue(new PendingCommand(command, args, context));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Debug server error: {ex}");
            SendJsonResponse(context, 400, new { error = "Invalid request body" });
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
            else if (pending.Command == "__status_full")
            {
                string filterObj = null;
                bool selOnly = false;
                if (pending.Args != null)
                {
                    if (pending.Args.TryGetValue("object", out var objEl) && objEl.ValueKind == System.Text.Json.JsonValueKind.String)
                        filterObj = objEl.GetString();
                    if (pending.Args.TryGetValue("selection", out var selEl) && selEl.ValueKind == System.Text.Json.JsonValueKind.String)
                        selOnly = selEl.GetString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
                }
                var status = RemoteCommandHandler.GetFullStatus(editorState, filterObj, selOnly);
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

    /// <summary>
    /// Call at the START of Draw. When a screenshot is requested, sets a flag
    /// so EndCapture knows to read back the backbuffer.
    /// </summary>
    public void BeginCapture()
    {
        // Nothing to set up — we read the backbuffer after rendering
    }

    /// <summary>
    /// Call at the END of Draw, after all rendering (including ImGui) has been
    /// flushed to the backbuffer. Reads back the backbuffer pixels and sends PNG.
    /// </summary>
    public void EndCapture(SpriteBatch spriteBatch)
    {
        if (!_screenshotRequested) return;
        _screenshotRequested = false;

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
                int w = _graphicsDevice.PresentationParameters.BackBufferWidth;
                int h = _graphicsDevice.PresentationParameters.BackBufferHeight;

                // Read the backbuffer into a Texture2D
                var colorData = new Color[w * h];
                _graphicsDevice.GetBackBufferData(colorData);

                if (_screenshotTexture == null || _screenshotTexture.Width != w || _screenshotTexture.Height != h)
                {
                    _screenshotTexture?.Dispose();
                    _screenshotTexture = new Texture2D(_graphicsDevice, w, h);
                }

                _screenshotTexture.SetData(colorData);

                using var ms = new MemoryStream();
                _screenshotTexture.SaveAsPng(ms, w, h);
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
