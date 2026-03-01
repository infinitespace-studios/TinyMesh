using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework.Input;

namespace TinyMesh.Input;

/// <summary>
/// Configurable keyboard and gamepad keybinds with JSON save/load.
/// </summary>
public class KeyBindConfig
{
    public Dictionary<string, Keys> KeyboardBindings { get; set; } = new();
    public Dictionary<string, Buttons> GamepadBindings { get; set; } = new();

    public KeyBindConfig()
    {
        SetDefaults();
    }

    public void SetDefaults()
    {
        // Keyboard defaults (Blender-inspired)
        KeyboardBindings = new Dictionary<string, Keys>
        {
            ["Grab"]         = Keys.G,
            ["Rotate"]       = Keys.R,
            ["Scale"]        = Keys.S,
            ["Extrude"]      = Keys.E,
            ["Delete"]       = Keys.X,
            ["SelectAll"]    = Keys.A,
            ["DeselectAll"]  = Keys.A,  // Alt+A in practice
            ["ToggleMode"]   = Keys.Tab,
            ["VertexMode"]   = Keys.D1,
            ["EdgeMode"]     = Keys.D2,
            ["FaceMode"]     = Keys.D3,
            ["Undo"]         = Keys.Z,  // Ctrl+Z in practice
            ["Redo"]         = Keys.Z,  // Ctrl+Shift+Z in practice
            ["Confirm"]      = Keys.Enter,
            ["Cancel"]       = Keys.Escape,
        };

        // Gamepad defaults
        GamepadBindings = new Dictionary<string, Buttons>
        {
            ["Confirm"]      = Buttons.A,
            ["Cancel"]       = Buttons.B,
            ["Extrude"]      = Buttons.X,
            ["Delete"]       = Buttons.Y,
            ["ToggleMode"]   = Buttons.Start,
            ["DeselectAll"]  = Buttons.Back,
            ["VertexMode"]   = Buttons.DPadLeft,
            ["EdgeMode"]     = Buttons.DPadUp,
            ["FaceMode"]     = Buttons.DPadRight,
            ["Grab"]         = Buttons.DPadDown,
            ["SelectAll"]    = Buttons.LeftShoulder,
        };
    }

    public void SaveToFile(string path)
    {
        var data = new SerializableBindings
        {
            Keyboard = ConvertKeysToStrings(KeyboardBindings),
            Gamepad = ConvertButtonsToStrings(GamepadBindings)
        };

        var options = new JsonSerializerOptions { WriteIndented = true };
        string json = JsonSerializer.Serialize(data, options);
        File.WriteAllText(path, json);
    }

    public void LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return;

        string json = File.ReadAllText(path);
        var data = JsonSerializer.Deserialize<SerializableBindings>(json);
        if (data == null) return;

        if (data.Keyboard != null)
            KeyboardBindings = ConvertStringsToKeys(data.Keyboard);
        if (data.Gamepad != null)
            GamepadBindings = ConvertStringsToButtons(data.Gamepad);
    }

    private static Dictionary<string, string> ConvertKeysToStrings(Dictionary<string, Keys> bindings)
    {
        var result = new Dictionary<string, string>();
        foreach (var kvp in bindings)
            result[kvp.Key] = kvp.Value.ToString();
        return result;
    }

    private static Dictionary<string, string> ConvertButtonsToStrings(Dictionary<string, Buttons> bindings)
    {
        var result = new Dictionary<string, string>();
        foreach (var kvp in bindings)
            result[kvp.Key] = kvp.Value.ToString();
        return result;
    }

    private static Dictionary<string, Keys> ConvertStringsToKeys(Dictionary<string, string> strings)
    {
        var result = new Dictionary<string, Keys>();
        foreach (var kvp in strings)
        {
            if (System.Enum.TryParse<Keys>(kvp.Value, out var key))
                result[kvp.Key] = key;
        }
        return result;
    }

    private static Dictionary<string, Buttons> ConvertStringsToButtons(Dictionary<string, string> strings)
    {
        var result = new Dictionary<string, Buttons>();
        foreach (var kvp in strings)
        {
            if (System.Enum.TryParse<Buttons>(kvp.Value, out var button))
                result[kvp.Key] = button;
        }
        return result;
    }

    private class SerializableBindings
    {
        public Dictionary<string, string> Keyboard { get; set; }
        public Dictionary<string, string> Gamepad { get; set; }
    }
}
