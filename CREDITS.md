# Credits

## Music

All three built-in songs were made for this game. They are computed by the
Python scripts in `music/`, with no samples and no recordings by anyone else.

| Song | Tempo | Length | Licence |
|---|---|---|---|
| Moon Tea | 104 BPM | 2:31 | Made for this game |
| Traffic Jam Disco | 124 BPM | 2:21 | Made for this game |
| Big Womp | 140 BPM | 2:19 | Made for this game |

To make them again:

```bash
blender --background --factory-startup --python music/songs.py -- KaijuBeatCity/Assets/Music
```

## Models, textures and sounds

Womp, the city, the army and the billboards are made by the Python scripts in
`art/`, with Blender. The stomps, roars and crashes are made in code while the
game runs.

## Letters

- [Liberation Sans](https://github.com/liberationfonts/liberation-fonts), under
  the SIL Open Font License 1.1. The licence comes with the game, in
  `KaijuBeatCity_Data/StreamingAssets/Licences`.

## Code by others

- [miniaudio](https://miniaud.io) by David Reid, used to listen to the
  computer's sound. Public domain or MIT No Attribution, as you prefer.
