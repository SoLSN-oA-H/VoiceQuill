# VoiceQuill

[日本語](README.md) | **English** | [中文（简体）](README.zh-CN.md) | [한국어](README.ko.md)

A Windows app that lets you use Claude Code's voice dictation in browser text fields, the way `Win + H` works. Put the cursor in a text field, press `Win + H`, speak, and the text is typed at the cursor.

> [!IMPORTANT]
> ### ⚠ Read this before you start
> 1. **This is an unofficial app.** It is not affiliated with Anthropic. It may stop working when Claude Code's screen or behavior changes. Check the terms of service yourself to decide whether this use of Claude Code is acceptable for you
> 2. **Claude Code must be installed and signed in with a claude.ai account.** The app uses Claude Code's own voice dictation (it does not work with an API-key-only setup or third-party providers such as Bedrock)
> 3. **Your audio is sent to Anthropic's transcription service.** This is not on-device speech recognition
> 4. **Only Chrome and Edge are supported.** In other apps, `Win + H` stays the Windows default
> 5. **The exe isn't code-signed.** SmartScreen may warn on first launch (you can build it from source if you prefer)

## Getting started (3 steps)

1. **Start it**: run `VoiceQuill.exe` and wait a few seconds until the status at the top says "Ready" (you can minimize the window)
2. **Speak**: click a text field in Chrome or Edge, press **`Win + H`**, and speak after **"● Recording"** appears at the bottom right
3. **Type**: press **`Win + H`** again and the text is typed at the cursor

If `Win + H` doesn't respond, `Ctrl + Alt + F9` does the same.

## Download

Get `VoiceQuill.exe` from [Releases](https://github.com/SoLSN-oA-H/VoiceQuill/releases) and run it (no install, 64-bit Windows 10/11). No browser extension and no browser settings to change.

Requirements: Claude Code 2.1.333 or later (the one bundled with the Claude desktop app, or a standalone install) and a sign-in that can use voice dictation.

## Features

- **Claude Code's own speech recognition**: the recognition is Claude Code's voice dictation itself, never swapped for another engine
- **No pasting**: the text is sent as keystrokes, one character at a time. The clipboard is not used, so what you copied stays there and the site sees no "paste"
- **No submitting**: Enter is never sent. Line breaks in the result become spaces. You submit yourself
- **Works with an IME turned on**: the IME (Japanese input etc.) is turned off only while typing and then restored
- **Checks the target before typing**: nothing is typed when the cursor isn't in a text field, or in password fields. Switching to another window while recording cancels and discards the result
- **Replaces `Win + H` in browsers only**: the key is intercepted only while Chrome or Edge is in front. No Windows settings are changed. Close the app and everything is back to normal
- **The badge appears on the target's monitor**: "Recording" shows at the bottom right of the monitor that has the target window. You can drag it, and the position is remembered
- **Choose the speech language**: Japanese, English, Korean and more — the 20 languages Claude Code's dictation supports (Chinese is not supported by Claude Code's dictation)
- **4 UI languages, one exe**: 日本語, 中文, English, 한국어. No install

## How it works

1. On start, the official Claude Code (`claude.exe`) is kept waiting in a hidden console. Hooks, plugins, tools and MCP servers are not loaded, and it runs in its own empty folder
2. `Win + H` sends repeated Space key presses to that console — the same as Claude Code's "hold Space to record"
3. Pressing `Win + H` again stops the key presses, which ends the recording; the result lands in Claude Code's draft
4. The draft text is collected through Claude Code's "open the draft in an external editor" feature (`Ctrl + G`), and the draft is emptied. **The draft is never sent to Claude** (Enter is never pressed, so no messages are used)
5. The text is sent to the browser's text field as keystrokes

## Things to know / known limits

- **While the app is running, Windows' own voice typing (`Win + H`) is unavailable in Chrome and Edge.** Close VoiceQuill to use it
- **Sites see the typed text as ordinary keystrokes.** If a site searches or auto-saves on every input, that can't be prevented
- If you move to another text field in the same window, the text is typed there (only switching to another window cancels)
- Recording starts about a second after `Win + H`. Speak after "● Recording" appears
- Unusual text fields (some rich editors) may not be detected as text fields, and nothing is typed
- Tested on Windows 11 with Edge. Chrome uses the same engine but hasn't been tested on a real machine
- The IME is switched with the standard Windows method (`WM_IME_CONTROL`). It may not work with some IMEs

## Where things are saved

`%LOCALAPPDATA%\VoiceQuill` holds the settings (`VoiceQuill.ini`), the settings passed to Claude Code (`settings.json`) and the empty folder Claude Code runs in (`work`). To remove the app, delete this folder and the exe. The registry is not used.

## Build and test

- Build: `.\build.ps1` (needs only the .NET Framework 4.8 that ships with Windows; no SDK) → `dist\VoiceQuill.exe`
- `VoiceQuill.exe --probe result.txt`: checks starting Claude Code and collecting/emptying the draft, without the microphone
- `.\tools\e2e-test.ps1`: opens a test page in Edge with a fresh temporary profile and checks typing at the cursor, no paste, no Enter, no submit, and IME restore (the test Edge window comes to the front for a few seconds)

## Support the developer

- [Ko-fi](https://ko-fi.com/SoL5noAH) (credit card / PayPal)
- [Afdian](https://afdian.com/a/SoL5noAH) (Alipay / WeChat Pay)

## License

Free to use, modify and share for non-commercial purposes. **Commercial use is prohibited. Modified versions must be distributed with their source.** ([LICENSE](LICENSE))

Claude and Claude Code are products of Anthropic. This app is not made or endorsed by Anthropic.
