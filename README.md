# OpenPet 0.5.1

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

## Automatic Team mode

**Team mode is on by default.** Each running app gets one desktop companion.
Open DeepSeek Harness and only DeepSeek appears. Start Claude Code as well
and Claude joins her. Each reacts only to its own agent. Closing one app
removes just its pet, without moving or interrupting the others.

| Running app | Default character |
| --- | --- |
| Codex | Astra 6 |
| Claude Code | Claude 5 (Opus 5.6) |
| Antigravity | Gemini 4 |
| DeepSeek Harness | DeepSeek V4.1 |

Green dots in **Characters** show which apps are running. OpenPet checks
process names in the current Windows session about once a second. Several
windows or processes of the same app still count as one. Minimized apps and
apps still running in the system tray count until you quit them. Generic
processes like `node.exe` and browser tabs do not count as agent apps.

App detection controls **visibility**. To enable tool, approval and completion
animations, [connect each agent](#connect-a-coding-agent) separately.

## Start with Windows

Enable **Settings → Start with Windows** to start OpenPet in the notification
area when you sign in. This is optional and uses `OpenPet.exe --tray`. In Team
mode, if no supported app is running, no pet or panel appears. OpenPet waits
in the tray and shows the first pet when its app starts. Click the tray icon
to open the panel. Turn the same switch off to disable automatic startup.

## Choose a character

1. Open **Characters** and select a profile, such as **Codex**.
2. Select a character above the profiles. The choice is saved
   for that profile. **Play animations** previews just that character, even
   when its app is closed, without creating an extra desktop pet.
3. Turn **Team mode** off to keep one character on the desktop, even without
   any running apps. In solo mode she reacts to every connected agent.

Upgrading from a stock 0.4.0 or 0.5.0 profile enables automatic Team mode
and updates the old DeepSeek placeholder to DeepSeek V4.1. Custom layouts
and imported packs are preserved. Your subsequent choice of solo or Team
mode is saved.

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
   In Team mode, the reaction belongs to the character on that app's profile.

**Updating from an older release?** If **Agents** shows **Update** next to
**Claude Code** or **DeepSeek Harness**, use it to point the connection at the
current executable. This backs up the old configuration. Start a new Claude
Code session or restart the harness after updating its connection.

Before moving or removing the executable, use **Agents → Disconnect** for
each connected tool. Closing the panel only hides it.

## Tests

Run `.\build.cmd test` to build and run the [checks](tests/Checks.cs).
They use temporary configuration files in `build/` and an isolated event
channel. The team tests simulate all 16 combinations of open apps, including
launches, closures and simultaneous events. No signed-in agents are required.
With Node.js installed, run `node tests/DeepSeek.mjs` to replay Harness events
without connecting a real account.

## License

The [MIT license](LICENSE-code.txt) covers the original program code and
technical documentation. It does not grant rights to the character design,
artwork, reference material, or third-party marks.
