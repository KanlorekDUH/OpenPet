# OpenPet 0.5.0

OpenPet is a Windows desktop companion. Choose **Astra 6**, **Gemini 4**, **Claude 5** or **DeepSeek V4.1**.
All four type on a laptop during file edits, wave when a coding agent needs you,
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
`OpenPet.exe` is needed to run all four built-in characters. To update an existing
installation, right-click the tray icon, choose **Exit OpenPet**, and replace
the executable in its original folder.

## Choose a character

1. Open **Characters** and select a profile, such as **Codex**.
2. Select a character above the profiles. The choice is saved
   for that profile. Use **Play animations** to preview the character.
3. With **Team mode** off, your chosen character responds to every connected
   agent. Turn it on to assign a different character to each agent.

On a fresh install, Codex starts with Astra 6, Claude Code with Claude 5,
Antigravity with Gemini 4 and DeepSeek Harness with DeepSeek V4.1.
Updating preserves your saved assignments and custom packs.

To try **DeepSeek V4.1** after updating, select any profile and click her portrait.
Try **Success** for her signature raised finger or **Headpat** to see her tail wag.
The shirt labels are part of the artwork and do not change your agent's model.

Use **Load PNG or pack…** for custom artwork. Switching back to a built-in
character removes the link for that profile, not the original file.

## Headpats

**Settings → Headpats** is on by default for all four characters. Give a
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

All four characters change poses at **4 fps** while desktop movement runs independently.
The build embeds the illustrated PNG sheets in `src`. The typing loop keeps
the screen, hair and outfit pixel-stable between keystrokes.
The characters use gestures, not speech bubbles. The floating **Zzz** appears
during naps.

## When characters react

- Shell commands and tool calls bring out the laptop. Thinking alone does not.
  Codex and Antigravity keep a 250 ms delay to filter short bursts.
  Claude Code and DeepSeek Harness show even quick calls for three animation
  frames (750 ms). Parallel calls keep the laptop out until the last result.
  Requests for input, errors and cancellations take priority.
- OpenPet uses tool names and event metadata, not command lines, prompts or file contents.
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

**Updating from an older release?** If **Agents** shows **Update** next to
**Claude Code** or **DeepSeek Harness**, use it to point the connection at the
current executable. This backs up the old configuration. Start a new Claude
Code session or restart the harness after updating its connection.

Before moving or removing the executable, use **Agents → Disconnect** for
each connected tool. Closing the panel only hides it.

## Tests

Run `.\build.cmd test` to build and run the [checks](tests/Checks.cs).
They use temporary configuration files in `build/` and an isolated event
channel. No signed-in agents are required.
With Node.js installed, run `node tests/DeepSeek.mjs` to replay Harness events
without connecting a real account.

## License

The [MIT license](LICENSE-code.txt) covers the original program code and
technical documentation. It does not grant rights to the character design,
artwork, reference material, or third-party marks.
