# OpenPet 0.2.3

OpenPet is a Windows desktop companion. Astra 6 types on her laptop while a
coding agent works, waves when it needs your attention, and celebrates when
it finishes. You can also use OpenPet without connecting an agent.

## Build and run

On Windows 10 or 11 with .NET Framework 4.8, open PowerShell in the repository
root and run:

```powershell
.\build.cmd
.\build\OpenPet.exe
```

The build uses the C# compiler included with .NET Framework. Only
`OpenPet.exe` is needed to run the built-in character. To update an existing
installation, right-click the tray icon, choose **Exit OpenPet**, and replace
the executable in its original folder.

## Desktop controls

- **Drag and release** to drop Astra. Release during a flick to throw her.
  She lands with a puff of dust, sits for a moment, then pops back up.
- **Pause at the left, right, or top edge** before releasing. Astra will
  climb the side of the screen or swing across the top.
- Open **Characters** to preview reactions or load a local PNG or character
  pack. Imported files stay in their original location.
- Open **Settings** to choose a size and monitor or turn on click-through.
  The tray icon still opens the panel when click-through is on.

Astra's poses change at **4 fps** while desktop movement runs independently.
The build embeds the illustrated PNG sheets in `src`. The typing loop keeps
the screen, hair, shirt and starry skirt pixel-stable between keystrokes.
Astra reacts with gestures, not speech bubbles. The floating **Zzz** appears
during naps.

## When Astra reacts

- File edits and writes that last at least 250 ms can bring out the laptop.
  Reads, searches, shell commands and tests keep Astra thinking. Tool names
  are classified without inspecting shell commands or file contents.
- After a stop signal, OpenPet waits 900 ms for work to resume before playing
  confetti or a completion sound. A cancellation clears the pending reaction.
  With one pet, another active session prevents a premature celebration.
  Team mode applies this rule separately to each agent.
- Free roaming does not trigger coding or completion animations. **Characters**
  previews are manual and stop when you leave the tab or hide the panel.

## Connect a coding agent

1. Put `OpenPet.exe` in its permanent folder. Under **Agents**, choose
   **Connect** next to a tool, review the configuration path, and confirm.
2. Follow the step for that tool:

   | Agent | After connecting |
   | --- | --- |
   | Codex | Restart Codex and review the OpenPet entries in `/hooks` or **Settings → Hooks**. |
   | Claude Code | Start a new session in a trusted project. |
   | Antigravity | Restart the app, IDE, or CLI you're using. |
   | DeepSeek Harness | Restart `dsh` to load the local Cordis plugin. |

3. Run a task and check the latest event at the bottom of the panel.
   By default, one character reacts to all agents. Turn on **Team mode**
   under **Characters** for a separate character per agent.

Before moving or removing the executable, use **Agents → Disconnect** for
each connected tool. Closing the panel only hides it.

## Tests

Run `.\build.cmd test` to build and run the [checks](tests/Checks.cs).
They use temporary configuration files in `build/` and an isolated event
channel. No signed-in agents are required.

## License

The [MIT license](LICENSE-code.txt) covers the original program code and
technical documentation. It does not grant rights to the character design,
artwork, reference material, or third-party marks.
