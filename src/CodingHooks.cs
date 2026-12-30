// OpenPet — opt-in, user-scoped command hooks. No policy, trust or project edits.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPet
{
    public static class CodingHooks
    {
        static readonly string[] Codex = {
            "UserPromptSubmit", "PreToolUse", "PermissionRequest", "PostToolUse",
            "Stop", "Interrupt", "SessionEnd", "PreModelRequest"
        };
        static readonly string[] Claude = {
            "UserPromptSubmit", "PreToolUse", "PermissionRequest", "PostToolUse",
            "Stop", "Interrupt", "SessionEnd", "PostToolUseFailure", "StopFailure",
            "Notification", "Elicitation", "ElicitationResult"
        };
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        const string PsPrefix = "if (Test-Path -LiteralPath '";
        const string PsMiddle = "' -PathType Leaf) { & '";

        public static string ConfigPath(string agent)
        {
            if (agent != "codex" && agent != "claude") throw new ArgumentException("Unknown agent.");
            bool codex = agent == "codex";
            string home = Environment.GetEnvironmentVariable(codex ? "CODEX_HOME" : "CLAUDE_CONFIG_DIR");
            if (String.IsNullOrWhiteSpace(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                    codex ? ".codex" : ".claude");
            if (!Regex.IsMatch(home, @"^[A-Za-z]:[\\/]"))
                throw new IOException("Set an absolute local path for the agent configuration.");
            return Path.Combine(Path.GetFullPath(home), codex ? "hooks.json" : "settings.json");
        }

        // Codex uses the session shell. Target native Windows PowerShell 5.1 / PowerShell 7.
        // Inherit stdin directly. The output pipeline makes PowerShell wait even for a
        // GUI-subsystem executable, and ensures the observer can't emit a decision.
        static string Group(string agent, string ev, string exe)
        {
            string command;
            if (agent == "codex") {
                string path = exe.Replace("'", "''");
                string line = PsPrefix + path + PsMiddle + path + "' --hook codex | Out-Null }";
                command = "\"command\":" + Quote(line);
            } else {
                // Exec form, no shell. If the optional observer is gone, never block a tool.
                command = "\"command\":" + Quote(exe) +
                    ",\"args\":[\"--hook\",\"claude\"],\"onFailure\":\"continue\"";
            }
            string matcher = ev == "Notification" ? "\"matcher\":\"permission_prompt\"," : "";
            return "{" + matcher + "\"hooks\":[{\"type\":\"command\"," + command + ",\"timeout\":3}]}";
        }

        // Only a group matching the exact schema we create is ours. Don't delete another
        // handler just because its command mentions OpenPet. Support moving OpenPet.exe.
        static string Owner(Json item, string agent, string ev)
        {
            var list = item.Get("hooks");
            if (list == null || list.Kind != '[' || list.Children.Count != 1) return null;
            var cmd = list.Children[0].Get("command");
            if (cmd == null || cmd.Value == null) return null;
            string path = cmd.Value;
            if (agent == "codex") {
                if (!path.StartsWith(PsPrefix, StringComparison.Ordinal)) return null;
                int end = path.IndexOf(PsMiddle, StringComparison.Ordinal);
                if (end < PsPrefix.Length) return null;
                path = path.Substring(PsPrefix.Length, end - PsPrefix.Length).Replace("''", "'");
            }
            if (!path.EndsWith(@"\OpenPet.exe", StringComparison.OrdinalIgnoreCase)) return null;
            return item.SameAs(Json.Parse(Group(agent, ev, path))) ? path : null;
        }

        public static bool IsInstalled(string agent)
        {
            try { return Inspect(agent) > 0; } catch { return false; }
        }
        public static string Status(string agent)
        {
            try {
                int count = Inspect(agent);
                if (count == 0) return "Not connected";
                if (count != (agent == "codex" ? Codex : Claude).Length) return "Partially configured";
                return agent == "codex" ? "Configured · no events yet" : "Configured · start a new session";
            } catch { return "Check the configuration file"; }
        }
        public static string Connect(string agent, string exePath) { return Change(agent, exePath, true); }
        public static string Disconnect(string agent, string exePath) { return Change(agent, exePath, false); }

        static Json Read(string target, out byte[] original)
        {
            original = null;
            string dir = Path.GetDirectoryName(target);
            if (Directory.Exists(dir) && (File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The configuration folder is a link. Update the settings manually.");
            if (!File.Exists(target)) return Json.Parse("{}");
            if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The configuration file is a link. Update the settings manually.");
            if (new FileInfo(target).Length > 4 * 1024 * 1024)
                throw new IOException("The configuration file exceeds 4 MB.");
            original = File.ReadAllBytes(target);
            string text = Utf8.GetString(original);
            Json root = Json.Parse(text.TrimStart('\uFEFF'));
            if (root.Kind != '{') throw new InvalidDataException("The configuration must be a JSON object.");
            Json hooks = root.Get("hooks");
            if (hooks != null && hooks.Kind != '{')
                throw new InvalidDataException("The hooks section must be a JSON object.");
            return root;
        }

        // A previous release may still be installed next to this one.
        // Count only our exact command groups; never rewrite third-party hooks.
        internal static bool NeedsUpdate(string agent, string exe)
        {
            int count = Inspect(agent, exe);
            return count != 0 && count != (agent == "codex" ? Codex : Claude).Length;
        }

        static int Inspect(string agent, string expectedPath = null)
        {
            byte[] ignored;
            var root = Read(ConfigPath(agent), out ignored);
            var hooks = root.Get("hooks");
            int count = 0;
            if (hooks != null) {
                foreach (var ev in agent == "codex" ? Codex : Claude) {
                    var list = hooks.Get(ev);
                    if (list == null || list.Kind != '[') continue;
                    bool found = false;
                    foreach (var group in list.Children) {
                        string path = Owner(group, agent, ev);
                        if (path == null) continue;
                        // A duplicate must not mask a missing event.
                        if (expectedPath != null && (found || !String.Equals(path, expectedPath, StringComparison.OrdinalIgnoreCase)))
                            return -1; // owned hooks need migration
                        found = true;
                        if (expectedPath == null) break;
                    }
                    if (found) count++;
                }
            }
            return count;
        }

        static string Change(string agent, string exePath, bool connect)
        {
            string target = ConfigPath(agent);
            string exe = Path.GetFullPath(exePath);
            if (connect && (!File.Exists(exe) || !Regex.IsMatch(exe, @"^[A-Za-z]:\\") ||
                 !exe.EndsWith(@"\OpenPet.exe", StringComparison.OrdinalIgnoreCase)))
                throw new IOException("Keep the name OpenPet.exe and place it in a permanent local folder.");
            if (connect && Regex.IsMatch(exe, @"[\x00-\x1f&|%$\u2018-\u201b\u2028\u2029]"))
                throw new IOException("Move OpenPet.exe to a folder without special characters in its path.");

            byte[] original;
            var root = Read(target, out original);
            var disabled = root.Get("disableAllHooks");
            if (connect && agent == "claude" && disabled != null && disabled.Raw == "true")
                throw new InvalidOperationException("Claude Code: disableAllHooks prevents integrations from running.");
            var hooks = root.Get("hooks");
            if (hooks == null) {
                if (!connect) return "Not connected.";
                hooks = root.Add("hooks", "{}");
            }
            foreach (var ev in agent == "codex" ? Codex : Claude) {
                var list = hooks.Get(ev);
                if (list == null) {
                    if (!connect) continue;
                    list = hooks.Add(ev, "[]");
                }
                if (list.Kind != '[')
                    throw new InvalidDataException("hooks." + ev + " must be an array.");
                bool present = false, removed = false;
                for (int i = list.Children.Count - 1; i >= 0; i--) {
                    string owner = Owner(list.Children[i], agent, ev);
                    if (owner == null) continue;
                    if (connect && !present && String.Equals(owner, exe, StringComparison.OrdinalIgnoreCase))
                        present = true;
                    else { list.Remove(list.Children[i]); removed = true; }
                }
                if (connect && !present) list.Add(null, Group(agent, ev, exe));
                if (removed && list.Children.Count == 0) hooks.Remove(list);
            }
            if (!root.Dirty) return connect ? "Already connected." : "Not connected.";
            if (hooks.Children.Count == 0) root.Remove(hooks);
            var output = root.Render(0) + Environment.NewLine;
            Json.Parse(output);
            Save(target, output, original);
            return !connect ? "Disconnected. Start a new session." : agent == "codex"
                ? "Connected. Restart Codex and approve the OpenPet entries in /hooks or Settings → Hooks."
                : "Connected. Start a new Claude Code session in a trusted project.";
        }

        static void Save(string target, string value, byte[] original)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string suffix = Guid.NewGuid().ToString("N");
            string temp = target + ".openpet-" + suffix + ".tmp";
            var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try {
                using (var stream = file) {
                    byte[] bytes = Utf8.GetBytes(value);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (original == null) { File.Move(temp, target); return; }
                byte[] current = File.ReadAllBytes(target);
                if (!System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(current, original))
                    throw new IOException("The configuration has changed. Try again.");
                string backup = target + ".openpet-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") +
                                "-" + suffix.Substring(0, 8) + ".bak";
                File.Replace(temp, target, backup);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        static string Quote(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s) {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32) b.Append("\\u").Append(((int)c).ToString("X4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        // Strict, bounded JSON editor. Preserve unchanged subtrees verbatim, including
        // numbers larger than Int64, escaped strings and date-like values. Reject
        // duplicate names and malformed JSON rather than silently losing settings.
        sealed class Json
        {
            public string Raw, Name, Value;
            public char Kind;
            public bool Dirty;
            Json parent;
            public List<Json> Children;
            public Json Get(string key)
            {
                return Kind == '{' ? Children.Find(delegate(Json n) { return n.Name == key; }) : null;
            }
            void Mark() { for (Json n = this; n != null; n = n.parent) n.Dirty = true; }
            public Json Add(string name, string data)
            {
                var n = Parse(data);
                n.Name = name; n.parent = this; Children.Add(n); Mark(); return n;
            }
            public void Remove(Json n) { Children.Remove(n); Mark(); }
            public bool SameAs(Json other)
            {
                if (other == null || Kind != other.Kind) return false;
                if (Kind == '"') return Value == other.Value;
                if (Children == null) return Raw == other.Raw;
                if (Children.Count != other.Children.Count) return false;
                int i = 0;
                foreach (Json n in Children)
                    if (!n.SameAs(Kind == '{' ? other.Get(n.Name) : other.Children[i++])) return false;
                return true;
            }
            public string Render(int level)
            {
                if (!Dirty) return Raw;
                char end = Kind == '{' ? '}' : ']';
                var b = new StringBuilder().Append(Kind);
                string pad = new string(' ', level * 2);
                for (int i = 0; i < Children.Count; i++) {
                    var n = Children[i];
                    if (i > 0) b.Append(',');
                    b.AppendLine().Append(pad).Append("  ");
                    if (n.Name != null) b.Append(Quote(n.Name)).Append(": ");
                    b.Append(n.Render(level + 1));
                }
                if (Children.Count > 0) b.AppendLine().Append(pad);
                return b.Append(end).ToString();
            }
            public static Json Parse(string s)
            {
                var p = new Parser(s);
                Json root = p.Read(null, 0);
                if (p.Peek() != '\0' || p.I != s.Length) throw p.Error();
                return root;
            }
            sealed class Parser
            {
                readonly string source;
                public int I;
                int nodes;
                static readonly Regex Atom = new Regex(@"\G(?:true|false|null|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)");
                public Parser(string text) { source = text; }
                public Exception Error() { return new InvalidDataException("Invalid JSON or duplicate key at position " + I + "."); }
                public char Peek()
                {
                    while (I < source.Length && " \t\r\n".IndexOf(source[I]) >= 0) I++;
                    return I < source.Length ? source[I] : '\0';
                }
                string Str()
                {
                    if (Peek() != '"') throw Error();
                    I++;
                    var b = new StringBuilder();
                    while (I < source.Length) {
                        char c = source[I++];
                        if (c == '"') return b.ToString();
                        if (c < 32) throw Error();
                        if (c == '\\') {
                            if (I == source.Length) throw Error();
                            char esc = source[I++];
                            int code = "\"\\/bfnrt".IndexOf(esc);
                            if (code >= 0) c = "\"\\/\b\f\n\r\t"[code];
                            else {
                                if (esc != 'u' || source.Length - I < 4) throw Error();
                                int u = 0;
                                for (int k = 0; k < 4; k++) {
                                    int d = "0123456789abcdef".IndexOf(Char.ToLowerInvariant(source[I++]));
                                    if (d < 0) throw Error();
                                    u = u * 16 + d;
                                }
                                c = (char)u;
                            }
                        }
                        b.Append(c);
                    }
                    throw Error();
                }
                public Json Read(Json parent, int depth)
                {
                    if (depth > 64 || ++nodes > 100000) throw Error();
                    char c = Peek();
                    int start = I;
                    var n = new Json { Kind = c, parent = parent };
                    if (c == '{' || c == '[') {
                        I++;
                        n.Children = new List<Json>();
                        var keys = c == '{' ? new HashSet<string>(StringComparer.Ordinal) : null;
                        char end = c == '{' ? '}' : ']';
                        if (Peek() != end) while (true) {
                            string name = null;
                            if (keys != null) {
                                name = Str();
                                if (!keys.Add(name) || Peek() != ':') throw Error();
                                I++;
                            }
                            Json child = Read(n, depth + 1); child.Name = name;
                            n.Children.Add(child);
                            if (Peek() == end) break;
                            if (Peek() != ',') throw Error();
                            I++;
                        }
                        I++;
                    } else if (c == '"') n.Value = Str();
                    else {
                        Match m = Atom.Match(source, I);
                        if (!m.Success) throw Error();
                        I += m.Length;
                    }
                    n.Raw = source.Substring(start, I - start);
                    return n;
                }
            }
        }
    }
}
