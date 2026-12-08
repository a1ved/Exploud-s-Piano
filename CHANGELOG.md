# 1.0.0 — Launch repository

- Rename the application, UI, build output and documentation to Exploud's Piano, based on preview 4.
- Update the application icon to the user-supplied raw Exploud image; convert only to Windows `.ico` sizes.
- Bump assembly version to 1.0.0.0.
- Keep existing preview-4 audio, MIDI, UI, piano-roll, live-performance, and hardware-tone features intact.
- The repository is launch-ready, but the Directly compiled Windows executable still needs to be built on a Windows machine with .NET Framework 4.x using `build.ps1`.

# 1.0 preview 4 (0.9.3)

- Direct hardware tone selector on Songs; bank/program override reapplied after seek.
- Shared laptop audio stream and keyboard visualization for live input and MIDI backing tracks, with independent note state and track volume.
- Basic Windows DLS sample-bank playback with synth fallback; preserve Warm Synth Pad and Soft Keys.
- Add synthetic DLS parser/render self-test (not run here). Native launcher built; Windows compilation and hardware/audio testing pending.

# 1.0 preview 3 (0.9.2)

- 20 software instruments with tone-specific envelopes.
- Laptop MIDI song output with selected tone or approximate per-channel General MIDI programs.
- Software playback works without a hardware output; existing physical MIDI route retained.
- Added synth catalog, release and program mapping self-tests (not yet executed on Windows).

# 1.0 preview 2 (0.9.1)

- Natural live sustain decay, pitch-dependent tails, Short/Natural/Long profiles and faster smooth damper release.
- Added sustain envelope regression tests; Windows testing pending.
- Existing note editor, UI, and original icon retained.

# 1.0 preview (0.9.0)

- Editable piano roll: move, resize, precise pitch, velocity, timing and channel, add/delete, undo/redo, save as independent MIDI copy.
- New raw user-provided icon.
- Windows runtime validation and remaining proposed launch QoL features pending.

# Changelog

## 5.5.0 — Fullscreen & appearance
- Borderless fullscreen on current display with F11, footer toggle and Escape; restore previous window placement.
- Appearance dialog: light/dark workspace, accent palettes and custom color, angular/rectangular controls, full/compact/focus navigation, startup fullscreen.
- Persistent local preferences, reset defaults, footer mode picker, Ctrl+1–6 mode shortcuts and Ctrl+, for appearance.
- Native HWND kept during fullscreen transition; existing MIDI/audio code and original purple icon preserved.
- Preferences round-trip self-test added; Windows runtime verification pending.

## 5.4.0 — Ultimate UI
- Six color-coded mode tiles, angular banner, and persistent MIDI status strip.
- Custom painted buttons with hover, focus, selected and disabled states; native button actions retained.
- Larger workspace and scrollable mode navigation.
- Original purple icon, existing MIDI and audio engines, local library path, and transcription integration retained.
- Windows UI/runtime verification pending.

## 5.3.0 — Icon refresh
- Replace only application artwork with the supplied purple image, preserving its aspect ratio.

## 5.3.0 — Smooth Live Audio
- Event-driven 48 kHz audio queue with FIFO buffer refill and optional MMCSS scheduling.
- Responsive, Balanced and Stable buffer profiles; buffer starvation diagnostics.
- Smoother attack/release, decaying harmonic attack, volume ramping, and soft limiting.
- Short MIDI command handoff; voice-oriented rendering and fading voice replacement.
- Reduced keyboard display refresh work; preserved original icon and existing features.
- Expanded offline synth self-tests for attack, decay, sustain, voice limits and volume ramping (run on Windows).

## 5.2.0
- Live Performance tab with 88-key activity display, note and velocity readout.
- Native Windows PCM software audio for incoming MIDI, three synthesized tones, volume and independent virtual sustain.
- Test audio and panic controls, audio device error reporting, synth self-test.
- Existing MIDI output and song features retained; software audio does not yet render imported songs.

## 5.1.0
- Scrollable piano roll with actual MIDI note timings, durations, channel colors, pitch labels, hover details, playhead, zoom, fit-song and click-to-seek.
- Follow-playback toggle, A–B highlight, independent channel view and muted-note styling.
- Note pairing self-test for overlapping notes, zero-velocity note-offs, channel separation and missing note-offs.

## 5.0.0
- Optional local MuScriptor CLI integration with model selection, instrument conditioning, quantization, progress log and MIDI library import.
- Pause/resume, seek, restart, 10-second skip, A–B loop, MIDI channel mixer, drum exclusion, velocity scaling and song sustain override.
- Playback transformation self-tests and preserved v4 MIDI engine.

## 4.0.0 — GitHub baseline
- Preserved v4 sustain, loopback, song playback, composer and tone profiles.
- Added a native C# entry point, Windows build script, automated build and tests, and documentation.
- Kept generated executables and private music out of version control.
- Windows compilation and physical hardware testing are pending.

## 3.0
- Renamed to Exploud's Piano; added MIDI song library, playback and composer.

## 2.0
- Added adjustable sustain value and extra note hold.

## 1.0
- Initial Casio Sustain virtual pedal and MIDI loopback.

### v5.2 icon update
- Use the supplied original artwork as the executable and window icon, without artistic alterations.
