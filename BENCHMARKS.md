# Glide screen guide checks

## Glide 0.7.0 live screen checks

The live fixture in `tests/LiveChecks.cs` checks automatic foreground-window capture, local OCR, OCR reuse on an unchanged screen, same-window updates, stale proposal rejection, invalidation after a focus change, password-field suppression, resume and stop cleanup. Build with `build.cmd test`, then run `bin\Tests.exe` with `GLIDE_LIVE=1` set to select this fixture. Keep the `Glide · live fixture` window focused while it runs; Glide deliberately rejects a background target.

## Glide 0.6.0 on-demand screen checks

[Screen fixture results](benchmarks/060/screen06.txt) cover a disposable WinForms window. The panel preserved focus, rejected a stale label, rescanned a two-step request, focused a named field and toggled a checkbox. Windows OCR connected the visible word Support with a uniquely overlapping accessible button named Help. The second scan and invocation succeeded.

A synthetic “I want a paper copy of this document” went through the local speech route, selected the fixture's Print button by meaning and waited for programmatic confirmation. Only a counter changed. Five additional synthetic screen navigation phrases matched, including one Hindi request. These checks do not establish real microphone accuracy.

The local BGE model matched four of four goals with hand-written descriptions for familiar labels and three of four on a second set with plain labels. It declined one close match and a duplicate-label test. These small examples were used during development. Results may vary across apps and languages.

[Desktop replay](benchmarks/060/desktop06.txt) passed 35 main assertions. Six synthetic quick commands matched with median 327 ms and maximum 355 ms from speech end to recognition. A separate maximize request reached the fixture in 359 ms. These timings exclude startup and do not measure screen planning. [Additional laptop phrases](benchmarks/060/laptop06.txt) matched 26/26. [Noisy replay](benchmarks/060/ch06.txt) matched 8/8 requests with no quick triggers on 13 negatives.

Build the full pack and run Tests.exe with GLIDE_SCREEN=1 for the screen checks. In a fresh session enable GLIDE_QUICK, GLIDE_PACED, GLIDE_INTERACTIVE and GLIDE_AI for desktop replay. Keep the test window focused.

## Glide 0.5.0 laptop controls

Windows x64 on the same i3 laptop. All speech was synthetic. No live microphone or cloud API was used.

* [Quick command checks](benchmarks/050/laptop-final.txt) matched 26 of 26 complete clips. These cover supported phrases, including six Hindi clips. The check compares the intended and detected commands without executing them.
* [Desktop and paced replay](benchmarks/050/desktop-final.txt) matched all six paced requests with a median of 323 ms and maximum of 355 ms from last audible sample to recognition. A separate replay of “maximize window” through the streaming decoder and command handler reached an actual maximized state in a disposable window in 410 ms. It excludes microphone latency, model loading and the bar UI. The 32 assertions include clicking, typing, selection and window OCR.
* [Noise and cancellation](benchmarks/050/negative-final.txt) matched eight requests and rejected 13 unrelated or negative examples on the Quick path. The slow simulated transcription was cancelled.
* A separate F11 delivery test failed with Windows access denied (error 5) in the restricted test session. Shortcut delivery remains unverified on the normal desktop. No attempt was made to change security permissions. The Windows audio endpoint was readable. No actual volume change, tab closing or app launches were performed.

Run the built Tests.exe with GLIDE_LAPTOP=1 for the new phrases. In a fresh session use GLIDE_QUICK=1, GLIDE_PACED=1 and GLIDE_INTERACTIVE=1 for the disposable window. Adding GLIDE_CHORD=1 tests F11 instead of maximizing. Keep the fixture focused. Use GLIDE_CHALLENGE=1 separately for noisy commands.

## Glide 0.4.2 voice checks

Windows x64, Intel i3-1115G4, CPU only. These are generated Hindi and English Windows speech clips. Several commands are in the fast recognizer's vocabulary. The results measure command matching on this small development set. They cannot predict microphone accuracy, general dictation quality or performance on a particular speaker.

| Same 12 clips | Correct intents | Median processing | Slowest |
| --- | --- | --- | --- |
| [Quick with Base available](benchmarks/042/quick12.txt) | 12/12 | 147 ms | 3,753 ms |
| [Whisper Base, automatic language, 256 context](benchmarks/042/base-control.txt) | 3/12 | 1,121 ms | 3,737 ms |
| [Whisper Large v3 Turbo Q5, Hindi, 192 context](benchmarks/042/turbo-hi.txt) | 3/12 | 10,406 ms | 29,455 ms |

Each timer starts with a complete clip. Quick includes first-use Vosk loading on the first clip. Whisper server startup is excluded. Turbo with automatic language detection timed out on its first request after 60 seconds. The Hindi run uses a different language and context, so this compares configurations. Quick runs the restricted decoders sequentially in this test. In the bar they run in parallel.

[Noise and interruption](benchmarks/042/challenge-final.txt) used half-volume synthetic speech with seeded low-level noise. Quick matched eight of eight requests. Thirteen unrelated or negative phrases produced zero actionable commands through Quick and its local Base fallback. A simulated slow transcription was cancelled when interrupted. No desktop actions were dispatched.

[Real-time replay](benchmarks/042/quick-final.txt) sent six synthetic clips in 40 ms packets through the streaming detector and Quick route with fallback disabled. All six matched. Median time from last audible sample to the recognition callback was 331 ms, maximum 351 ms. This excludes initial model loading, microphone hardware and desktop execution.

The cloud tests check multipart fields and response formats using fixtures. No provider credentials or live cloud calls were used.

To reproduce after installing the full pack with Hindi and English system voices, run `build.cmd test`. In fresh PowerShell sessions run `.\bin\Tests.exe` with the following environment variables set to 1 unless specified.

* GLIDE_COMPARE for Base. Add GLIDE_QUICK for Quick, or set GLIDE_MODEL=turbo.bin, GLIDE_LANG=hi and GLIDE_CTX=192 for Turbo.
* GLIDE_CHALLENGE and GLIDE_FALLBACK for noisy clips and cancellation.
* GLIDE_PACED and GLIDE_QUICK for real-time replay.

## Earlier 0.4 measurements

Local smoke tests on one Windows x64 PC. Both final runs finished with zero failing suites. The [speech and AI log](test-run.txt) and [desktop log](desktop-run.txt) overlap. Do not add their counts.

| Workload | Measured result |
| --- | --- |
| Synthetic English and Hindi commands including mixed phrases | 20 endpoints detected. 19 of 20 intended commands matched on the fast path. |
| Local Whisper follow-up on the missed “अगला टैब” sample | “Agla Teeb.” mapped to next tab after adding a pronunciation variant. This separate retest is outside the 19 of 20. |
| Six prerecorded phrases replayed in 40 ms packets | Six correct. Median 604 ms, maximum 1,609 ms from last audible sample to recognition callback. Earlier development runs had medians of 398 and 449 ms. |
| Noise, echo and speech | Synthetic delayed echo reduced, generated noise rejected, “select all” retained after RNNoise. |
| Live microphone | 35 frames captured, calibration sampling completed. No speech from a human scored. |
| Local Whisper and Qwen | 5,926 ms first Whisper sample, 12,209 ms first Qwen model request, 2,241 ms second request. |
| Desktop test field | 20 verified replacements, p50 43.6 ms and p95 49.4 ms. Pointer hit test, cancellation and stale-window rejection passed. |

These numbers are development checks, not independent recognition accuracy. Some examples were used during tuning. The timed replay excludes UI dispatch and cloud calls. The separate desktop test uses a synthetic clip and a disposable window. Windows blocked an earlier attempt when the window lacked foreground focus. It passed on rerun with focus. The 500 ms goal was not met consistently. Real fan noise, loudspeaker echo, a human Hinglish speaker, login startup and live Groq API calls still need field testing. No comparison against Skydive was performed.

## Reproduce on Windows

After setup with the AI pack, close Glide. In Command Prompt run the following. GLIDE_MIC opens the default microphone briefly without dispatching commands. Omit it for file-only tests.

```bat
set GLIDE_SOUND=1
set GLIDE_PACED=1
set GLIDE_MEDIA=1
set GLIDE_MIC=1
set GLIDE_WHISPER=1
set GLIDE_AI=1
build.cmd test
```

Use a fresh Command Prompt for the interactive test. Keep the temporary fixture in front. Windows English and Hindi synthesis voices are needed for the bilingual samples.

```bat
set GLIDE_INTERACTIVE=1
set GLIDE_MEDIA=1
build.cmd test
```

For actual voice evaluation use Practice, try a fixed list without editing shortcuts between attempts, and count the correct first attempts. Report slow responses and unintended activations separately.

## Follow-up latency tuning

The [follow-up synthetic run](tuned-run.txt) reused the six paced clips. All six matched, with median latency 390 ms and maximum 464 ms. The wider fast recognition set matched 19 of 20. The update starts the Hindi decoder on buffered audio sooner, shortens the post-speech wait by one 40 ms frame and tries restricted recognition on unresolved short phrases. Timing varies with load. The six familiar prompts do not measure the added cost of slower fallbacks, real human accuracy or desktop response time. The guided mic utility was compiled separately from these tests.
