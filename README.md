<div align="center">

![Hostel Warden's Night - main menu](docs/screenshots/main-menu.jpg)

# Hostel Warden's Night

*Block C. 2:00 AM. Eight doors. Not all of them are students.*

![Unity 6.3](https://img.shields.io/badge/Unity-6.3_URP-black?logo=unity)
![Windows](https://img.shields.io/badge/platform-Windows-0a4d68)
![Genre](https://img.shields.io/badge/genre-psychological_horror-8b0000)
![License](https://img.shields.io/badge/license-MIT-555)

### [⬇ Download for Windows (v1.0)](https://github.com/rishitsharma017/HostelWardensNight/releases/latest)
Unzip the file and run `HostelWardensNight.exe`. You don't need Unity.

</div>

---

You're the night warden of an old boys' hostel. With a flashlight and a register, you knock on every door before **4:00 AM**. Someone answers each one. Mark them **present**, or **lock the door**.

![The hostel corridor at 2:07 AM](docs/screenshots/corridor.jpg)

## 🚪 Who's at the door?

<table>
<tr>
<td width="50%"><img src="docs/screenshots/student-closeup.jpg" alt="A student answers the door"></td>
<td width="50%"><img src="docs/screenshots/register-page.jpg" alt="The hostel register"></td>
</tr>
<tr>
<td align="center"><i>He says he's on the register...</i></td>
<td align="center"><i>...but is he?</i></td>
</tr>
</table>

Each fake has exactly **one** thing wrong with it. Find it.

| | Clue | | Clue |
|---|---|---|---|
| 🪪 | Wrong name | 👁️ | Red eyes |
| 🖼️ | Face doesn't match the photo | 🌑 | **No shadow** under your flashlight |
| 🔄 | Head twisted the wrong way | 🗣️ | A line no student would say |
| ⬆️ | Leans toward you | 🦴 | Moves wrong |

## ☎️ The phone on the warden's desk

<table>
<tr>
<td width="55%"><img src="docs/screenshots/phone-closeup.jpg" alt="The old phone"></td>
<td>

It rings twice a night.

The old warden has **new rules**, like *"real boys always say 'sir'"*.

Some of the fakes behind the doors you haven't checked yet will break them.

Miss the call and you'll never know the rule.

</td>
</tr>
</table>

## 🩸 The building remembers

<table>
<tr>
<td width="55%"><img src="docs/screenshots/missing-poster.jpg" alt="A missing poster and a newspaper clipping"></td>
<td width="45%"><img src="docs/screenshots/wall-writing.jpg" alt="'They know your name' written on the wall"></td>
</tr>
<tr>
<td align="center"><i>STUDENT VANISHES FROM HOSTEL</i></td>
<td align="center"><i>Someone was here before you.</i></td>
</tr>
</table>

## 👹 Three mistakes

![It's coming. Run to the Warden's Room.](docs/screenshots/demon-cinematic.jpg)

Get three rooms wrong and the **Demon** is released. Your only chance is to reach the Warden's Room, and it only saves you **once**.

<p align="center"><img src="docs/screenshots/demon-running.jpg" width="70%" alt="The Demon at the end of the corridor"></p>

---

## 🎮 Controls

| Key | Action |
|---|---|
| WASD / Shift | Move / sprint |
| Mouse | Look |
| E | Knock, answer the phone, pick up batteries |
| F | Flashlight (watch the battery) |
| TAB | Register (click a photo to enlarge it) |
| 1 / 2 | Mark Present / Lock Door |
| Esc | Pause |

## ✨ Features

- **Every night is different.** A random seed shuffles names, faces, fakes, clues, room themes, lights and props.
- **Generated from code.** One **"Build Everything"** editor tool creates both scenes: the corridor, rooms, lighting, UI and managers.
- **Clean object-oriented code.** All 8 clues extend an abstract `FakeTell` class, so adding a new clue is one small subclass.
- **A live register.** An off-screen camera takes the ID photos while the game runs.
- **Atmosphere.** A thunderstorm with lightning, dust in the flashlight beam, flickering tube lights, rats, blood trails, and stories told on the walls.
- **Two monsters.** The Book Head, which you banish with your flashlight, and the Demon chase.

<details>
<summary><b>🛠️ Running it from source</b></summary>

<br>

This repo contains **only my own work**: scripts, the builder, generated textures and sounds, scenes and settings. The licensed third-party assets are **not included**, because their licences don't allow re-sharing. Add them to `Assets/` first:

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

- Sound effects from **Freesound.org**. The authors and links are in [`Assets/Audio/CREDITS.txt`](Assets/Audio/CREDITS.txt). Some sounds were generated with code.
- Font: **Special Elite** by Astigmatic (Apache License 2.0).
- 3D assets: see *Running it from source* above.
- Built with help from Claude (Anthropic).

<div align="center">

**Made as a college class project.** The code is released under the [MIT License](LICENSE). Third-party assets keep their own licences.

*Trust the register, not the faces.*

</div>
