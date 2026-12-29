# OpenPet 0.3.1

OpenPet is a Windows desktop companion. Choose **Astra 6** or **Gemini 4**.
Both type on a laptop during file edits, wave when a coding agent needs you,
and celebrate when the task finishes. You can also use OpenPet offline
without connecting an agent.

## Build and run

On Windows 10 or 11 with .NET Framework 4.8, open PowerShell in the repository
root and run:

```powershell
.\build.cmd
.\build\OpenPet.exe
```

The build uses the C# compiler included with .NET Framework. Only
`OpenPet.exe` is needed to run both built-in characters. To update an existing
installation, right-click the tray icon, choose **Exit OpenPet**, and replace
the executable in its original folder.

## Choose a character

1. Open **Characters** and select a profile, such as **Codex**.
2. Select **Gemini 4** or **Astra 6** above the profiles. The choice is saved
   for that profile. Use **Play animations** to preview the character.
3. With **Team mode** off, your chosen character responds to every connected
   agent. Turn it on to assign a different character to each agent. Gemini 4
   is the initial character for Antigravity, not a separate agent integration.

Use **Load PNG or pack…** for custom artwork. Switching back to a built-in
character removes the link for that profile, not the original file.

## Headpats

**Settings → Headpats** is on by default for Astra 6 and Gemini 4. Give a
short left-click on the head to pet your companion. Click again to keep
petting. Each character has a different reaction, and other team members
continue what they were doing.

- Try it in **Characters** by clicking the preview's head or the **Headpat**
  button. This preview stays in the panel.
- Dragging or holding still picks up the pet, even from the head.
- Click elsewhere on the pet to open the panel or focus the active agent.
- Turn off **Click through pet** for desktop clicks. Imported images and
  custom packs retain their original click behavior.

## Desktop controls

- **Drag and release** to drop your companion. Release during a flick to throw her.
  She lands with a puff of dust, sits for a moment, then pops back up.
- **Pause at the left, right, or top edge** before releasing. Your pet will
  climb the side of the screen or swing across the top. She may jump off
  the wall or let go partway across the top instead of always going to the corner.
- **Climb and hang** takes her up to the top, then she chooses how far to swing.
- Open **Settings** to choose a size and monitor or turn on click-through.
  The tray icon still opens the panel when click-through is on.

Both characters change poses at **4 fps** while desktop movement runs independently.
In 0.3.1, Astra 6 has a new set of drawings, from her catlike smile and
beckoning gesture to her climbing, typing and headpat animations.
The build embeds the illustrated PNG sheets in `src`. The typing loop keeps
the screen, hair and outfit pixel-stable between keystrokes.
Both characters use gestures, not speech bubbles. The floating **Zzz** appears
during naps.

## When characters react

- File edits and writes that last at least 250 ms can bring out the laptop.
  Reads, searches, shell commands and tests use the thinking pose. Tool names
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
