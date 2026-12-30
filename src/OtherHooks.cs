using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace OpenPet
{
    // Nothing is registered on startup. Only Connect and Disconnect write files.
    public static class OtherHooks
    {
        const string Key = "openpet-desktop";
        const string Module = Key + ".mjs";
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly string[] GoogleEvents = { "PreInvocation", "PreToolUse", "PostToolUse", "Stop" };
        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 4194304 }; }

        public static string ConfigPath(string agent)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (String.IsNullOrEmpty(home)) throw new IOException("User profile not found.");
            if (agent == "antigravity") return Path.Combine(home, ".gemini", "config", "hooks.json");
            if (agent != "deepseek") throw new ArgumentException("Unknown agent.");
            string dir = Environment.GetEnvironmentVariable("DSH_HOME");
            if (String.IsNullOrWhiteSpace(dir)) dir = Path.Combine(home, ".dsh");
            if (dir.StartsWith("~/") || dir.StartsWith("~\\")) dir = Path.Combine(home, dir.Substring(2));
            if (!Regex.IsMatch(dir, @"^[A-Za-z]:[\\/]"))
                throw new IOException("Set DSH_HOME to an absolute local path.");
            return Path.Combine(Path.GetFullPath(dir), "cordis.patch.yml");
        }

        public static bool IsInstalled(string agent)
        {
            try { return ReadTarget(agent, ConfigPath(agent)) != null; }
            catch { return false; }
        }

        public static string Status(string agent)
        {
            try
            {
                string path = ConfigPath(agent), exe = ReadTarget(agent, path);
                if (exe != null) return File.Exists(exe) ? "Configured · no events yet" : "Reconnect · path changed";
                return Directory.Exists(Path.GetDirectoryName(path)) ? "Not connected" : "Configuration not found";
            }
            catch { return "Check the configuration"; }
        }

        public static string Connect(string agent, string exePath) { return Change(agent, exePath, true, ConfigPath(agent)); }
        public static string Disconnect(string agent, string exePath) { return Change(agent, exePath, false, ConfigPath(agent)); }
        internal static bool NeedsGoogleUpdate(string exePath, string path)
        {
            string target = ReadTarget("antigravity", path);
            return target != null && !String.Equals(target, exePath, StringComparison.OrdinalIgnoreCase);
        }
        internal static bool NeedsHarnessUpdate(string exePath, string path)
        {
            string target = ReadTarget("deepseek", path);
            return target != null && (!String.Equals(target, exePath, StringComparison.OrdinalIgnoreCase) ||
                !Read(Path.Combine(Path.GetDirectoryName(path), Module)).StartsWith(Header, StringComparison.Ordinal));
        }

        // Explicit path parameter lets tests work entirely outside real preferences.
        internal static string Change(string agent, string exePath, bool connect, string path)
        {
            if (agent != "antigravity" && agent != "deepseek") throw new ArgumentException("Unknown agent.");
            if (connect && (!Regex.IsMatch(exePath, @"^[A-Za-z]:[\\/]") ||
                !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || exePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0))
                throw new IOException("Choose an EXE file on a local drive.");
            if (connect && agent == "antigravity" && exePath.IndexOfAny(new char[] { '%', '!' }) >= 0)
                throw new IOException("Before connecting to Antigravity, move OpenPet to a path without % or !.");
            string directory = Path.GetDirectoryName(path);
            if (Directory.Exists(directory) && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The configuration folder is a link. Update the settings manually.");
            string original = Read(path);
            if (!connect && original == null) return "Not connected.";
            string backup;
            if (agent == "antigravity")
            {
                string json = String.IsNullOrWhiteSpace(original) ? "{}" : original;
                string text = GoogleUpdate(json, connect ? exePath : null);
                if (!connect && text == json) return "Not connected.";
                backup = Commit(path, original, text);
            }
            else
            {
                string script = Path.Combine(Path.GetDirectoryName(path), Module);
                string yaml = original ?? "[]\n";
                string text = DshUpdate(yaml, connect);
                if (!connect && text == yaml) return "Not connected.";
                string oldCode = Read(script);
                if (connect)
                {
                    if (oldCode != null) ModuleTarget(oldCode); // do not overwrite a foreign or modified module
                    string moduleBackup = Commit(script, oldCode, ProgramFor(exePath));
                    if (text == yaml && moduleBackup != null)
                        return "Updated. Restart DeepSeek Harness.\nBackup: " + moduleBackup;
                }
                backup = Commit(path, original, text);
                // Removing the YAML entry deactivates the observer. Preserve a locally modified file.
                if (!connect && oldCode != null)
                {
                    try
                    {
                        ModuleTarget(oldCode);
                        if (Read(script) == oldCode) File.Move(script, BackupName(script));
                    }
                    catch (Exception) { return "Disconnected. The inactive module was left in place: " + script + ". Restart DeepSeek Harness."; }
                }
            }
            return (connect ? "Connected. " : "Disconnected. ") + "Restart " +
                (agent == "deepseek" ? "DeepSeek Harness." : "Antigravity.") +
                (String.IsNullOrEmpty(backup) ? "" : "\nBackup: " + backup);
        }

        internal static string ReadTarget(string agent, string path)
        {
            string source = Read(path);
            if (String.IsNullOrWhiteSpace(source)) return null;
            if (agent == "antigravity")
            {
                string target;
                bool enabled;
                GoogleFields(source, out target, out enabled);
                return enabled ? target : null;
            }
            if (DshUpdate(source, false) == source) return null;
            string script = Read(Path.Combine(Path.GetDirectoryName(path), Module));
            return script == null ? null : ModuleTarget(script);
        }

        static string Read(string path)
        {
            if (!File.Exists(path)) return null;
            var file = new FileInfo(path);
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > 4194304)
                throw new IOException("Unsupported configuration file or size over 4 MiB: " + path);
            string value = Utf8.GetString(File.ReadAllBytes(path));
            if (value.IndexOf('\0') >= 0) throw new IOException("Save the configuration as UTF-8: " + path);
            return value;
        }

        static string BackupName(string path)
        {
            return path + ".openpet-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + "-" +
                Guid.NewGuid().ToString("N").Substring(0, 6) + ".bak";
        }

        static string Commit(string path, string before, string after)
        {
            if (before == after) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string backup = before == null ? null : BackupName(path);
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] data = Utf8.GetBytes(after);
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (Read(path) != before) throw new IOException("The configuration changed while saving. Try again.");
                if (before == null) File.Move(temp, path);
                else File.Replace(temp, path, backup);
                return backup;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        static string Newline(string s) { return s.Contains("\r\n") ? "\r\n" : "\n"; }
        static string Handler(string evt, string exe)
        {
            // cmd.exe parses an initial quote specially; @ avoids this even for paths under Program Files (x86).
            string command = "@\"" + exe + "\" --hook antigravity " + evt;
            string handler = Json().Serialize(new { type = "command", command = command, timeout = 3 });
            if (evt.EndsWith("ToolUse", StringComparison.Ordinal))
                handler = "{\"matcher\":\"*\",\"hooks\":[" + handler + "]}";
            return "\"" + evt + "\":[" + handler + "]";
        }

        static string Definition(string exe, string eol)
        {
            var entries = new List<string>();
            foreach (string evt in GoogleEvents) entries.Add(Handler(evt, exe));
            return "{" + eol + "    " + String.Join("," + eol + "    ", entries) + eol + "  }";
        }

        static IOException Conflict(string file)
        {
            return new IOException("Unexpected configuration in " + file +
                ". Check the syntax and the entry for " + Key + ". No settings were overwritten.");
        }

        // Preserve the original JSON spelling, order, whitespace and numeric precision of unrelated entries.
        // Split only top-level members; nested strings can contain quotes, braces and commas.
        static bool Equivalent(object a, object b)
        {
            var x = a as Dictionary<string, object>;
            var y = b as Dictionary<string, object>;
            if (x != null && y != null)
            {
                if (x.Count != y.Count) return false;
                foreach (var pair in x)
                {
                    object item;
                    if (!y.TryGetValue(pair.Key, out item) || !Equivalent(pair.Value, item)) return false;
                }
                return true;
            }
            var l = a as object[];
            var r = b as object[];
            if (l == null || r == null) return Object.Equals(a, b);
            if (l.Length != r.Length) return false;
            for (int i = 0; i < l.Length; i++) if (!Equivalent(l[i], r[i])) return false;
            return true;
        }

        static List<string> GoogleFields(string raw, out string target, out bool enabled)
        {
            target = null;
            enabled = true;
            string json = raw.TrimStart('\uFEFF').Trim();
            if (!json.StartsWith("{") || !json.EndsWith("}")) throw Conflict("hooks.json");
            var parser = Json();
            var fields = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool quoted = false;
            int depth = 0, start = 1, colon = -1;
            for (int i = start; i < json.Length; i++)
            {
                char ch = json[i];
                if (quoted)
                {
                    if (ch == '\\') i++;
                    else if (ch == '"') quoted = false;
                    continue;
                }
                if (ch == '"') quoted = true;
                else if (ch == '{' || ch == '[') depth++;
                else if (ch == ']' || (ch == '}' && depth > 0)) depth--;
                else if (ch == ':' && depth == 0) colon = i;
                else if (depth == 0 && (ch == ',' || i == json.Length - 1))
                {
                    string member = json.Substring(start, i - start);
                    if (start == 1 && String.IsNullOrWhiteSpace(member) && ch == '}') { fields.Add(member); break; }
                    if (colon < start || !member.TrimStart().StartsWith("\"")) throw Conflict("hooks.json");
                    string key = parser.Deserialize<string>(json.Substring(start, colon - start));
                    if (!seen.Add(key)) throw Conflict("hooks.json");
                    if (key == Key)
                    {
                        string value = json.Substring(colon + 1, i - colon - 1);
                        var commands = parser.DeserializeObject(value) as Dictionary<string, object>;
                        if (commands == null || !commands.ContainsKey("PreInvocation")) throw Conflict("hooks.json");
                        object[] before = commands["PreInvocation"] as object[];
                        if (before == null || before.Length != 1) throw Conflict("hooks.json");
                        string cmd = ((Dictionary<string, object>)before[0])["command"] as string;
                        const string suffix = "\" --hook antigravity PreInvocation";
                        if (cmd == null || !cmd.StartsWith("@\"") || !cmd.EndsWith(suffix)) throw Conflict("hooks.json");
                        target = cmd.Substring(2, cmd.Length - 2 - suffix.Length);
                        if (commands.ContainsKey("enabled") && commands["enabled"] is bool)
                        {
                            enabled = (bool)commands["enabled"];
                            commands.Remove("enabled");
                        }
                        if (!Equivalent(commands, parser.DeserializeObject(Definition(target, "\n"))))
                            throw Conflict("hooks.json");
                    }
                    else fields.Add(member);
                    start = i + 1;
                    colon = -1;
                }
            }
            var map = parser.DeserializeObject(json) as Dictionary<string, object>;
            if (map == null || map.Count != seen.Count || depth != 0 || quoted) throw Conflict("hooks.json");
            return fields;
        }

        static string GoogleUpdate(string raw, string exe)
        {
            string old;
            bool enabled;
            List<string> other;
            try { other = GoogleFields(raw, out old, out enabled); }
            catch (Exception) { throw Conflict("hooks.json"); }
            if (enabled && old == exe) return raw;
            string inner = String.Join(",", other.ToArray());
            if (exe != null)
            {
                string nl = Newline(raw);
                inner = nl + "  \"" + Key + "\": " + Definition(exe, nl) +
                    (String.IsNullOrWhiteSpace(inner) ? nl : "," + inner);
            }
            return raw.Substring(0, raw.IndexOf('{') + 1) + inner + raw.Substring(raw.LastIndexOf('}'));
        }

        const string Begin = "# openpet-desktop v1 begin";
        const string End = "# openpet-desktop v1 end";
        const string Empty = "# openpet-desktop previous: ";
        const string Row = "- insert:\n    - id: openpet-desktop\n      name: './openpet-desktop.mjs'";

        // The global DSH patch is a YAML sequence. Never reserialize existing rows, in particular !!js.
        static string DshUpdate(string raw, bool connect)
        {
            string prefix = raw.StartsWith("\uFEFF", StringComparison.Ordinal) ? "\uFEFF" : "";
            string body = raw.Substring(prefix.Length);
            string nl = Newline(body);
            int pos = body.IndexOf(Begin, StringComparison.Ordinal);
            if (pos >= 0)
            {
                int end = body.IndexOf(End, pos, StringComparison.Ordinal);
                if (end < 0 || (pos > 0 && body[pos - 1] != '\n')) throw Conflict("cordis.patch.yml");
                string block = body.Substring(pos, end - pos).Replace("\r\n", "\n");
                string prev = "";
                if (block.StartsWith(Begin + "\n" + Empty))
                {
                    int from = Begin.Length + 1 + Empty.Length;
                    prev = block.Substring(from, block.IndexOf('\n', from) - from);
                    if (!Regex.IsMatch(prev, @"^\s*\[\s*\]\s*(#.*)?$")) throw Conflict("cordis.patch.yml");
                }
                if (block != Begin + "\n" + (prev == "" ? "" : Empty + prev + "\n") + Row + "\n")
                    throw Conflict("cordis.patch.yml");
                end += End.Length;
                string tail = body.Substring(end);
                if (tail.Length != 0 && !tail.StartsWith(nl)) throw Conflict("cordis.patch.yml");
                if (prev == "" && tail.Length != 0) tail = tail.Substring(nl.Length);
                string clean = body.Substring(0, pos) + prev + tail;
                if (clean.Contains(Key)) throw Conflict("cordis.patch.yml");
                if (connect) return raw;
                if (String.IsNullOrWhiteSpace(clean)) clean = "[]" + nl;
                return prefix + clean;
            }
            if (body.Contains(Key)) throw Conflict("cordis.patch.yml");
            if (!connect) return raw;
            int first = -1, firstLength = 0;
            string saved = "";
            foreach (Match m in Regex.Matches(body, @"(?m)^[^\r\n]+"))
            {
                string line = m.Value;
                if (String.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                if (Regex.IsMatch(line, @"^(?:---|\.\.\.)(?:\s|$)"))
                {
                    if (line.Trim() == "---" && first < 0) continue;
                    throw Conflict("cordis.patch.yml");
                }
                if (first < 0)
                {
                    first = m.Index;
                    if (Regex.IsMatch(line, @"^\s*\[\s*\]\s*(#.*)?$"))
                    {
                        saved = Empty + line + nl;
                        firstLength = m.Length;
                    }
                    else if (!Regex.IsMatch(line, @"^-(?: |$)")) throw Conflict("cordis.patch.yml");
                }
                else if (saved != "" || !Regex.IsMatch(line, @"^(?:-(?: |$)| )")) throw Conflict("cordis.patch.yml");
            }
            if (first < 0)
            {
                if (body.Length > 0 && !body.EndsWith("\n")) body += nl;
                first = body.Length;
            }
            string insertion = Begin + nl + saved + Row.Replace("\n", nl) + nl + End;
            if (saved == "") insertion += nl;
            return prefix + body.Substring(0, first) + insertion + body.Substring(first + firstLength);
        }

        const string OldHeader = "// OpenPet local observer v1\nconst exe = ";
        const string SecondHeader = "// OpenPet local observer v2\nconst exe = ";
        const string Header = "// OpenPet local observer v3\nconst exe = ";
        // SHA-256 of the exact shipped v2 module body (LF, without the per-user path).
        const string SecondDigest = "3A958E152EC163958300255AB81926AF988DD159F01BC002C880DE223673328C";
        static string ProgramFor(string exe)
        {
            using (var stream = typeof(OtherHooks).Assembly.GetManifestResourceStream("DeepSeek.mjs"))
            using (var source = new StreamReader(stream, Utf8))
                return Header + Json().Serialize(exe) + ";\n" + source.ReadToEnd().Replace("\r\n", "\n");
        }
        internal static string LegacyProgram(string exe)
        {
            return OldHeader + Json().Serialize(exe) + ";\n" + LegacyObserver.Replace("\r\n", "\n");
        }
        static string ModuleTarget(string code)
        {
            bool legacy = code.StartsWith(OldHeader, StringComparison.Ordinal);
            bool second = code.StartsWith(SecondHeader, StringComparison.Ordinal);
            string prefix = legacy ? OldHeader : second ? SecondHeader : Header;
            if (!code.StartsWith(prefix, StringComparison.Ordinal)) throw Conflict(Module);
            int end = code.IndexOf(";\n", prefix.Length, StringComparison.Ordinal);
            if (end < 0) throw Conflict(Module);
            string exe = Json().Deserialize<string>(code.Substring(prefix.Length, end - prefix.Length));
            if (String.IsNullOrWhiteSpace(exe)) throw Conflict(Module);
            if (second)
            {
                if (code.Substring(0, end) != SecondHeader + Json().Serialize(exe)) throw Conflict(Module);
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    var hash = sha.ComputeHash(Utf8.GetBytes(code.Substring(end+2)));
                    if (BitConverter.ToString(hash).Replace("-", "") != SecondDigest) throw Conflict(Module);
                }
            }
            else if ((legacy ? LegacyProgram(exe) : ProgramFor(exe)) != code) throw Conflict(Module);
            return exe;
        }

        // Never install this version. Compare it byte-for-byte before updating
        // or disconnecting an old observer, so local edits are not overwritten.
        const string LegacyObserver = @"import { spawn } from 'node:child_process';
import { dirname } from 'node:path';
export const name = 'openpet-desktop';
export const inject = ['sessions'];
export function apply(ctx) {
  const queue = [];
  let busy = false;
  const token = (s) => String(s || '').replace(/[^a-zA-Z0-9._-]/g, '_').slice(0, 96);
  function flush() {
    if (busy || !queue.length) return;
    busy = true;
    const args = queue.shift();
    const next = () => { busy = false; flush(); };
    try {
      const child = spawn(exe, args, { cwd: dirname(exe), windowsHide: true, shell: false, stdio: 'ignore', timeout: 2000 });
      child.once('error', () => {});
      child.once('close', next);
    } catch { next(); }
  }
  ctx.on('session/event', (session, event) => {
    const d = event.data || {};
    let state, tool = '';
    switch (event.type) {
      case 'turn/start': state = 'thinking'; break;
      case 'step/start': if (d.step <= 1) return; state = 'thinking'; break;
      case 'tool/call':
        tool = token(d.name);
        state = /^(ask_user|ask_question|ask_user_question)$/.test(tool) ? 'attention' : 'working';
        break;
      case 'approval/asked': state = 'attention'; break;
      case 'approval/decided': state = d.outcome === 'allowed-once' ? 'grateful' : 'working'; break;
      case 'tool/result': if (!d.error && !d.message?.isError) return; state = 'error'; break;
      case 'turn/end':
        state = d.reason?.kind === 'completed' ? 'done' :
          ['aborted', 'forked', 'interrupted'].includes(d.reason?.kind) ? 'idle' : 'error';
        break;
      default: return;
    }
    const key = token(session.id || session.header?.id) || 'dsh';
    const args = ['--event', 'deepseek', state, key];
    if (tool) args.push(tool);
    if (queue.length >= 12) queue.shift();
    queue.push(args);
    flush();
  });
}
";
    }
}
