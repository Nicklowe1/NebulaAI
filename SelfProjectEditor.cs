using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CrazyGamesBot
{
    public class SelfProjectEditor
    {
        private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase) { ".cs", ".csproj", ".json", ".html", ".js", ".css", ".md" };
        private readonly string _root;
        public SelfProjectEditor() => _root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
        public string List() => "Project files:\n" + string.Join("\n", Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Where(IsAllowed).Select(x => Path.GetRelativePath(_root, x)).Take(80));
        public string Read(string relative) { if (!TryPath(relative, out var path, out var error)) return error; string text = File.ReadAllText(path); return text.Length > 7000 ? text[..7000] + "\n…truncated" : text; }
        public string Replace(string args)
        {
            var parts = args.Split('|', 3, StringSplitOptions.TrimEntries);
            if (parts.Length != 3) return "Usage: !code replace <file> | <exact old text> | <new text>";
            if (!TryPath(parts[0], out var path, out var error)) return error;
            string original = File.ReadAllText(path); int position = original.IndexOf(parts[1], StringComparison.Ordinal);
            if (position < 0) return "Exact text was not found. Use !code read <file> first.";
            if (original.IndexOf(parts[1], position + parts[1].Length, StringComparison.Ordinal) >= 0) return "That text occurs more than once; use a longer unique section.";
            string backups = Path.Combine(_root, ".nebula-backups"); Directory.CreateDirectory(backups);
            File.Copy(path, Path.Combine(backups, DateTime.Now.ToString("yyyyMMdd-HHmmss-") + Path.GetFileName(path) + ".bak"));
            File.WriteAllText(path, original.Replace(parts[1], parts[2], StringComparison.Ordinal));
            return "Saved " + parts[0] + " with an automatic backup. Restart Nebula or use dotnet watch to apply it.";
        }
        private bool TryPath(string relative, out string path, out string error)
        {
            path = ""; error = ""; if (Path.IsPathRooted(relative) || relative.Contains("..")) { error = "Only project-relative paths are allowed."; return false; }
            path = Path.GetFullPath(Path.Combine(_root, relative)); if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path) || !IsAllowed(path)) { error = "That editable project file was not found."; return false; } return true;
        }
        private static bool IsAllowed(string path) => Allowed.Contains(Path.GetExtension(path)) && !path.Contains("\\bin\\", StringComparison.OrdinalIgnoreCase) && !path.Contains("\\obj\\", StringComparison.OrdinalIgnoreCase) && !path.Contains(".nebula-backups", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(path).Equals("Config.cs", StringComparison.OrdinalIgnoreCase);
    }
}
