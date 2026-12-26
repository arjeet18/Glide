# Glide · voice bar for Windows

**[Download Glide for Windows x64 (preview ZIP)](https://github.com/arjeet18/Glide/releases/download/v0.8.0-preview/Glide-Windows-Setup.zip)**

Extract all files and double-click `Setup-Glide.cmd`. Allow 5 GB free and an internet connection. Setup builds locally and launches with the microphone paused. If scripts are restricted, see the manual instructions below.

[Download Windows source ZIP](https://github.com/arjeet18/Glide/archive/refs/heads/main.zip) · [Setup instructions](#install-build-and-test)

Extract the ZIP first. This preview requires a local build. To start with the microphone off, use `bin\Glide07.exe --paused` after setup.

![The Glide voice bar processing a phrase](bar.png)

**0.8.0 preview · Windows x64 · MIT**
First run one of the setup commands below from PowerShell in the extracted source folder. The script downloads and verifies dependencies, then builds Glide.

Open `bin\Glide07.exe` and keep working in your current app. A small floating bar appears below the webcam, centered on the primary display. It starts listening immediately. The camera is never accessed. Use `bin\Glide07.exe --paused` to launch with the mic off.

## Screen guide in 0.8

Quit any older bar first. Open a normal Windows app, keep it focused and try these phrases.

| Say | What happens |
| --- | --- |
| “Screen dikhao” or “show numbers” | A panel lists up to eight accessible controls per page and previews visible text. |
| “More choices”, “previous choices”, “choose two” | Browse controls and review the selected target. |
| “Settings pe click karo” | Glide looks for a matching control by name and then checks visible text. |
| “I want a paper copy of this document” | If Print is visible, the local matching model can suggest it. |
| “Focus project name” | Proposes focusing a named field. After confirming, use a separate “type …” request. |
| “Summarize this page” | Reads visible text with Windows OCR and shows a short summary from local Qwen. Requires the AI pack (`setup.ps1 -AI`). |
| “Click Settings then click Appearance” | Review each step. Glide scans again between steps in the same window. |
| “Confirm action” or “cancel” | Perform the displayed action or discard it. Screen proposals expire after 25 seconds. |

While the voice bar is listening, Glide can refresh a local view of the focused app about once a second. This lets a spoken screen request use a recent control list and OCR text without waiting for a fresh scan. The view stays in memory on this computer; Glide does not save screenshots. Capture stops when you pause or quit. Glide skips the view while a password field has focus. In the three-dot menu, turn off **Live screen · local** to use on-request scans instead. The guide uses Windows accessibility and OCR. **Summarize this page** sends extracted text only to the bundled local Qwen model; it never sends page content to a cloud service. If you select cloud speech, detected audio still goes to that provider. Nearby speech can trigger requests and confirmations. Pause with Ctrl+Alt+X for sensitive work.

Glide can review up to four sequential control requests and inspect up to 100 controls per scan. It can click, focus, select and toggle supported controls. For an OCR match it checks the visible label against a single accessible control and checks again before execution. It cannot reliably operate games, protected windows, unlabeled canvases or inaccessible controls. It stops the sequence when another window takes focus. “Sent · check result” means the effect could not be verified. Avoid repeating a consequential action without checking.

## Quick controls

Quit an older bar from its three-dot menu before opening this build. Choose **Quick commands + Whisper** in the menu and press play if your saved mode is different. Fresh installations use Quick. Say one request at a time and wait for the result. New speech cancels unfinished recognition.

| Task | Try saying |
| --- | --- |
| Audio | Volume up · Awaaz kam karo · Set volume to 35 percent · Volume fifty percent · Mute sound · Sound on · Play pause · Agla gana |
| Windows | Maximize window · Move left · Move right · Switch window · Show desktop · Task view |
| Workspaces | New desktop · Desktop left · Desktop right |
| Files | Open file explorer · Open downloads · Open pictures · Open documents |
| Apps | Open Brave · Open Chrome · Open Edge · Open calculator · Open task manager |
| Settings | Open settings · Open Bluetooth · Open WiFi · Open display settings · Open sound settings |
| Browser | Naya tab kholo · Agla tab · Address bar · Zoom in · Go back · Open YouTube |
| Review first | Close tab · Close window · Take screenshot |

Volume up and down change the level by five percentage points. Say **set volume to 35 percent** or **volume fifty percent** to choose an exact level from 0 to 100. Play pause toggles media playback. Screenshot opens the Windows snipping overlay. For review requests, say **confirm** within ten seconds while the same window is focused, or say **cancel**. Keyboard actions depend on Windows allowing simulated input and on the foreground app supporting the shortcut. App launching uses fixed paths. Firefox and Visual Studio Code work only when installed in supported locations. The assistant cannot operate every app or control elevated and secure desktop prompts.

For a 20-command test of Quick mode, quit the voice bar and open **Live voice check.cmd**. Click Start and read each prompt once when SPEAK appears. The test uses the selected microphone and local Whisper Base fallback. It never executes commands. Closing the window stops capture. The most recent score and expected and recognized command labels are stored in `bin/live-check.txt`. No audio is saved. A score of 19/20 is 95% on this set only.

**Hinglish + English** is available for broader requests. Two offline recognizers run in parallel. Glide favors recognized commands, then tries local Whisper for unfamiliar speech when installed. Only one instance can listen at once.

1. Open the three dots and choose **Practice**. Press play. Say “Bhai YouTube kholo”, “neeche scroll karo” or “select all”. The purple bar shows the transcript and command. It will not dispatch desktop actions in practice.
2. Open **Voice, calibration and shortcuts**. Choose **Calibrate mic**. Stay quiet for two seconds, then speak normally for 3.5 seconds. Save and press play. This estimates room-to-speech levels and sets the Silero threshold. It does not train a voiceprint.
3. Add vocabulary such as “get hub = GitHub”. **Correct last phrase** inserts the phrase for an exact shortcut. Finish the line with a supported command. Only explicitly saved rules persist, in bin/voice-settings.json. Do not store sensitive phrases.
4. Turn off Practice and press play to act. **Hey Glide** mode is optional. Say the phrase with your request, or wait for “Go ahead” and speak within six seconds. It uses local speech recognition, not speaker authentication. Wake mode keeps transcription local and disables the slower fallback and cloud engine.
5. Say “show buttons”, then “second one” or “doosra wala”. Hover over an accessible button and say “click this”. Confirm the displayed label. “Read this” previews two OCR lines. “Repeat that” repeats recent navigation in the same window for up to 45 seconds.

Silero speech detection and captions are on by default. RNNoise is optional and uses 48 kHz input. The optional experimental echo filter compares a short in-memory Windows playback reference with microphone audio. It needs a compatible output format and can distort overlapping speech. Windows login startup is opt-in and starts paused. Practice and cloud keys are session-only. Normal launch starts listening unless you pass --paused.

![Voice settings](voice-options.png)

## First minute

1. Open a blank document. Click inside it and say **type hello world**.
2. Wait for the result, then say **select all**. Say **copy** to replace the clipboard with the selection.
3. Say **stop** or press **Ctrl+Alt+X**. Click the bar or press **Ctrl+Alt+G** to resume.

Use the three dots or right-click to change microphone, choose a speech engine, open the manual panel or quit. Changing engines or settings pauses capture. Press play to resume. The waveform shows microphone level. By default there is no wake requirement. Nearby speech or speakers can trigger actions. Pause Glide when you do not want it to act.

## What to say

| Goal | Phrases |
| --- | --- |
| Browse | Open YouTube, open GitHub, search YouTube for piano lessons, open Google |
| Navigate | New tab, previous tab, go back, scroll down, go to the top, zoom in, reset zoom |
| Edit | Type hello world, find budget, select all, copy everything, bold, italic |
| Windows | Open Notepad, open calculator, open file explorer, switch to Brave, move left, maximize window |
| Accessible controls | Click Help, click Save, click Refresh |
| Hindi / Hinglish | YouTube kholo, neeche scroll karo, naya tab kholo, नीचे स्क्रॉल करो |
| Local planning | Assist move down one page, assist open a fresh browser tab |

Say one request per breath. Live captions use the English decoder and can differ from the final bilingual result. Wait for the result before the next task. A new utterance can supersede a pending Whisper result. Stop cancels pending work. Already dispatched input cannot be recalled. Use the keyboard stop shortcut during inference.

## What runs immediately

Ordinary navigation, opening supported apps or sites, text entry, copying, formatting, window movement and a short list of navigation buttons run immediately. Searches go to the named website in your default browser. Text entry can replace selected content. A check mark means Glide dispatched the action. The target application may still ignore it.

For Enter, paste, save, undo, redo, refresh and shortcut suggestions, say **confirm** within ten seconds, or say **cancel**. Confirmation is bound to the same window and title. A voice confirmation is not identity verification. Pause before sensitive work. Voice commands use the active window. Changing the foreground window can discard a command. A change of field inside a window may still misdirect input.

Glide supports specific commands, short keyboard sequences and named buttons exposed by Windows accessibility. It cannot reliably operate arbitrary visual interfaces, interpret every instruction or verify the result of every action. Do not use it for sensitive or irreversible work.

## Speech and privacy

* **Fast English** is an optional single-language mode. It runs Vosk locally. No account or API key is required.
* **Quick commands + Whisper** checks a limited English and Hindi vocabulary in parallel for common requests such as opening YouTube or GitHub, scrolling, selecting all and navigating tabs. Ambiguous or unfamiliar speech goes to local Whisper Base when installed. Use Practice to check recognition before enabling actions. General dictation may be slower.
* **Whisper Large v3 Turbo** uses the local Q5 model with Hindi selected. This is an experimental option for Hindi-led speech. It can take tens of seconds on CPU and can mishear English. The full installer includes both models. Local transcription runs on a loopback port.
* **Sarvam Saaras v4** is optional. Select the cloud entry and enter your own key in the masked dialog. Pressing play sends detected speech, including incidental speech, to Sarvam in [code-mixed mode](https://docs.sarvam.ai/api-reference/speech-to-text/transcribe). Charges may apply. Glide keeps the key in memory for this session. Practice and wake mode keep speech local.
* **Groq Whisper** is optional. Enter your own API key in the masked field in Glide. Enabling this mode and pressing play sends detected speech segments, including incidental speech, to Groq for transcription. Charges may apply. The key is held in process memory. Switching engines or exiting clears the app reference. See [Groq speech documentation](https://console.groq.com/docs/speech-to-text).
* Live screen view is processed on the computer and kept in memory; screenshots are not sent to a model or saved. Named screen requests use the recent view when available and can scan Windows accessibility and OCR on demand. A page summary sends OCR text to the bundled local Qwen model only after you ask for one. The manual Advanced panel retains local OCR, typed commands, one-phrase speech and optional Ollama. Avoid running both microphones at the same time.
* The local Qwen model can classify a limited set of requests via the word “assist”. Suggestions require confirmation. The first model request can take several seconds.

## Install, build and test

Use Windows 10/11 x64 with .NET Framework 4.8, curl, Windows PowerShell and an installed Windows OCR language. Close any running copy before rebuilding. The setup script downloads and checks the [dependencies](DEPENDENCIES.md), then compiles with the system C# compiler. Allow around 5 GB of disk space including setup cache. No cloud account or API key is required.

From PowerShell in the extracted folder, choose one setup command.

```powershell
.\setup.ps1 -AI       # Speech, local AI and core features
.\setup.ps1           # Speech and core features
.\setup.ps1 -CoreOnly # Keyboard commands, scanning and OCR
```

If your computer restricts scripts, follow your organization's policy. Rebuild with `build.cmd` and run core checks with `build.cmd test` from Command Prompt. See [benchmarks and test instructions](BENCHMARKS.md) for opt-in voice, model and interactive tests.


## Implementation

The main entry point creates a non-activating WinForms tool window. Stream.cs handles short audio buffers, adaptive thresholding and stale command rejection. LiveCommands.cs maps speech to a fixed set of desktop operations. Desktop.cs checks foreground ownership and verifies supported writes and selections. SpeechService.cs handles optional Whisper transcription. App.cs retains the advanced manual panel.

Design references were [Jiwa](https://github.com/AryaBandhu/jiwa) and [Freefall](https://github.com/walidboulanouar/freefall). Glide uses its own Windows implementation. Independent project with no OpenAI affiliation.

## Guided voice check

Quit the regular voice bar before starting `bin\GlidePractice.exe`. This separate local tool shows eight prompts and measures the room. The mic stays open across prompts, including countdowns. It never executes the phrases. Closing the window stops the check. It can update the local speech threshold after a successful match. It does not store audio. The regular bar also has a Practice option for free-form testing.

The latest automatic mode tries a small set of complete Hindi and English commands when the general decoders cannot identify a short phrase. It rejects unknown tokens and incomplete proposals from the restricted decoder. Wake mode does not use this fallback.
