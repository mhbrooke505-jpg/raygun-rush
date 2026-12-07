# Sound lab (not part of the game)

How the recorded clips in `Assets/Resources/Sfx` were made, kept so a sound can be re-cut later.
Unity ignores this folder (it is outside `Assets`).

- `downloads.txt`: the CC0 source recordings and where they came from (see also `Assets/scripts/Audio/SOUND_CREDITS.md`).
- `SfxLab.cs`: reads raw recordings and writes an analysis (every event's time and level) plus spectrogram PNGs.
- `SfxLabBuild.cs`: the recipe. For each game sound it lists which recording, which seconds, and how they were
  cleaned (high-pass under rumble, a notch on the 717 Hz whine in the loading recording), layered and looped.
  It then levels each take to the loudness of the synthesized sound it replaces, using a fast limiter with a
  -1 dBFS ceiling, and writes 16-bit mono 44.1 kHz WAVs.

## Re-cutting
Do this in a **copy** of the project, never in the real one:
1. Put the raw files in the copy's `Assets/_RawSfx/`: `fs/` (Freesound OGGs), `kimpact/` (Kenney Impact Sounds),
   `krpg/` (Kenney RPG Audio), `guns/` (H_21P, K_22P, N_30P and O_21P from the Free Firearm Sound Library).
2. Put both scripts in `Assets/_RawSfx/Editor/` there.
3. Run Unity in batch mode on the copy:
   - `-executeMethod SfxLab.AnalyzeBatch -labOut <dir> -pics "fs/;guns/"` to see where everything is.
   - Edit `Recipe()` in `SfxLabBuild.cs`.
   - `-executeMethod SfxLab.BuildBatch -sfxOut <dir>` writes `<dir>/<SfxId>/<SfxId>_NN.wav`, plus `_build.txt` and `_pics/`.
4. Copy the WAVs over the ones in `Assets/Resources/Sfx/<SfxId>/` (overwriting keeps their .meta files).
5. Run the self-test (`PrototypeSetup.RunBatch`). It checks every recorded take: mono, 44.1 kHz, no clipping,
   clean ends, seamless loops.
