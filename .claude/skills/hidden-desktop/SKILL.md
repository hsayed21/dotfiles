---
name: hidden-desktop
description: Run and test any Windows desktop app (WinForms, Win32, WPF, Electron/Chromium) in the background on a separate hidden desktop, with its own clicks, typing, shortcuts and screenshots, without moving the user's real mouse or taking keyboard focus. Use when the user asks to live test, run, click through or screenshot a Windows app in the background while they keep working, including Arabic phrasing such as "تيست لايف في الخلفية", "شغل البرنامج في الباك جراوند", "جرب البرنامج من غير ما تأثر على الماوس". Not for websites (use a browser tool) or for apps the user already has open.
---

# Hidden desktop testing

The app runs on its own Windows desktop inside the user's session. It never appears on screen or in the taskbar.
Input is posted straight to its windows, so the real mouse and keyboard stay free.

## Safety first

The hidden desktop hides windows. It does **not** isolate anything: the app has the user's account, files, network, databases and printers.

- Before launching, find what the app connects to. Use test data or a copy, and cut outgoing channels (email, payments, tax or cloud sync) in that copy. Ask the user if you cannot tell.
- Send printing to a PDF or test printer.
- Prefer a build or copy in a scratch folder over the installed app. A single-instance app may refuse to start or hand over to the user's open copy.
- Use test sign-ins only. Put a test PIN or password in a file and use `typefile`, so it never appears in a command or in the output.
- Always finish with `stop`.

## Usage

```powershell
$hd = "$HOME\.claude\skills\hidden-desktop\scripts\hd.ps1"
& $hd -Out C:\path\to\scratch launch 'C:\apps\My App\App.exe' until 'Login' 40 tree shot start
& $hd -Out C:\path\to\scratch click 120 60 type 'hello' key ctrl+s wait 500 shot saved
& $hd -Out C:\path\to\scratch stop
```

Commands run in order and stop at the first failure (exit code 1). The app keeps running between calls.
Use the same `-Desk` and `-Out` in every call. Use another `-Desk` name for each app tested in parallel.

| Command | What it does |
|---|---|
| `launch <command line>` | Starts the app. Quote a path with spaces if arguments follow: `'"C:\My App\a.exe" --x'` |
| `until <title> <seconds>` | Waits for an enabled window whose title contains the text |
| `wait <ms>` | Fixed wait |
| `list` | Lists windows, front first |
| `use <title or index>` | Chooses the window for the following commands, in this call only |
| `tree` | Lists controls: centre `x,y`, type, name, id. The coordinates work directly in `click` |
| `shot <tag>` | Saves every window as `<tag>_<index>.png` in the output folder |
| `click` / `rclick` / `dblclick <x> <y>` | Mouse, relative to the window's top left corner |
| `drag <x> <y> <x2> <y2>`, `scroll <x> <y> <notches>` | Positive notches scroll up |
| `type <text>`, `typefile <path>` | Types into the focused control, Unicode included |
| `key <combo>` | `enter`, `f5`, `ctrl+s`, `shift+tab`, `alt+f4` |
| `invoke <name or id>` | Presses, toggles or selects a control through UI Automation |
| `set <name or id> <value>` | Replaces a control's value through UI Automation |
| `stop` | Closes every app on this desktop |

Without `use`, commands act on the front enabled window wider than 100 px, which is normally the open dialog.

## How to work

1. `launch`, `until`, then `tree` and `shot`. Read the image before the first click.
2. After each step that opens a screen, use `until` or `shot` again. Do not send clicks ahead of a dialog that has not opened.
3. Check the result somewhere other than the click output: a screenshot, `tree`, the database or an output file. "click" only means the message was sent.
4. When a click does nothing, try `invoke`, then `key`.

## What works where

| App type | Mouse and keys | Screenshot |
|---|---|---|
| WinForms, Win32 | Yes | Yes |
| Chromium, Electron | Yes. Add `--force-renderer-accessibility` for a full `tree`, and `--user-data-dir=<scratch folder>` for browsers | Yes |
| WPF | Ignores posted clicks: use `invoke` and `set`, and read results with `tree` | Content is blank unless the app renders in software (`RenderOptions.ProcessRenderMode = SoftwareOnly`) |
| Games, DirectX, apps that read the raw mouse position | No | Often blank |

- **On-screen keyboards** in the app that use `SendKeys` or `SendInput` fail with "Access is denied". Click the text box and use `type`.
- **Launch error 740** means the app asks for administrator rights. Setting `$env:__COMPAT_LAYER = 'RunAsInvoker'` starts it without them; tell the user, because admin-only features will not work.
- **`WARNING: blank image`** on small untitled windows (about 50x50) is normal. On the app's own window it means the screenshot is not evidence.
- **Shortcuts** with Ctrl, Shift or Alt go to the focused control, so click a control first. Global hotkeys do not work.

## Report

Say that the app ran hidden, which data it used, what was checked, and what differs from normal use (test printer, no admin rights, posted input).
