# Death Note Mobile Battle Royale (`DeathNoteBG`)

An asymmetric multiplayer & bot-enabled 3D FPS Battle Royale built in **Unity 6 (`6000.6.12f1`)** with **Universal Render Pipeline (URP)** and **Unity Netcode for GameObjects (NGO)**.

Players spawn into a stylized Death Note-themed courtyard arena without knowing who holds the Death Note. **Humans** rely on deduction, line-of-sight awareness, and firearms to eliminate the hidden **Note User(s)**, while **Note Users** must read Human aliases in line-of-sight and write them into the Death Note to win.

---

## Core Gameplay & Mechanics

### Asymmetric Roles
- **Humans:**
  - Assigned a unique 4–6 letter uppercase **Alias** at match start (`AliasGenerator.cs`).
  - Armed with a server-authoritative hitscan firearm (`BasicFirearm.cs`) and a first-person pistol viewmodel.
  - Can crouch (`C` / `CROUCH` button) inside foliage/smoke **Cover Zones** (`CoverZone.cs`) to hide their overhead nameplate from Note Users.
  - Win by eliminating all Note Users or surviving until the match timer expires.
- **Note Users (Kira):**
  - Assigned secretly on the server (`PlayerNetworkState.cs`).
  - Can see floating overhead **Nameplates** (`NameplateRenderer.cs`) of Humans within **18 m** (`nameplateBaseRange`) when unoccluded by walls/cover, driven by server-authoritative line-of-sight checks (`NameplateVisibilitySystem.cs`).
  - Open the **Death Note** (`N` / `NOTEBOOK` button) to type a Human's alias (`NotebookUI.cs`):
    - Opening the Notebook locks movement and emits an **8 m** spatial pen-scratch audio cue (`penScratchAudioRadius`).
    - Submitting a valid living Human's alias triggers a **3-second Heartbeat Warning** (`notebookHeartbeatDelay`) on the victim before elimination (`KillValidator.cs`).
  - Win by eliminating all Humans.

### Solo & AI Bots
- Empty match slots up to `targetMatchPlayers` (default `6`, `minPlayersToStart = 1`) are automatically filled with server-controlled AI bots (`BotPlayerController.cs`) when `fillEmptySlotsWithBots` is enabled:
  - **Human Bots** patrol the courtyard and engage Note Users caught writing in their Notebook or anyone attacking them.
  - **Note User Bots** patrol, spot Human aliases within 18 m line-of-sight, pause with the Death Note prop visible in hand, and submit aliases to `KillValidator`.

---

## Visuals & Arena

- **Stylized Courtyard Arena (`DeathNoteMapArtBuilder.cs`):**
  - Procedural URP Lit materials and textures generated under `Assets/_Project/Art/Materials/` (cobblestone floor, ochre/cream stucco walls, wooden crates, blue metal barrels, multi-story background buildings, palm trees).
  - Death Note landmarks: **KIRA** market stall with green striped awning, hanging crimson **L** banner, **DEATH NOTE** wall sign & book prop, and overhead **Ryuk** silhouette billboard.
- **Blocky Character Rigs (`PlayerCharacterVisuals.cs`):**
  - Network-synced character outfits and hair variants (Kira Suit + brown hair, Near White outfit + white hair, Investigator outfit + black hair) with walk stride animation and a held Death Note prop when writing.
  - Hidden in local first-person view so only the local pistol viewmodel is visible.

---

## Controls

| Action | Desktop (Keyboard / Mouse) | Mobile / On-Screen HUD |
|---|---|---|
| Move | `W` `A` `S` `D` | Bottom-left Virtual Joystick |
| Look / Aim | Mouse (click viewport to lock cursor, `Esc` to unlock) | Right-side Touch Look Pad |
| Shoot (Human) | Left Mouse Button | `SHOOT` button |
| Crouch / Cover | `C` | `CROUCH` button |
| Open Death Note (Note User) | `N` | `NOTEBOOK (N)` button |

---

## Tech Stack

- **Engine:** Unity 6 (`6000.6.12f1`)
- **Render Pipeline:** Universal Render Pipeline (`com.unity.render-pipelines.universal` `17.0.3`)
- **Networking:** Unity Netcode for GameObjects (`com.unity.netcode.gameobjects` `2.2.0`) with `UnityTransport`
- **Input:** Unity Input System (`com.unity.inputsystem` `1.11.2`)
- **UI:** Unity uGUI (`com.unity.ugui` `2.0.0`) & TextMeshPro

---

## Project Structure

```text
Assets/_Project/
├── Art/Materials/                 # Generated URP Lit materials & procedural textures
├── Prefabs/
│   ├── Network/Player.prefab      # Networked player & bot prefab (rig, viewmodel, combat)
│   └── UI/NameplateText.prefab    # World-space TextMeshPro nameplate prefab
├── Scenes/CityMap_BR.unity        # Main playable Death Note courtyard scene
├── Settings/                      # DeathNoteURPAsset & UniversalRendererData
├── MatchConfig.asset              # Match rules, ranges, timers, bot fill settings
└── Scripts/
    ├── AI/                        # BotPlayerController.cs
    ├── Combat/                    # BasicFirearm.cs
    ├── Core/                      # GameTypes.cs, AliasGenerator.cs, CoverZone.cs, MatchManager.cs
    ├── Editor/                    # Phase1GreyboxBuilder.cs, DeathNoteMapArtBuilder.cs
    ├── Networking/                # NameplateVisibilitySystem.cs
    ├── NoteUser/                  # KillValidator.cs, NameplateRenderer.cs, NotebookUI.cs
    ├── Player/                    # PlayerNetworkState.cs, PlayerMovementController.cs,
    │                              # PlayerCharacterVisuals.cs, MobileTouchInput.cs
    └── UI/                        # GameHUDController.cs, MobileControlsUI.cs
```

---

## Quick Start in Unity

1. Open the project folder in **Unity `6000.6.12f1`** (or newer Unity 6).
2. *(Optional / First-time rebuild)* In the Unity top menu, click **DeathNoteBR → Build Phase 1 Greybox Scene & Prefabs** to regenerate `DeathNoteURPAsset`, procedural textures, `Player.prefab`, `NameplateText.prefab`, and `CityMap_BR.unity`.
3. Open `Assets/_Project/Scenes/CityMap_BR.unity`.
4. Press **Play (▶)** in the Unity Editor.
5. Click **Start Match (vs Bots)** in the top-right HUD (auto-starts Host and spawns AI bots).
