# Hostel Warden's Night

![Hostel Warden's Night - main menu](docs/screenshots/main-menu.jpg)

A first-person horror game made in **Unity 6.3 (URP)** as a college class project.

### [⬇ Download for Windows (v1.0)](https://github.com/rishitsharma017/HostelWardensNight/releases/latest)
Unzip the file and run `HostelWardensNight.exe`. You don't need Unity.

> It's 2:00 AM. You're the night warden of an old boys' hostel, doing the room check with a flashlight and a register.
> At every door, a "student" answers. Some of them aren't students.
> **Trust the register, not the faces.**

![The hostel corridor at 2 AM](docs/screenshots/corridor.jpg)

## Screenshots

| | |
|---|---|
| ![A student answers the door](docs/screenshots/student-at-door.jpg) | ![The Demon is released](docs/screenshots/demon-chase.jpg) |
| *A "student" answers the door. Is he real?* | *Three mistakes and the Demon comes for you.* |
| ![The old phone with tonight's rules](docs/screenshots/phone.jpg) | ![The far end of the corridor](docs/screenshots/corridor-end.jpg) |
| *The old warden calls with new rules.* | *"They know your name."* |

![The hostel register with ID photos](docs/screenshots/register.jpg)
*The register: every room's real name and ID photo, your notes, and tonight's phone rule.*

![It's coming. Run to the Warden's Room.](docs/screenshots/demon-running.jpg)
*It's coming. Run to the Warden's Room.*

## How to play

Knock on all 8 doors (rooms 101–108) before **4:00 AM**. When a door opens, compare the student with the **register** (his correct name and ID photo), then decide:

- **1 = Mark Present** if he's real.
- **2 = Lock Door** if he's a fake.

Each fake has **one** clue: a wrong name, a face that doesn't match the photo, red eyes, a twisted head, **no shadow**, a creepy line, leaning toward you, or moving wrong. The old phone on the warden's desk rings during the night with **new rules** that some fakes will break.

Three mistakes release the **Demon**. Run to the Warden's Room to survive (once).

| Key | Action |
|---|---|
| WASD / Shift | Move / sprint |
| Mouse | Look |
| E | Knock, answer the phone, pick up batteries |
| F | Flashlight (watch the battery) |
| TAB | Open the register (click a photo to enlarge it) |
| 1 / 2 | Mark Present / Lock Door |
| Esc | Pause |

## Features

- A one-click **"Build Everything"** editor tool that generates both scenes (corridor, rooms, lighting, UI, managers) from code.
- **Random nights:** a seed shuffles names, student looks, fakes, clues, room themes, lights and props.
- **8 clue types**, implemented with an abstract `FakeTell` base class (inheritance and polymorphism).
- **Phone rules:** 2 random rules per night, assigned only to rooms you haven't checked yet.
- A **register** with ID photos taken at runtime by an off-screen camera.
- Atmosphere: thunderstorm and lightning, dust in the flashlight beam, flickering tube lights, rats, wall storytelling, URP post-processing.
- Monsters: the Book Head (banish it with your flashlight) and the Demon chase.

## Running it yourself

This repo contains **only my own work**: scripts, the builder, generated textures and sounds, scenes and settings. The licensed third-party assets are **not included** (their licences don't allow re-sharing). To run the game, add them to `Assets/` first:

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

## Project structure

```
Assets/Scripts/   game code (GameManager, StudentManager, FakeTells, Phone, ...)
Assets/Editor/    the "Build Everything" builder
Assets/Art/       generated textures (register paper, wall notices, graffiti, blood)
Assets/Audio/     sound effects + CREDITS.txt
Assets/Fonts/     Special Elite typewriter font
```

## Credits

- Sound effects from **Freesound.org**; authors and links are in [`Assets/Audio/CREDITS.txt`](Assets/Audio/CREDITS.txt). Some sounds were generated with code.
- Font: **Special Elite** by Astigmatic (Apache License 2.0).
- 3D assets: see the table above.
- Built with help from Claude (Anthropic).

## License

The code in this repository is released under the [MIT License](LICENSE). Third-party assets keep their own licences (see above).
