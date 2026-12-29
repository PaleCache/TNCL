<p align="center">
  <img src="images/icon.png" alt="TNCL icon" width="160">
</p>



<p align="center">A MelonLoader mod menu for <b>Sledders</b>, Made with 🩵 by: PaleCache.</p>

## Preview

<p align="center">
  <img src="images/screenshot1.png" alt="Screenshot 1" width="32%">
  <img src="images/screenshot2.png" alt="Screenshot 2" width="32%">
  <img src="images/screenshot3.png" alt="Screenshot 3" width="32%">
  <img src="images/screenshot4.png" alt="Screenshot 3" width="100%">
</p>

## Installation

1. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) into Sledders.
2. Start the game once, then close it. This creates the `Mods` folder.
3. Download `TNCL.dll` from the [Releases](../../releases) page.
4. Put `TNCL.dll` in `Sledders/Mods`.
5. Start the game and press **F5** or **R1 + D-pad Left** to open the menu.
6. Controller support: Xbox (XInput) controllers work directly. For PlayStation, and other controllers, enable steam input.

**Linux (Proton):** add this to the game's Steam launch options so MelonLoader loads:

```
WINEDLLOVERRIDES="version=n,b" %command%
```

## Features

### Teleport
- Jump to the next race checkpoint or your map marker
- Nudge your sled forward or backward

### Online Players
- Name tags with distance
- Player list with direction and distance
- Teleport beside or behind a player
- Spectate, follow with a marker, or mark as a favorite
- See a player's speed and height compared to you

### Sled
- Boost with three power levels
- Seatbelt (stops you being thrown off)
- Jump with three power levels, and quick stop
- Headlight colors, including rainbow
- Underglow with custom color, rainbow and brightness
- Sound swap: Stock, Patriot, Triple 700, E-TEC 850, Liberty 700, ACE 900, Cat 2-Stroke, Cat 4-Stroke, Twin 700
- Engine presets: Stock, Lightweight, Big Bore, Turbo, Race Monster
- Tuning from 25% to 300%: power, top speed, limiter start, launch cap, brake force, track drag, steering lock, weight, snow grip, paddle height and flotation

### World and View
- Gravity: Normal, Low or Moon
- Field of view
- Snow, weather and time of day
- Fuel: game default, on or off
- Drive on water
- Chaos mode (a random event every few seconds)

### More
- **No Clip:** fly your sled anywhere, with adjustable speed
- **Tricks:** backflip, frontflip, barrel roll, 360 spin, nod yes, shake no, take a bow, happy hops, shimmy, side rock, dance party, double backflip, corkscrew, helicopter, victory pose, tail spin, moonwalk and grand finale
- **Colored name:** 16 color presets, applied the next time you join. It is **on by default**
- **Achievements:** unlock all. This changes your Steam account and the menu has no undo

## Controls

| Action | Controller | Keyboard |
|---|---|---|
| Open or close menu | R1 + D-pad Left | F5 |
| Move in menu | D-pad | Arrow keys |
| Select | A / Cross | Enter |
| Back | B / Circle | Esc |
| Next checkpoint | L1 + D-pad Left | F6 |
| Map marker | L1 + D-pad Right | F8 |
| Nudge forward / back | L1 + D-pad Up / Down | |
| Jump | R1 + A | |
| Quick stop | R3 | |
| Boost (when turned on) | Hold L3 | |
| No clip on / off | R1 + D-pad Right | |

**While in no clip:** left stick moves, R2 / L2 go up and down, L1 / R1 turn, and R1 + D-pad Up / Down changes speed.

The controller buttons are read through XInput. Hotkeys can be turned off in the menu.

## Settings

Your settings are saved in `Sledders/UserData/MelonPreferences.cfg`. You can change button combos there.

## Building from source

You need the .NET SDK, and Sledders with MelonLoader installed.

```
dotnet build -c Release -p:GameDir="path/to/Sledders"
```

The DLL is created in `bin/Release/netstandard2.1/`.
## 💰 Support Development
`monero(xmr): 455KNy55xW9cK4sGknaHwEHD7s3RYcS1nb3bdACZVNpJDey47BegHWpjUghbPu64xxMi2fZwqG95wfextdwDcXbbALSDFVw`

## Disclaimer

This is an unofficial mod and is not affiliated with the developers of Sledders. A game update can break features. Use it at your own risk, and be respectful of other players online.
