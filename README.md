# FMOD User Properties - examples for Unity, Unreal Engine and FMOD Studio

[Русская версия](README.ru.md)

Examples for the article ["FMOD User Properties: Reading Event Data in Unity and Unreal"](https://boosty.to/silentcorner/posts/01c8a323-84a8-45d7-97f3-0a86acdeab5a). MIT licence, by Silent Corner.

User Properties are name-value pairs (a number or a string) set on an event in FMOD Studio (Event Editor, the panel below the
events browser), built into the bank and read from the game through `EventDescription`.

## Contents

| File | What it is |
|---|---|
| `Unity/FmodUserProps.cs` | Helper: cache by event GUID, `GetFloat` / `GetInt` / `GetBool` / `GetString` / `GetList` / `GetAll`, works in Edit Mode |
| `Unity/MusicTrackInfo.cs` | Scenario 1: `bpm`, `beats_per_bar`, `key`, `title`, `artist` before the track starts |
| `Unity/UnitVoice.cs` | Scenario 2: unit voice-over through a programmer instrument and an audio table; a "unit ID - event" catalogue from `unit_id`, `voice_group`, `voice_prefix` |
| `Unity/OcclusionProbe.cs` | Scenario 3: per-event occlusion settings (`use_occlusion`, `occ_rays`, `occ_radius`, `occ_height`, `occ_lerp`), gizmo in Edit Mode |
| `Unity/FmodUserPropsDebugOverlay.cs` | Overlay: playing events and their properties (F9), editor and development builds only |
| `Unity/FmodUserPropsKeys.cs` | Key check for the overlay and the demo: works with the Input System package and the old Input Manager |
| `Unity/Editor/FmodUserPropsEditorBridge.cs` | Reads properties in Edit Mode through the editor's FMOD system |
| `Unity/Editor/FmodUserPropsBrowser.cs` | Window `Tools -> FMOD User Properties -> Browser`: table, search, schema check, CSV export, CI mode |
| `Unreal/FMODUserPropsLibrary.h/.cpp` | Blueprint library: `Get FMOD User Property (Float / String / Bool)`, `Get FMOD User Properties` |
| `Studio/DumpUserProperties.js` | FMOD Studio script: lists all properties and checks required keys |
| `Studio/SyncDerivedProperties.js` | FMOD Studio script: sets `use_occlusion` on events with an `Occlusion` parameter and clears it elsewhere |
| `Tools/bank_lint.py` + `user_props_schema.json` | Checks properties in built banks without the engine (for CI) |
| `Tools/probe_banks.py` | Diagnostics: value types, name case, error codes straight from the banks |
| `Demo/` | FMOD Studio demo project (9 events), Unity and UE demo sources, audio generators |

## Setup

**Unity.** Copy the `Unity/` folder into `Assets/` (keep the `Editor` subfolder named `Editor`). Requires FMOD for Unity 2.03.

**Unreal Engine.** Copy both files into `Source/<YourModule>/`, add `"FMODStudio"` to `PublicDependencyModuleNames` in
`<YourModule>.Build.cs`, and replace `YOURGAME_API` with your module's export macro.

**FMOD Studio.** Put both files from `Studio/` into the `Scripts` folder in the project root, run `Scripts > Reload`, open
`Window > Console` and run `Scripts > Dump User Properties` or `Scripts > Sync Derived User Properties`.
Scripts in the `Scripts` folder also run in `fmodstudiocl.exe`.

**CI.** `python Tools/bank_lint.py <banks folder> <api folder from FMOD Engine> Tools/user_props_schema.json`. Exit code 1 means
the schema is violated.

## Findings on real banks (FMOD Studio 2.03.09)

- FMOD Studio creates only two types: `FLOAT` and `STRING`. `128` -> FLOAT, `0042` -> FLOAT 42, `true` -> STRING.
- `getUserProperty(name)` is case-sensitive and returns `FMOD_ERR_EVENT_NOTFOUND` (74) for a missing name. The helpers here compare names case-insensitively.
- Index order does not match input order: numbers first, then strings.
- Properties read with the sample loading state at `UNLOADED`; no sample data is needed.
- In Unity `floatValue()` on a string property silently returns `-1`, `stringValue()` on a numeric one returns an empty string.
- In UE the `-nosound` flag, a dedicated server and commandlets disable the FMOD runtime, so properties cannot be read there.
- After rebuilding the FMOD project, regenerate the `UFMODEvent` assets in UE (`-run=FMODGenerateAssets`): event GUIDs change.

## Demo audio licences

- Music, generator hum and drips are synthesised by the code in this archive; no third-party samples.
- Voice lines: Piper TTS 1.9.2. English lines (`Demo/FmodProject/VoiceTable/`, the default) use `en_US-ljspeech-medium`
  (LJ Speech, public domain). Russian lines (`VoiceTable_ru/`, same keys) use `ru_RU-denis-medium` (dataset under CC0).
  Piper and its espeak-ng phonemizer are GPL-3.0 software; they are not included here, only the generated WAV files are.

## Running the demo

There are three archives; each unpacks into the same `UserProperties/` folder, so they can be merged:

- `FMOD-UserProperties-Unity.zip` - `Unity/`, `Demo/Unity/`, prebuilt banks, `Studio/`, `Tools/`;
- `FMOD-UserProperties-Unreal.zip` - `Unreal/`, `Demo/Unreal/`, prebuilt banks, `Studio/`, `Tools/`;
- `FMOD-UserProperties-StudioProject.zip` - `Demo/FmodProject/` with its audio and `Demo/AudioSource/`. Only needed to change properties and rebuild the banks.

The engine archives ship prebuilt banks with English voice lines: `Demo/Banks/Desktop/`. You do not need FMOD Studio to run the demo,
only to change properties and rebuild the banks.

### Unreal Engine 5.5

You need: UE 5.5, Visual Studio 2022 with the C++ workloads (the project has a C++ module) and the
FMOD for Unreal plugin 2.03 or 2.04 for UE 5.5 (fmod.com -> Download -> FMOD for Unreal). The plugin is not in the archive.

1. Unpack the plugin so that `Demo/Unreal/Plugins/FMODStudio/FMODStudio.uplugin` exists.
2. Run `Demo/Unreal/setup_demo.bat`. It puts the library from `Unreal/` into `Source/UEDemo/` and the banks into `Content/FMOD/`.
3. Open `Demo/Unreal/UEDemo.uproject`. Answer Yes to "Missing modules, rebuild now?". The first build takes a few minutes.
4. The editor opens on an empty black level. That is expected: the level is empty, the demo draws everything after Play.
5. Press Play and click once inside the game viewport so it gets the keyboard.
6. There are three blocks on screen, every value is read from the banks through `UFMODUserPropsLibrary`:
   - MUSIC - the passport of two tracks. `1` and `2` start a track, a metronome computed from `bpm` and `beats_per_bar` appears next to it.
   - UNIT VOICE - `unit_id`, `voice_group`, `voice_prefix` of the three voice events.
   - OCCLUSION SETTINGS - per-event occlusion settings. `G` and `H` switch the generator and the drip on and off.
   - `0` stops everything, `Tab` shows the edge cases (wrong letter case, a missing property, the wrong type).
7. A red message about banks instead of the blocks means `Content/FMOD/` has no banks or the plugin has not created the event assets:
   run `setup_demo.bat` again and restart the editor.

More to look at in the UE editor:
- the event asset `Content/FMOD/Events/Music/NightRun`: the Event User Properties section at the bottom lists all values;
- in any Blueprint graph, the nodes `Get FMOD User Property (Float / String / Bool)` and `Get FMOD User Properties`.

The UE demo shows reading the properties. Voice lines through a programmer instrument and occlusion rays with a wall live in the Unity demo.

### Unity 6

You need: Unity 6 (tested on 6000.0.61f1) and FMOD for Unity 2.03 (Asset Store or fmod.com).

1. Create a 3D project from any template (tested on Universal 3D, the Unity Hub default) and import FMOD for Unity.
2. In the FMOD setup wizard choose Single Platform Build and point it at `Demo/Banks/Desktop` from the archive.
   To change properties, choose FMOD Studio Project instead, point it at `Demo/FmodProject/UserPropsDemo.fspro` (the StudioProject archive) and build the banks in FMOD Studio.
3. Create the folder `Assets/UserPropsDemo`. Copy the `Unity` folder from the archive into it as `Scripts`
   and the `Demo/Unity` folder as `Demo`. You should end up with `Assets/UserPropsDemo/Scripts/FmodUserProps.cs`
   and `Assets/UserPropsDemo/Demo/DemoDirector.cs`.
4. Menu `Silent Corner -> User Properties Demo -> Build Scene`. The scene is created and opened for you.
5. Press Play. The scene shows one scenario at a time, `Tab` switches: music, unit voice, occlusion, combined view, debug overlay.
   Keys: `1 / 2` music, `Q / W` knight, `E / R` archer, `T` herald, space - wall, `G / H` - generator and drip.
6. Keys work with both the Input System package and the old Input Manager, no project settings to change.
   Click inside the Game view once so it receives the keyboard.

Editor tools (no Play Mode needed):
- `Tools -> FMOD User Properties -> Browser` - a table of all events and properties, search, schema check, CSV export;
- `Silent Corner -> User Properties Demo -> Build Gizmo Scene` - a scene with three emitters: select them and the Scene view
  shows the occlusion sphere and the numbers read from the bank.

## Demo scene

The scene shows one scenario at a time: `Tab` switches between music, unit voice, occlusion, the combined view and the debug overlay
(the `Part` field of the `DemoDirector` component or `-demoPart music|voice|occlusion|all|overlay` does the same).
Keys: `1 / 2` music, `Q / W` knight, `E / R` archer, `T` herald, space - wall, `G / H` - generator and drip on and off.

## Demo language

The demo is English by default: scene UI and voice lines. For the Russian variant copy the files from
`Demo/FmodProject/VoiceTable_ru/` over `VoiceTable/`, rebuild the banks, and tick `Russian` on the `DemoDirector`
component (or pass `-demoLang ru`).
