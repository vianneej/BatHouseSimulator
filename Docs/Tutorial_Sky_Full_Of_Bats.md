# Tutorial: a sky full of bats (particle effects)

This explains how the bats in the project work today, why they only make a small stream, and how to build a
sky-filling bat swarm that starts at a chosen time of day. It was written from the actual project files, so the
numbers below are the ones in `SunsetTest`.

---

## Part 1 - How the existing bats work

There are two separate bat systems.

### A. `BatFlock` (real 3D bats): `Assets/Nam/BatFlock.cs`

Each bat is a real animated model (`Assets/Nam/Bat/Bat.prefab`, with an Animator for the wing flap).

| What it does | Where in the script |
|---|---|
| Spawns a bat every `spawnInterval` seconds at `spawnPoint` (the bat house exit) until `batCount` is reached | `Update` / `SpawnBat` |
| After that, "recycles" the oldest bat back to the exit instead of making new ones | `RecycleBat` |
| Each bat steers toward a target that circles `flightCenter` at `radius`, with its own `lane` and `phase` so they don't stack | the `target = center + ...` line in `Update` |
| Flocking: stays near neighbours (cohesion), copies their heading (alignment), avoids crowding (separation) | the inner `for (j ...)` loop |
| Banks (tilts) into turns | the "Move and bank" loop |

**Scene values (SunsetTest):** `batCount 6`, `spawnInterval 0.18`, `radius 12`, `speedRange 3-5`.

### B. `Nam_DistantSwarm` x3 (particle bats)

Three particle systems already in `SunsetTest` (also in `Nam_Environment`). Their settings:

| Setting | Value |
|---|---|
| Sprite | `Assets/Nam/Bat/Textures/Bat_Silhouette.png` through `Bat_Swarm.mat` (URP "Particles/Unlit", Surface = Transparent) |
| Shape | **Cone**, angle 20 |
| Rate over Time | 600 per second |
| Start Lifetime / Speed / Size | 15 s / 5 m/s / 0.25 |
| Max Particles | 10000 |
| Modules switched on | Emission, Shape and a gentle Noise (strength 0.5, frequency 0.2); no Color/Size over Lifetime |

### Why you only get "a small stream"

1. **`BatFlock` is capped at 80 bats** (`[Range(1, 80)]` and `Mathf.Clamp(batCount, 1, 80)`), and the scene uses 6.
   It is capped on purpose: every bat checks every other bat each frame, so cost grows with the square of the count.
2. **All the bats come from one point and follow one orbit** 12 m wide, so they form a loop, not a sky.
3. **The three swarms are narrow cones** (20 degrees) firing from three points. Their Noise is too weak (0.5) to
   spread them, so each one reads as a stream.

The fix for a whole sky is to stop thinking in single streams and emit **from a big volume** instead.

---

## Part 2 - Build the sky of bats

> **Already built for you:** `SunsetTest` now contains a **Bat Sky** object (a copy of `Nam_DistantSwarm` set up
> with the settings below), the `Bat_Sky.mat` material and `Assets/Scripts/BatSkyEvent.cs`. The bats pour out of the
> bat houses and spread outward. This part explains what each setting does so you can tune it.

### Settings, step by step

#### 1. Create the object
Hierarchy: right-click > **Effects > Particle System**. Name it `Bat Sky`. Place it above the play area
(Y around 90). Leave it unparented.

#### 2. Material
Duplicate `Assets/Nam/Bat/Bat_Swarm.mat` (Ctrl+D) and call it `Bat_Sky`, so you don't change the existing swarms.
Drag it onto `Bat Sky`'s **Renderer** module > **Material**.

> **Why a copy:** the saved `Bat_Swarm.mat` has a **Base Color** alpha of about 0.004 (1/255), which can make a
> transparent material nearly invisible. `Bat_Sky.mat` is a copy with that alpha set to 255. I have not seen either
> render, so if you still see no bats, check the material's Base Color first.

#### 3. Main module
| Setting | Value | Why |
|---|---|---|
| Looping, Play On Awake | on | the script below controls the amount |
| Start Lifetime | 30 | long enough to travel far from the house |
| Start Speed | Random Between Two Constants: 8 and 22 | the fast bats get far from the house, the slow ones stay close |
| Start Size | Random Between Two Constants: 0.8 and 1.8 | far-away bats need to be big to read as bats |
| Start Rotation | Random Between Two Constants: 0 and 360 | from the ground the heading of each bat looks different |
| Start Color | near-black, e.g. `#0D0D12` (adjust to taste) | silhouettes against the sunset |
| Simulation Space | World | bats don't move with the object |
| Max Particles | 1100 per bat house (about 3,300 over three) | see the VR warning below |

#### 4. Emission
Set **Rate over Time** to `0`. The script in step 8 turns it up at the right moment.

#### 5. Shape (the important part)
- **Shape:** `Cone`, **Angle** 12 (the script widens it to 70 during the event)
- **Rotation:** X = -90, so the cone points straight up
- The script moves the object to a bat house exit, so its position in the Scene view doesn't matter at runtime
#### 6. Make them flutter and swirl (Noise)
Open **Noise** and tick it on:
- **Strength:** 1.5
- **Frequency:** 0.3
- **Scroll Speed:** 0.5
- **Damping:** on
- **Quality:** Low (this is a VR game)

For a rolling flock look, also turn on **Velocity over Lifetime** > **Orbital Y** around 0.3.

#### 7. Fade in and out (so they don't pop)
Open **Color over Lifetime** and use a gradient whose **alpha** is 0 at the left end, 255 by about 10 percent,
stays 255, and returns to 0 at about 90 percent.

#### 8. Start at a certain time of day
This script turns the emission up when the in-game clock reaches your time and back down after. It reads
`SunsetController.CurrentClockHour`, which the clock display already uses.

The finished script is in the project: `Assets/Scripts/BatSkyEvent.cs`, already attached to **Bat Sky**. It:

1. moves the emitter to a bat house exit (the `spawnPoint` of each `BatFlock`); with several bat houses it makes a
   copy of itself at each one and splits the bats between them,
2. turns the emission up and down with `SunsetController.CurrentClockHour`,
3. opens the cone from `startAngle` (12 degrees, a narrow stream) to `endAngle` (70 degrees) as the event goes on,
   so the swarm spreads outward from the houses until it fills the sky.

**About the timing:** in `SunsetTest` the clock runs from 5:30 PM to 9:00 PM in 50 real seconds
(`startDelay 5` + `sunsetDuration 45`), so one in-game hour is about 14 real seconds. With the defaults above the
bats start around the 21-second mark and the sky is full a few seconds later. While testing, set `startHour` to
`17.6` to see them almost immediately.

#### 9. Tune the density
Bats in the sky at once is roughly `peakRate x Start Lifetime`: 100 x 30 = about 3000 in total, split between the bat houses. Lower `peakRate` for a thinner sky, raise it for a denser one.

---

## Part 3 - Make it look better

- **Real bats up close.** Silhouettes look fine far away but flat up close. Keep `BatFlock` for the few bats near
  the player and use particles for the crowd. To make `BatFlock` bigger, raise `radius` (e.g. 40) and put its
  `flightCenter` above the player. Don't push `batCount` far past 80: the neighbour check is the slow part.
- **Wing flapping.** A single silhouette cannot flap. Make a texture with two frames (wings up, wings down), put
  it in a 2 x 1 grid, then in the **Texture Sheet Animation** module set Tiles X = 2, Frame over Time to a
  Random Between Two Curves, and Cycles to about 6.
- **Facing the way they fly.** If the bats look sideways, in the **Renderer** module try **Render Alignment >
  Velocity** and adjust Start Rotation in steps of 90 degrees. (I have not checked how your sprite is oriented,
  so this one is a try-it-and-see.)
- **Fog.** The new distance fog applies to these particles too, so far-away bats sink into the haze. Use that for
  depth: put some at 200 m and some at 60 m.

## Part 4 - VR performance warning (read before adding more)

Every transparent particle is drawn twice (once per eye) and they overlap, which is the most expensive thing you
can add to a VR scene. For reference, the three existing `Nam_DistantSwarm` systems can each hold about 9000
particles (600 per second x 15 s), roughly 27,000 together. A new `Bat Sky` of 3000 is on top of that.

If the headset stutters:
1. Delete or disable the three `Nam_DistantSwarm` objects once `Bat Sky` replaces them.
2. Lower **Max Particles** (try 1500).
3. Make the bats bigger and fewer.
4. Set the particle **Noise** quality to Low, or turn Noise off.
5. In the Renderer module set **Sort Mode** to `None`.

## Cheat sheet

| I want... | Change |
|---|---|
| more bats in the sky | `peakRate` on `BatSkyEvent`, and `Max Particles` on `Bat Sky` |
| bats at a different time | `startHour` / `endHour` on `BatSkyEvent` |
| a wider spread | `endAngle` on `BatSkyEvent`, or Start Speed on `Bat Sky` |
| bats that wander more | Noise > Strength |
| bats that look closer | Start Size |
| less lag in VR | Max Particles, Noise quality, remove old swarms |
