# Clementia

Clementia is a small animated desktop assistant for Windows. Hover over your mascot to see today's tasks, meetings, and focus timer. Move away to hide the panel.

## Features

- Add tasks and fixed-time meetings, then bring unfinished work into the next day.
- Start focus sessions and breaks when you're ready. Track overtime, finish early, or add another session of the same length.
- Optionally ask OpenAI or DeepSeek to organize your day and estimate focus sessions for each task. Review the plan before applying it.
- Choose Zelda, DeepSeek, Administrator, Kuro, or Clementia, or upload your own icon. Adjust size, motion, reminders, bedtime, and language (English or Simplified Chinese).

## Quick start

On Windows with .NET Framework 4.8 or later, download and extract the repository. Open PowerShell in the project folder and run

```powershell
.\build.cmd
.\bin\Clementia.exe
```

**Click** the mascot to edit tasks. **Right-click** for settings. **Drag** to move it. For easy access after restarting Windows, create a desktop shortcut to `bin\Clementia.exe`.

## Privacy

Tasks, preferences, and uploaded icons stay under `%LOCALAPPDATA%\Clementia`. Upgrades reuse an existing `%LOCALAPPDATA%\Sprig` profile in place.

The planner is optional. Add a provider key in **Settings → AI** to enable it. Windows encrypts each key for your account and the app saves it in the `Keys` subfolder. When you submit a plan, the selected provider receives your request, relevant tasks, and planning preferences.

## Tests

Run `.\build.cmd test` in PowerShell. Tests use temporary data and require no API key.
