<div align="center">

![Hostel Warden's Night](docs/screenshots/main-menu.jpg)

# HOSTEL WARDEN'S NIGHT

**Block C. 2:00 AM. Eight doors. Not all of them are students.**

![Unity 6.3](https://img.shields.io/badge/Unity-6.3_URP-111?logo=unity&style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-111?style=for-the-badge)
![Horror](https://img.shields.io/badge/Horror-8b0000?style=for-the-badge)

[![Download for Windows](https://img.shields.io/badge/DOWNLOAD_FOR_WINDOWS-v1.0-8b0000?style=for-the-badge)](https://github.com/rishitsharma017/HostelWardensNight/releases/latest)

</div>

---

You are the night warden of an old boys' hostel. Your job is a room check: knock on all eight doors before 4:00 AM and confirm that every student is where he should be.

Someone answers every door. Some of them aren't students.

![The corridor](docs/screenshots/corridor.jpg)

---

### Knock. Look. Decide.

When a door opens, compare whoever is standing there with the register: his name, his face, his ID photo. **Mark him present**, or **lock the door**.

![A student answers the door](docs/screenshots/student-at-door.jpg)

Every fake has exactly one thing wrong with it. It might be a wrong name, a face that doesn't match the photo, red eyes, a head turned too far, a creepy line, or the way it leans toward you. Or it might cast **no shadow** under your flashlight.

![The hostel register](docs/screenshots/register.jpg)

---

### The phone

An old phone sits on the warden's desk. It rings twice a night. The last warden has new rules for you, and some of the things behind the doors will break them.

![The phone](docs/screenshots/phone.jpg)

---

### The corridor remembers

Missing-person posters. Newspaper clippings. Writing on the walls. Blood that wasn't there when the night started.

![The far end of the corridor](docs/screenshots/corridor-end.jpg)

---

### Three mistakes

Get three rooms wrong and something is released into the corridor. Run to the Warden's Room. It will only save you once.

![The Demon is released](docs/screenshots/demon-chase.jpg)

![The Demon](docs/screenshots/demon-running.jpg)

---

## Controls

| Key | Action |
|---|---|
| WASD / Shift | Move / sprint |
| Mouse | Look |
| E | Knock, answer the phone, pick up batteries |
| F | Flashlight |
| TAB | Open the register |
| 1 / 2 | Mark Present / Lock Door |
| Esc | Pause |

## Features

- **No two nights are the same.** A random seed shuffles names, faces, fakes, clues, rooms, lights and props.
- **Eight clue types,** built on an abstract `FakeTell` class with one subclass per clue.
- **Phone rules** that change what counts as a fake halfway through the night.
- **A register with live ID photos,** taken by an off-screen camera while the game runs.
- **Atmosphere:** a thunderstorm and lightning, dust in the flashlight beam, flickering tube lights, rats, and blood trails.
- **Two monsters:** the Book Head and the Demon.
- **Generated from code.** One "Build Everything" editor tool creates both scenes.

## Download

Get the latest build from [**Releases**](https://github.com/rishitsharma017/HostelWardensNight/releases/latest). Unzip it and run `HostelWardensNight.exe`. Windows 10/11, 64-bit. Headphones recommended.

<details>
<summary><b>Running it from source</b></summary>

<br>

This repo contains only my own work: scripts, the editor builder, generated textures and sounds, scenes and settings. The licensed third-party assets are **not included**, because their licences don't allow re-sharing. Add them to `Assets/` first:

| Asset | Where it goes |
|---|---|
| *Hospital Horror Pack* (Dnk_Dev) – Unity Asset Store | `Assets/Dnk_Dev/` |
| *Asset pack for horror game* – Unity Asset Store | `Assets/Asset pack for horror game/` |
| *Demon Horror Creature with Weapon* – Unity Asset Store | `Assets/Demon Horror Creature with Weapon/` |
| *BookHeadMonster* – Unity Asset Store | `Assets/BookHeadMonster/` |
| *Unnerving Ambient Sounds – Horror Game Sound Effect Pack* – Unity Asset Store | `Assets/Unnerving Ambient Sounds - Horror Game Sound Effect Pack/` |
| Male student characters from **Mixamo** (FBX for Unity, T-pose), at least 3 | `Assets/Models/Characters/` |
| Mixamo animations: Breathing Idle, Sad Idle, Zombie Idle, Zombie Running | `Assets/Models/Animations/` (named `Anim_BreathingIdle.fbx`, and so on) |

Then open the project in **Unity 6000.3** and click **Hostel Game → Build Everything**. Open the `MainMenu` scene and press Play.

```
Assets/Scripts/   game code (GameManager, StudentManager, FakeTells, Phone, ...)
Assets/Editor/    the "Build Everything" builder
Assets/Art/       generated textures (register paper, wall notices, graffiti, blood)
Assets/Audio/     sound effects + CREDITS.txt
Assets/Fonts/     Special Elite typewriter font
```

</details>

## Credits

- Sound effects from **Freesound.org**. The authors are listed in [`Assets/Audio/CREDITS.txt`](Assets/Audio/CREDITS.txt).
- Font: **Special Elite** by Astigmatic (Apache License 2.0).
- 3D models and some sounds: the Unity Asset Store packs and Mixamo characters listed above.

Code released under the [MIT License](LICENSE).

<div align="center">
<br>

***Trust the register, not the faces.***

</div>
