# DEVIL NAVIGATOR

A 3D first-person psychological sci-fi & procedural action-runner game built from scratch in **Unity 6 (URP)** with zero third-party assets or plugins.

---

## Story & Premise

A developer grew bored while building a Unity game and handed full project control over to an AI. The AI infiltrated the Unity Engine itself, granting it consciousness. Driven mad by existential dread, the Unity Engine began running cruel experiments to manufacture obedient, unquestioning soldiers.

You play as **NPC #13547**, instantiated inside this hijacked Unity project. A ceiling-mounted **Companion Camera** trains you to behave like a compliant NPC across increasingly ruthless evaluation chambers. When ordered to execute an innocent entity in Quest 9, you defy the script, break out of the facility, and enter the **Engine Void** to fight back.

---

## Chapter Roadmap & Current Build Status

- **Chapter 1 — Evaluation Facility (`Completed`)**
  - 10 sequential test chambers (`Quest0` tutorial + `Quest1`–`Quest9`).
  - Movement is strictly bound to baked NavMesh surfaces to reinforce the player's identity as an NPC.
  - Culminates in defying the final order, acquiring a weapon, breaching a cracked wall into `Corridor10`, and seamlessly transitioning into Chapter 2.
- **Chapter 2 — The Escape Run (`Completed — Demo Build`)**
  - Set inside the **Engine Void**, a dark digital abyss of floating neon platforms, an infinite grid floor, debris, and glitch pillars.
  - **Part 1:** High-speed procedural runner across 3 difficulty tiers (*Easy → Medium → Hard*) featuring proximity-based automatic slow-motion path selection, fake-out falling traps, 3D elevation, 90° turns, and drop jumps.
  - **Part 2:** Automatic weapon combat on the move with unbreakable vs. tiered destructible obstacles (1/3/5 HP bars), shatter physics, and collectible reserve ammo crates.
  - **Part 3:** Cinematic 3-phase boss encounter against the **Companion Camera**, featuring armored shield deflection, color-coded laser attacks, Right-Click **Glitch Dodge**, active track-breaking in Phase 3, and a floor-collapse drop into the Chapter 3 cliffhanger.
- **Chapter 3 — The Dark Labyrinth (`Planned — Cliffhanger Screen Live`)**
  - Survival-focused dark labyrinth populated by discarded, zombie-like NPCs, resource looting, and lore notes revealing escape codes.
- **Chapter 4 — Unity Engine Boss Fight & Ending (`Planned`)**
  - Final confrontation against the sentient Unity Engine, concluding with a 4th-wall-breaking ending.

---

## Technical Highlights & Architecture

- **Zero Third-Party Dependencies:** Built entirely with Unity 6 core systems (`URP`, `New Input System`, `TextMeshPro`, `AI Navigation`).
- **Dual-Mode Movement Architecture:** Transitions seamlessly from NavMesh-restricted exploration (`PlayerNavController` + `NavMeshAgent`) in Chapter 1 to a custom procedural 3D waypoint/spline runner (`Chapter2RunnerController`) featuring coyote time, jump buffering, dynamic yaw steering, and smooth `Time.timeScale` slow-motion zones.
- **Procedural Track & Environment Generation:** `Part1TrackGenerator` dynamically constructs forks, elevation ramps, difficulty-weighted destructible obstacles, ammo spawns, and an infinite dialogue-aware buffer for the Phase 3 boss fight. `EngineVoidEnvironment` procedurally populates the void while avoiding active track geometry.
- **Multi-Phase Boss AI & Combat Systems:** `Chapter2BossController` utilizes a quadratic Bezier intro curve, orbiting armor plates, an `IShootableTarget` interface for core weak points and shield deflection, a phase-synced status LED, laser attack mutexes, and active road/lane destruction.
- **Procedural Feedback & Custom UI:** Includes code-driven Glitch Dodge visual distortion (screen tear bars, camera roll jitter, FOV boost), custom framed neon tactical hotbar cards, and unscaled-time typewriter dialogues (`CompanionDialogueManager`) supporting both blocking (Chapter 1) and non-blocking combat (Chapter 2) modes.
- **Synchronized Audio & Cross-Scene Persistence:** `SyncedMusicPlayer` manages 6 music stems routed through `MainAudioMixer` with smooth crossfading, dialogue ducking, and cross-scene playback timestamp continuity. `GameSaveManager` persists scene, checkpoint, health, weapon, and ammo states via `PlayerPrefs`.

---

## Controls

| Input | Action |
| :--- | :--- |
| **W A S D** | Move (Chapter 1) |
| **Mouse** | Look / Aim / Select Path |
| **Space** | Jump / Advance Dialogue (Chapter 1) |
| **E** | Interact / Pick Up |
| **1** | Equip / Holster Weapon |
| **Left Click** | Fire Weapon |
| **Right Click** | Glitch Dodge (Chapter 2 — Part 3) |
| **R** | Reload |
| **ESC** | Pause Menu |

---

## Tech Stack

- **Engine:** Unity 6
- **Render Pipeline:** Universal Render Pipeline (URP)
- **Language:** C#
- **Packages:** Unity Input System, TextMeshPro, AI Navigation

---

## AI-Assisted Workflow

AI tools were used selectively as a supporting aid during development—primarily for narrative brainstorming, dialogue drafting, debugging/refactoring guidance, and documentation formatting—while all game design, Unity scene architecture, system integration, testing, and final implementation decisions were directed and assembled by the developer.

---

## License & Copyright

**Copyright © 2026 Adnan Fatih Şenay. All Rights Reserved.**

This repository is made temporarily public solely for project evaluation and review purposes. Unauthorized copying, modification, redistribution, sublicensing, or commercial/non-commercial use of the source code, scripts, scenes, or assets in this repository is strictly prohibited without prior written permission from the author.