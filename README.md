# Exploud's Piano

**A virtual sustain pedal and MIDI studio for USB-connected digital pianos.**

Current version: **1.0.0** · Windows 10/11 x64 · C# / WinForms / WinMM

Originally designed to keep a Casio piano usable after its sustain pedal broke.
The original MIDI modes send commands to the connected instrument. Live Performance adds a separate software synthesizer that produces audio on Windows.

## Launch release notes: based on preview 4 with updated launch icon

- Songs: choose Connected MIDI piano, then select a hardware tone directly in Piano instrument. Choose Follow MIDI file instruments to preserve program changes, or Use current Sound Studio tone for custom bank/program and model selection. Selected tones suppress embedded bank/program changes and are reapplied after seeking. Select the actual model in Sound Studio for the correct Casio mapping; the piano's front-panel tone is not automatically detected.
- Songs: choose Laptop / Discord audio for shared Live Performance audio. Select the song instrument independently of the live instrument. Open Live Performance to see song and live notes on the same 88-key display. Play / pause MIDI, Stop MIDI, and Choose MIDI are available under MIDI Backing Track. The backing track has its own relative volume. Stopping the song leaves live audio running. Laptop mode is required for song sound in the stream; a physical-piano-only song still sounds on the hardware.
- Sampled sounds: the software synthesizer now attempts to read the existing Windows `System32\drivers\gm.dls` General MIDI bank. It uses PCM regions, velocity/key splits, tuning and forward loops, with Exploud's Piano envelopes. Acoustic bass, electric bass, violin, strings, organs, guitars and other selected instruments can use those samples. Warm Synth Pad and Soft Keys intentionally retain the original synthesized sound. Missing or unsupported regions fall back to the existing synth. The bank status appears in Live Performance. No Microsoft samples are packaged. This is a basic DLS renderer, not a complete GS synthesizer, and it does not implement all DLS articulations, effects or drum playback. Mono output and existing latency profiles remain.
- Tested here: native launcher compilation, embedded payload and icon verification, ZIP integrity. Windows C# compilation, synthetic DLS self-test, real gm.dls parsing, hardware tone behavior and Discord sound capture require testing. Remaining launch QoL work is unchanged.

## New in 1.0 preview 2: Natural live sustain

Live Performance now uses pitch-dependent acoustic-style decay times, measured to -60 dB rather than a single exponential time constant. With virtual sustain on, notes fade naturally even if the virtual pedal stays on. Select Short, Natural (default), or Long from Sustain decay; changes apply while playing. In the warm acoustic tone, middle C reaches -60 dB in approximately 2.1, 3.5 or 5.8 seconds respectively. Bass notes last longer, treble notes shorter. With sustain off, releasing a key damps it quickly; turning the virtual pedal off also damps released keys. This affects laptop-generated audio only; physical MIDI output and song sustain are unchanged. The values describe the envelope, not measured audible duration. Windows audio validation is pending.

## New in 1.0 preview: MIDI note editing

Select a song, open Piano Roll, stop playback and click **Edit notes**. Click a block to select it; drag the block to change pitch or start time, or drag its right edge to change duration. Numeric fields allow precise start, duration, velocity, channel and pitch changes. Click an empty grid position and Add to insert a note; Delete selected removes it. Undo/Redo cover edits in the current session (history resets after 12 successive stored changes). Save copy creates a separate MIDI in the library; the source MIDI is not modified. Playback is available after saving. Edits use the original tempo map, but export merges tracks into format 0 and retains only channel messages and tempo events (lyrics, other metadata and SysEx are not retained). Notes lacking explicit note-offs cannot be edited; overlapping same-pitch/channel placements are rejected. Piano-roll duration is key duration, not sustain decay. The editor is not yet Windows-tested. The raw black-and-white user-supplied image is used as the icon, with resizing only. Verify rights to the artwork before public redistribution. The previous launch QoL proposals remain pending.

## New in 5.5: Fullscreen and appearance

Use the **Fullscreen F11** button or F11 to enter borderless fullscreen on the current display; F11 or Escape restores the previous window placement. The native window handle is kept to avoid disrupting WinMM callbacks. Open **Appearance** in the footer or press Ctrl+, to select Ultimate light or Midnight dark, the original multicolor palette, purple, monochrome or a custom accent, angular or rectangular buttons, and full, compact or hidden navigation. The footer mode selector and Ctrl+1 through Ctrl+6 remain available in Focus mode. Apply / Save stores preferences under `%LOCALAPPDATA%\Exploud's Piano\appearance-v1.txt`; Reset defaults followed by Apply / Save restores defaults. Optional startup fullscreen is applied next launch. Some native controls and visualization canvases retain their own colors. Fixed-size legacy panels still scroll rather than scaling their content. Windows visual, fullscreen and MIDI continuity tests are pending.

## New in 5.4: Ultimate UI

A Smash Ultimate-inspired interface with six color-coded mode tiles, angled buttons, a mode banner, a connection-status strip, and a larger workspace. The custom interface uses original drawn geometry and keeps the supplied purple app icon unchanged. All existing audio and MIDI functionality is retained. Use the left menu to switch modes; the content area scrolls on smaller windows. Windows visual and hardware testing are pending.

## New in 5.3: Smooth Live Audio

Live Performance uses 48 kHz PCM, event-driven Windows audio buffer refills in submission order, optional multimedia thread scheduling, a non-blocking MIDI command handoff (short queue lock), smoother attack/release envelopes, a decaying hammer transient, smoothed volume and a soft limiter. Voice stealing now fades older notes in typical cases rather than cutting them abruptly. Choose Responsive (16 ms queued), Balanced (43 ms, default), or Stable (85 ms), before starting laptop audio. These are nominal queued audio durations, not measured end-to-end latency. If the starvation counter rises or you hear crackles while streaming, stop audio, choose Stable, and start again. Wired headphones and disabled hardware loopback may help distinguish audio breakup from doubled sound. The synth still uses generated tones, not sampled instruments. Windows runtime and Discord testing are required.

## New in 5.2: Live Performance

Connect the Casio MIDI input and output on Sustain / Devices, open **Live performance**, and click **Start laptop audio**. Physical key presses are synthesized in the app and the 88-key display lights up. Use Test audio to verify Windows audio independently of MIDI input. Select a software tone, adjust volume, or toggle virtual sustain. The original MIDI output, loopback and song player remain available. Leave loopback off for normal playing and turn down the physical piano volume if you want only laptop audio. Share the Exploud's Piano application window with audio using Discord desktop. The software tone is generated from oscillators, not the Casio sample library. Live audio is for physical MIDI input, not imported song playback. Latency and Discord capture depend on Windows audio settings and are not hardware-tested.

## New in 5.1: Piano roll

Select or import a MIDI song, then open **Piano roll**. Notes are displayed by pitch and time, with channel colors, note lengths, hover details and a synchronized playhead. Click the grid to seek; scroll horizontally to preview upcoming notes and vertically to change pitch range. Ctrl+wheel zooms, Shift+wheel scrolls time. Follow playback can be toggled; Fit song shows the entire timeline. Playback controls and channel filtering are available without returning to the song tab. This is a viewer, not an editor; blocks show note-on/off duration, not acoustic decay.

## Features

- Virtual sustain pedal, adjustable CC64 value (0–127), and spacebar control.
- Optional MIDI loopback with adjustable extra note hold (0–10 seconds).
- MIDI song library, playback, speed, transposition, repeat, and MIDI export.
- Text composer for notes, chords, and rests.
- Sound styles with model-specific Casio PX-130/PX-730 presets and custom MIDI bank/program settings.
- Reverb and chorus controls; emergency note release.

## Run

Download a Windows build from the repository's **Actions** tab after a successful workflow, or from **Releases** if one has been published. Extract the artifact ZIP and launch `Explouds-Piano.exe`.

1. Connect and power on your USB-MIDI piano. Close other MIDI applications.
2. Select your MIDI input and output (e.g. CASIO USB-MIDI) and click Connect.
3. Test note checks output. Enable sustain or import a `.mid` file in Songs / Composer.
4. For loopback, switch Local Control off using the piano's own controls. Restore Local Control on when finished. Direct MIDI sustain and sound changes may not affect locally played keys on some models.

See [the user guide](docs/User-Guide.txt) for full operation and limitations. The guide's old ZIP/PowerShell launcher instructions refer to the original v4 distribution; use the build instructions below for this repository.

## Build and test from source

Requirements: 64-bit Windows, Windows PowerShell, and .NET Framework 4.x (including its C# compiler). No NuGet dependencies.

From PowerShell in the repository folder:

```powershell
.\build.ps1 -Test
```

If the local execution policy prevents scripts, inspect the script and follow your system's policy; do not change organization-managed policies. The application output is `dist/Explouds-Piano.exe`, a directly compiled Windows GUI executable, not the earlier self-compiling launcher. The test target is a separate console executable and tests the MIDI parser, composer, and tone catalog without hardware. The GitHub Actions workflow runs this same command for each push and pull request and uploads the resulting `dist` directory.

## Repository layout

| Path | Purpose |
| --- | --- |
| `src/ParsecPiano.cs` | WinMM MIDI interface, connection, sustain and loopback UI |
| `src/Songs.cs` | MIDI parsing and composition |
| `src/SongUI.cs` | Library, playback and composer UI |
| `src/Sounds.cs` | Model profiles, tone controls and presets |
| `src/LivePerformance.cs` | Live MIDI visualizer and PCM software synthesizer |
| `src/Program.cs` | Native executable entry point and version metadata |
| `examples/` | Original example MIDI |
| `build.ps1` | Windows build and optional tests |
| `.github/workflows/windows-build.yml` | Continuous integration |
| `docs/` | Usage and future development |

## Development

See [the roadmap](docs/ROADMAP.md) and [changelog](CHANGELOG.md). Use a feature branch for larger changes, run the tests, then merge. Bump the assembly version in `src/Program.cs` and add a changelog entry before publishing a release. Do not commit personal song libraries, copyrighted arrangements without permission, or generated executables; attach builds to GitHub Releases instead.

## Limitations and status

This version extends the v4 engine and UI. Windows compilation, hardware playback and end-to-end MuScriptor inference have not been verified in the development environment. A green CI run verifies compilation and software self-tests, not physical MIDI hardware. The optional MuScriptor transcription integration requires setup (see below); sheet music PDF import is not supported. Sustain depth and tone choices depend on the instrument's MIDI implementation.

No open-source license has been selected yet. Public visibility alone does not grant an open-source license.

## Version 5: audio transcription and advanced playback

The Audio to MIDI tab invokes the official MuScriptor CLI locally, not the hosted web service. No model is bundled. Install uv using https://docs.astral.sh/uv/getting-started/installation/ and restart Exploud's Piano. Accept the selected model's license at https://huggingface.co/MuScriptor/muscriptor-small (or medium/large) and use Hugging Face login in the tab or run `uvx hf auth login` in a terminal. Use a Hugging Face read token if prompted. Do not put tokens in this repository. Select an audio file, model and instrument detection mode, then Transcribe and import MIDI. Initial downloads need internet and disk space. CPU mode is the default; small is recommended on AMD Windows PCs. MP3/WAV recommended; AAC/M4A depend on decoder support. For audio that fails to decode, convert to WAV externally. Use only recordings you have rights to transcribe.

MuScriptor code is MIT; model weights are CC BY-NC 4.0 and subject to the model access terms. See https://github.com/muscriptor/muscriptor and the model card. Exploud's Piano does not redistribute the engine or weights. The small/medium/large options use upstream CLI flags; compatibility can change with upstream versions.

Songs / Composer now includes a seek slider, pause/resume, restart, 10-second jumps, section repeat (A/B in source seconds), channel mute/solo, drum filter, note velocity scaling, and per-song sustain override. Set mixer/loop/tone options before playback. Pause and seek silence notes and restore earlier MIDI channel settings; notes that started before the target position are not retriggered. The mixer works by MIDI channel, not by track. The velocity setting affects note attacks rather than physical master volume. Selected-sound mode skips channel 10 drums and uses the selected instrument tone across channels. Use original instruments mode to preserve MIDI program changes.

The standalone EXE launcher builds the embedded C# source on Windows; the GitHub build script produces a directly compiled EXE.

### Application icon
`assets/Explouds-Piano.ico` is generated from the user-supplied `assets/Original-icon.jpg` by conversion/resizing only for Windows icon sizes. No cropping, recoloring, redraw, or AI changes are intended. The Windows build uses `/win32icon`. Artwork ownership remains with its respective rights holders; verify redistribution rights before public release.

## Preview 3: Software instrument bank

20 original synthesized tones for Live Performance and Songs. In Songs choose Laptop / Discord audio, then select a software tone or Follow MIDI instruments (approximate General MIDI program mapping). No connected piano is needed for laptop song playback. Physical MIDI output retains its existing Sound Studio hardware controls. Laptop audio uses the live tab volume, buffer and decay settings at song start; drum channel 10 is skipped. Software audio does not implement all General MIDI effects or percussion. String, organ and wind tones sustain while held; released notes fade. Live and song audio have independent voice engines. Windows runtime and audio quality tests pending.

## Upgrade from Parsec Piano
Existing song libraries and appearance preferences use their previous local data paths to avoid losing them. The application title and executable have been renamed. Windows compilation and physical hardware testing are still pending.
