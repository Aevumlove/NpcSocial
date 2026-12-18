**English** | [简体中文](README_zh.md)

# NpcSocial (`v0.1.5`)

An in-game **dual-identity AI social platform + 3D physical NPC interaction** mod for *Secret Flasher Manaka* (`BepInEx 6 IL2CPP`).

Now available in **English and Simplified Chinese** (with a one-click in-game language switcher in Settings, plus dedicated English-default `NpcSocial_en.dll` and Chinese-default `NpcSocial.dll` release builds). No external Node.js server required — ships as a single DLL. Works out of the box with built-in local fallback replies when no API key is configured, and unlocks full LLM conversations, async relationship/memory judging, multimodal vision recognition, and live community feed generation when connected to any OpenAI-compatible endpoint.

> **Installation Note for English Players**: Download **`NpcSocial_en.dll`** from Releases and drop it into `BepInEx/plugins/` (or switch `Display & AI Language` anytime at the top of Settings). Remove the other DLL so you don't run two copies of the plugin at once.

---

## Core Features

- **Dual-Identity Social System (`Message` / `Skyline`)**:
  - **Real-Life Side (`Message`)**: Private DMs and group chats with real-life acquaintances (`Rin Fujiwara` / `藤原凛`, `Aya Shiraishi` / `白石彩`, etc.), tracking Affection, Trust, Desire, and **Suspicion**. Rising suspicion triggers confrontation crisis cards (`Deny` / `Deflect` / `Confess`) whose dialogue adapts dynamically depending on whether you actually have notoriety on Skyline.
  - **Secret Online Side (`Skyline`)**: Anonymous account `M-chan` (initial partner `Ren`), supporting posts, photo attachments, a live Top-5 trending topic board, comments, likes, search, user blocking, and exposure risk tied back to real life.
- **Mixed-Gender AI Background Community & Lazy Promotion**: Background NPCs periodically publish lifelike posts and interact; open any background user's profile and chat directly to promote them into a persistent contact whom you can invite into the 3D scene.
- **3D Free Camera (`P` key) + Local Album + Face Mosaic + AI Vision**: Tap `P` for live-time snapshots or hold `P` for time-stop framing (works in Apartment scenes too, with optional shutter flash). Photos are saved locally, support one-click face mosaic / revert, manual AI description editing, `[18+]` toggling, and are recognized by NPCs when shared in DMs or posts.
- **Passerby Witness Candid Photos**: Exposing in public while uncovered by a closed coat/hoodie and spotted by a real nearby passerby with unobstructed eye-to-player `Physics.Raycast` line-of-sight can trigger a silent passerby snapshot posted onto Skyline.
- **3D Physical NPC Interactions**: Invite contacts into public stages to walk over, chat face-to-face, hang out together (with **cross-stage following** and date spot reactions), take co-photos, ask them to **keep lookout** (excluding the companion NPC when scanning nearby passersby), take on **3 live dares**, and optionally enable `EnableIntimateMode` at high relationship tiers.
- **Shortcut & Undress Guard While Typing**: Suppresses vanilla menus, `PhotoMode` (`B`), `CMv2` hotkeys, and clothes open/close/drop actions (`PlayerClothesAction` / `PlayerClothes` / `CosplayAsCoat`) while the overlay is open so typing never accidentally strips your character.
- **Dual Writer / Judge Models & Custom System Prompt (`[AI_Prompt]`)**: Configure separate Writer and Judge/Vision endpoints, plus custom system prompt injection (`prepend` / `append` / `replace`) directly in Settings or via multi-line `BepInEx/config/NpcSocial/custom_prompt.txt`.

---

- **AI Cost Reference**: Continuous 1-week high-frequency testing (chat, async judging, vision recognition, ambient posts) cost only **~¥0.28 RMB total** (~$0.04 USD). Free cloud tiers (e.g., Zhipu `glm-4-flash` / `glm-4.7-flash`) and local Ollama work out of the box at ¥0 cost, and the built-in **Do-Not-Disturb** topbar toggle pauses all background AI calls on demand.

---

## Changelog (`v0.1.5`)

- **Full English & Simplified Chinese Bilingual Support (`Loc.cs`)**: Localized all phone UI views, OS home screen, settings, album/camera HUD, 3D beacon HUD, NPC interaction menus, starter save/presets, ambient community posts/comments, Judge/Vision prompts, System Prompts, and offline fallback replies.
- **One-click Runtime Language Switcher (`[General] Language`)**: Switch immediately between English and Simplified Chinese at the top of Settings (persisted to `NpcSocial.cfg`), and released dual binaries (`NpcSocial_en.dll` defaulting to English + `NpcSocial.dll` defaulting to Simplified Chinese via `-Lang en` / `DEFAULT_LANG_EN`).
- **API URL Auto-Completion & HTML Error Diagnostics**: Automatically completes `/v4` (e.g., Zhipu BigModel) and bare host URLs to `.../chat/completions`, and detects HTML proxy/404 pages instead of throwing `JsonReaderException` on test/chat requests.

### Previous (`v0.1.4`)

- **One-click Do-Not-Disturb / Pause Background mode (`PauseBackgroundEvents`)**: Persistent toggle in the topbar & Settings that pauses ambient encounters, proactive DMs, scheduled feed generation, and passerby witness snapshots (zero background unread spam or token usage while manual actions remain available).
- **Soft integration with `SfmFix.VisualExposure`**: Zero-dependency reflection bridge (`VisualExposureBridge.cs`) automatically detects `SfmFix.VisualExposure.dll` and feeds real visual ray/pixel exposure into witness candid shots, lookout alerts, dares, and companion exposure checks (toggleable in Settings).
- **Expanded NPC memory & conversation context + 3 presets**: Raised contact memory cap to 60 entries (200 chars each), DM storage to 300 messages, room storage to 240 messages; expanded default 1v1 context to 24 memories + 40 chat messages (switchable in Settings up to 60 memories / 100 messages) and injected the last 20 room messages + speaker memory into group chats.
- **Thinking-model compatibility & clearer test diagnostics**: Automatically disables `thinking` for Zhipu `bigmodel.cn` / `glm-4.5~4.7` models, strips `<think>...</think>` blocks, enlarges test `max_tokens`, and surfaces reasoning-truncation errors.

### Previous (`v0.1.3`)

- **Fixed close button (`×`) camera/cursor lock**: Tracked whether opening the overlay closed the vanilla in-game menu and forced cursor re-lock/hide on close.
- **Fixed closed-coat / short-skirt exposure false positives**: Filtered out `SFM_custom_mission_v2`'s permanent standing `HipCrouch` flag and closed coat/hoodie coverings across lookout alerts and companion suspicion checks; lookout alerts now notify only on risk escalation or genuine recovery.
- **Fixed hair/face misalignment in photos & enabled Apartment photography**: Paused `LookAtController` during photo framing, cleared `PhotoModeBehaviour.heldBones` when unpaused so `DynamicBone` hair stays synced with the head, cloned the main game camera with unified `cullingMask = 205520855`, and unlocked `Apart` scene photography.
- **Upgraded photo, face mosaic & privacy flow**: Fixed empty scenery shots being flagged NSFW, added white shutter flash (`EnableShutterFlash`), added head-bone-projected face mosaic in album/composer/witness shots (`WitnessAutoMosaicFace`), added witness back-shot detection, added manual AI description editor & `[18+]` toggle, and improved player self-recognition in Vision/DM prompts.
- **Skyline trending board & lifelike NPC posts**: Added Top-5 trending topic board with tag filtering and heat boost, streamlined AI ambient feed prompts (fixing `TaskCanceledException` timeouts) with casual colloquial fallback posts, aligned author header spacing, and improved AI failure diagnostics & group-chat replies.

### Previous (`v0.1.2`)

- **Fixed false-positive witness candid shots (`BaseDetection` bug & closed coats)**: Stopped misusing `PlayerData.BaseDetection >= 0.42` (nudity level) as NPC detection; closed coats/hoodies now suppress witness triggers, and a candid photo now requires an actual noticing non-companion NPC plus clear eye-to-player `Physics.Raycast` line of sight.
- **Fixed false-positive lookout alerts**: Lookout mode now checks actual other NPC sight/strangeness state instead of `PlayerData.BaseDetection`.
- **Blocked clothes-stripping hotkeys while typing**: Gated `PlayerClothesAction.OpenClothes/CloseClothes`, `PlayerClothes.DropClothes/OnChangeClothes`, and optional `CosplayAsCoat` update loops while the social UI is open.
- **Spawn transition guard**: Prevented inviting NPCs during `PlayerData.stagechanged` transition frames.

---

## Requirements

- **Game Version**: *Secret Flasher Manaka* `v1.1.3` (`Unity 2022.3.62`, IL2CPP)
- **Required Dependencies**:
  - `BepInEx 6 (Unity.IL2CPP)` — `be.788+` recommended
  - `SFM_custom_mission_v2.dll` (`v2.4.0`) — phone app entry point, fonts, and NPC/player helpers
- **Optional Compatibility**:
  - `SfmFix.VisualExposure.dll` — automatically linked via reflection when present for accurate visual line-of-sight & exposed-part detection
  - `PhotoMode.dll` & `CosplayAsCoat.dll` — suppressed while the NpcSocial UI is open so typing never triggers PhotoMode or undress hotkeys

---

## Project Structure (24 `.cs` Source Files)

| File | Responsibility |
|---|---|
| `Plugin.cs` | BepInEx plugin entry point, config bindings (`General` / `Controls` / `UI` / `Gameplay` / `AI` / `AI_Judge` / `AI_Prompt`), explicit Harmony patch registration |
| `Loc.cs` | Bilingual localization core (`zh` / `en`), `DEFAULT_LANG_EN` support, player aliases, and channel labels |
| `SocialModels.cs` | Data models for saves, contacts, posts, comments, album photos, ambient accounts, and chat rooms |
| `SocialStore.cs` | Thread-safe `save.json` persistence, default presets, appearance pools, and ambient-to-contact promotion |
| `ChatService.cs` | OpenAI-compatible Writer/Judge/Vision HTTP client, async relationship/suspicion/memory judging, custom prompt injection, and crisis resolution |
| `NpcPresenceManager.cs` | 3D `Object_NPC` spawning (`IncRef`/`DecRef`), pathing, native interaction menu, lookout detection, cross-stage following, and dares |
| `NpcBeaconHud.cs` | Compact, translucent 3D nameplate pill & top-right status chip (auto-hides within `4.8m`) |
| `AmbientDirector.cs` | Random encounters, proactive DMs, and scheduled AI background community posts |
| `WitnessPaparazziDirector.cs` | Public exposure passerby candid photography with `Physics.Raycast` occlusion checks |
| `PhotoService.cs` | Off-screen virtual camera rendering and local PNG album storage |
| `PhotoCameraDirector.cs` | `P`-key free camera controller (WASD, look, zoom, time-stop) |
| `VisualExposureBridge.cs` | Zero-dependency reflection bridge to `SfmFix.VisualExposure` visual detection API |
| `SocialApp.cs` | App button registration inside `SFM_custom_mission_v2` phone GUI |
| `SocialOverlay.cs` | Overlay open/close lifecycle, cursor lock/visibility preservation, and anti-bleed input grace window |
| `SocialOverlayView.cs` | Main shell, top bar, home screen, input focus detection, and global key handling |
| `SocialOverlayView.Feed.cs` | Skyline / local feed stream, post composer, and post detail view |
| `SocialOverlayView.Chat.cs` | DM list, bubble chat view, exposure crisis cards, and multi-NPC group chat rooms |
| `SocialOverlayView.Album.cs` | Local photo album browser, lightbox viewer, AI vision trigger, and photo picker |
| `SocialOverlayView.Extras.cs` | Notifications center, user profile pages, and background-user promotion |
| `SocialOverlayView.ProfileSettings.cs` | Profile editor, Writer/Judge AI settings, `[AI_Prompt]` controls, and granular data reset |
| `UiKit.cs` | UGUI / TextMeshPro builder utilities |
| `ActionFactories.cs` | IL2CPP `UnityAction` / `Il2CppSystem.Action` delegate bridges |
| `InputAndCursorPatch.cs` | Cursor, camera lock, `InputResolver`, `InputManager`, menu, and `CMv2`/`PhotoMode` shortcut-isolation Harmony patches |
| `TickPatch.cs` | `PluginGUI.Update` hook driving main-thread dispatch and subsystem ticks |

---

## Building from Source

This project targets **C# 5 (`/langversion:5`)** using the built-in .NET Framework `csc.exe` compiler while referencing the game's `.NET 6` and `BepInEx\interop` assemblies — no separate Visual Studio or full .NET SDK installation required:

```powershell
# Simplified Chinese default -> bin\NpcSocial.dll
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\Games\SecretFlasherManaka" -Lang zh

# English default -> bin\NpcSocial_en.dll
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\Games\SecretFlasherManaka" -Lang en
```

Or via environment variable:

```powershell
$env:SFM_GAME_DIR = "D:\Games\SecretFlasherManaka"
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

If your `.NET 6` shared runtime is not under `C:\Program Files\dotnet\shared\Microsoft.NETCore.App\6.*` (and not bundled under `<GameDir>\dotnet`), pass `-DotNetDir "C:\path\to\dotnet6"`.  
Output is written to `bin\NpcSocial.dll` (or `bin\NpcSocial_en.dll` with `-Lang en`). Copy one into `<GameDir>\BepInEx\plugins\` to install.

---

## Contributor & IL2CPP Guardrails

Issues and PRs are welcome! Before modifying core systems, please keep these IL2CPP pitfalls in mind:

1. **Keep C# 5 syntax**: `build.ps1` compiles with `/langversion:5`. Avoid `?.`, `$""` interpolation, `out var`, expression-bodied members, and pattern matching.
2. **`Object_NPC` Reference Counting**: `SFM_custom_mission_v2.Objects.Object_NPC` inherits from `ProgramReferencedObject`. Always call `IncRef()` right after spawning and `DecRef()` on cleanup, or `Engine.CleanupObjects()` will destroy the NPC on the next frame.
3. **Avoid risky low-level Harmony detours**:
   - Do **not** hook `CursorController.OnUpdate` (triggers `AccessViolationException / 0xc0000005` on frame 1 in some environments).
   - Do **not** globally hook `ButtonControl.get_isPressed` / `get_wasPressedThisFrame` or `UnityEngine.Input.GetKey*` (causes `STACK_OVERFLOW` on `BepInEx 6.0.0-be.738` and breaks `TMP_InputField` text entry).
   - Block shortcuts at the game-logic layer (`InputManager.IsDown*`, `*View.Open`, `InputResolver.Resolve`) using an explicit patch list rather than reflection over the entire assembly.
   - Avoid `Camera.allCameras` (`unity-libs` and `interop` signatures differ and throw `MissingMethodException` at runtime).
4. **Keep secrets out of Git**: Never commit `*.cfg`, API keys, `save.json`, or screenshots.

---

## License

Licensed under the [MIT License](LICENSE). Feel free to fork, adapt, and submit pull requests.
