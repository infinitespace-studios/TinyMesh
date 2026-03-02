using System;
using System.IO;
using System.Numerics;
using ImGuiNET;

namespace TinyMesh.UI.Dialogs;

/// <summary>
/// Simple ImGui-based file dialog for open/save/export operations.
/// Uses a path text input with directory listing.
/// </summary>
public class FileDialog
{
    public enum DialogMode { Open, Save, Export }

    private bool _isOpen;
    private DialogMode _mode;
    private string _title = "";
    private string _currentPath = "";
    private string _filter = "";
    private string _defaultExtension = "";
    private Action<string> _onConfirm;
    private string[] _entries = Array.Empty<string>();
    private string _selectedEntry = "";
    private string _filenameInput = "";

    public bool IsOpen => _isOpen;

    public void OpenDialog(DialogMode mode, string title, string filter, string defaultExtension, Action<string> onConfirm)
    {
        _mode = mode;
        _title = title;
        _filter = filter;
        _defaultExtension = defaultExtension;
        _onConfirm = onConfirm;
        _isOpen = true;

        // Start in user's home or current directory
        _currentPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(_currentPath))
            _currentPath = Directory.GetCurrentDirectory();

        _selectedEntry = "";
        _filenameInput = "";
        RefreshEntries();
    }

    public void Render()
    {
        if (!_isOpen) return;

        ImGui.SetNextWindowSize(new Vector2(500, 400), ImGuiCond.FirstUseEver);
        if (!ImGui.Begin(_title, ref _isOpen, ImGuiWindowFlags.NoCollapse))
        {
            ImGui.End();
            return;
        }

        // Current directory display
        ImGui.Text("Location:");
        ImGui.SameLine();
        string displayPath = _currentPath;
        if (ImGui.InputText("##path", ref displayPath, 512, ImGuiInputTextFlags.EnterReturnsTrue))
        {
            if (Directory.Exists(displayPath))
            {
                _currentPath = displayPath;
                RefreshEntries();
            }
        }

        // Parent directory button
        if (ImGui.Button("Up"))
        {
            var parent = Directory.GetParent(_currentPath);
            if (parent != null)
            {
                _currentPath = parent.FullName;
                _selectedEntry = "";
                RefreshEntries();
            }
        }

        ImGui.Separator();

        // File/directory listing
        ImGui.BeginChild("FileList", new Vector2(0, -60), true);
        foreach (var entry in _entries)
        {
            bool isDir = entry.EndsWith(Path.DirectorySeparatorChar.ToString());
            string display = isDir ? $"[DIR] {Path.GetFileName(entry.TrimEnd(Path.DirectorySeparatorChar))}" : Path.GetFileName(entry);

            bool isSelected = _selectedEntry == entry;
            if (ImGui.Selectable(display, isSelected, ImGuiSelectableFlags.AllowDoubleClick))
            {
                _selectedEntry = entry;
                if (!isDir)
                    _filenameInput = Path.GetFileName(entry);
                if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                {
                    if (isDir)
                    {
                        _currentPath = entry.TrimEnd(Path.DirectorySeparatorChar);
                        _selectedEntry = "";
                        RefreshEntries();
                    }
                    else
                    {
                        Confirm(entry);
                    }
                }
            }
        }
        ImGui.EndChild();

        // Filename input for save/export
        if (_mode == DialogMode.Save || _mode == DialogMode.Export)
        {
            ImGui.Text("Filename:");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 140);
            if (ImGui.InputText("##filename", ref _filenameInput, 256, ImGuiInputTextFlags.EnterReturnsTrue))
            {
                if (!string.IsNullOrWhiteSpace(_filenameInput))
                {
                    var fullPath = Path.Combine(_currentPath, _filenameInput);
                    if (!Path.HasExtension(fullPath) && !string.IsNullOrEmpty(_defaultExtension))
                        fullPath += _defaultExtension;
                    Confirm(fullPath);
                }
            }

            ImGui.SameLine();
            if (ImGui.Button("Save"))
            {
                if (!string.IsNullOrWhiteSpace(_filenameInput))
                {
                    var fullPath = Path.Combine(_currentPath, _filenameInput);
                    if (!Path.HasExtension(fullPath) && !string.IsNullOrEmpty(_defaultExtension))
                        fullPath += _defaultExtension;
                    Confirm(fullPath);
                }
            }
        }
        else
        {
            // Open mode - confirm button
            bool canOpen = !string.IsNullOrEmpty(_selectedEntry) && !_selectedEntry.EndsWith(Path.DirectorySeparatorChar.ToString());
            if (!canOpen) ImGui.BeginDisabled();
            if (ImGui.Button("Open"))
            {
                Confirm(_selectedEntry);
            }
            if (!canOpen) ImGui.EndDisabled();
        }

        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            _isOpen = false;
        }

        ImGui.SameLine();
        ImGui.TextColored(Theme.TextMuted, _filter);

        ImGui.End();
    }

    private void Confirm(string path)
    {
        _isOpen = false;
        _onConfirm?.Invoke(path);
    }

    private void RefreshEntries()
    {
        try
        {
            var entries = new System.Collections.Generic.List<string>();

            // Directories first
            foreach (var dir in Directory.GetDirectories(_currentPath))
            {
                entries.Add(dir + Path.DirectorySeparatorChar);
            }

            // Filter files
            if (!string.IsNullOrEmpty(_filter))
            {
                foreach (var pattern in _filter.Split('|'))
                {
                    var trimmed = pattern.Trim();
                    if (!string.IsNullOrEmpty(trimmed))
                    {
                        foreach (var file in Directory.GetFiles(_currentPath, trimmed))
                            entries.Add(file);
                    }
                }
            }
            else
            {
                foreach (var file in Directory.GetFiles(_currentPath))
                    entries.Add(file);
            }

            _entries = entries.ToArray();
        }
        catch
        {
            _entries = Array.Empty<string>();
        }
    }
}
