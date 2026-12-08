# Phase 1: Greybox Multiplayer MVP — Unity 6 Setup Guide

## 1. Open in Unity 6
1. Open **Unity Hub** -> **Add** -> **Add project from disk** -> select `d:\DeathNoteBG`.
2. Open with **Unity 6 (6000.0 LTS)**; Unity Package Manager will automatically resolve `com.unity.netcode.gameobjects`, `com.unity.inputsystem`, `com.unity.render-pipelines.universal`, and `com.unity.ugui`.
3. In **Project Settings -> Player -> Active Input Handling**, ensure **Input System Package (New)** (or **Both**) is selected.
4. In **Project Settings -> Graphics**, assign a URP Mobile Asset (enable **SRP Batcher**, **GPU Resident Drawer**, and **GPU Occlusion Culling**).

## 2. Create the Greybox Scene (`Assets/_Project/Scenes/CityMap_BR.unity`)
1. Create a simple greybox arena with a floor plane and 6–8 obstacle walls/blocks (for LoS occlusion testing).
2. Optional: Add a trigger box with `CoverZone` to test crouching in foliage/smoke hiding Nameplates.
3. Create an empty `NetworkManager` object with:
   - `Unity.Netcode.NetworkManager` + `UnityTransport`
   - `MatchManager` (assign a `MatchConfig` asset created via **Right-Click -> Create -> DeathNoteBR -> Match Config**)
   - `NameplateVisibilitySystem` (set `Occlusion Mask` to exclude `Ignore Raycast`)
4. Create a `MobileTouchInput` object in the scene.

## 3. Build the Player Prefab (`Assets/_Project/Prefabs/Network/Player.prefab`)
1. Create a Capsule with:
   - `NetworkObject`
   - `NetworkTransform`
   - `CharacterController`
   - `PlayerNetworkState` (assign `NameplateAnchor` above head and `EyePoint` at camera height)
   - `PlayerMovementController` (assign child `CameraPivot` containing `Main Camera` + `AudioListener`)
   - `KillValidator` (assign `AudioSource` + pen-scratch `AudioClip`)
   - `BasicFirearm` (assign `MuzzleOrigin` + `AudioSource` + gunshot `AudioClip`)
2. Register `Player.prefab` in `NetworkManager -> Player Prefab`.

## 4. Wire the HUD & Notebook Canvas
1. Add a `Canvas` with `GameHUDController`, `NotebookUI` (Parchment Keyboard buttons calling `PressLetter("A")`..`PressLetter("Z")`, `PressBackspace`, `PressClear`, `PressSubmit`, `CloseNotebook`), and `NameplateRenderer` (with a World-Space `TMP_Text` prefab).
2. Wire Host / Client / Start Match buttons to `GameHUDController.OnStartHostClicked`, `OnStartClientClicked`, and `OnStartMatchClicked`.
