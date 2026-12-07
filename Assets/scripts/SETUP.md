# Raygun Rush - foundation + 4 classes

## Install
1. Close nothing - just unzip over your existing `Assets/scripts` folder (same file names, so your .meta GUIDs and Inspector links survive).
2. New files: GameConstants, Damage, TeamMember, ClassStats, Respawner, FxUtil, weapons/* (Pitchfork, FarmerBoots, FarmerShield, HitScan, DoubleBarrelShotgun, RayBurster, GasCloud, GasGrenade*, Cigarette*, Kunai*), Editor/RaygunRushMenu.
3. `Dash.cs` is now an inert stub (so old prefabs don't break). Replace the Dash component with FarmerBoots, then delete it.
4. Menu **Raygun Rush > Create Class Stats Presets** makes Farmer/Master/Flapper/Ranger assets in `Assets/ClassStats`. **Raygun Rush > Create Test Dummy** drops a damageable capsule (team 2).
5. Put `BasePlayer` on each class prefab and drag in its ClassStats asset.

Units: 1 Unity unit = 1 m (doc feet converted with GameConstants.FT). Weapons spawn their own placeholder projectiles/clouds if you leave prefab slots empty.

## Controls added
Fire press/release (release = throw a cooked grenade) - Alt fire - **R** reload - **Left Shift** Farmer charge. These are the defaults: every key can be rebound in Settings > Controls (KeyBindings.cs; saved in PlayerPrefs).

## Playing together
Choose **LOCAL NETWORK** or **ONLINE** next to your callsign. One player hosts and plays on their own copy.
- **Local network:** others type the address and port shown on the host screen (UDP port 7777; Windows asks the host once to allow it).
- **Online:** the host gets a six-character code at the top left of the game, and others type it. Nobody opens a port. Everything goes through Unity Relay (`Net/OnlinePlay.cs`), as UDP, or as web traffic by itself when the network blocks UDP. It needs this project to stay linked to its Unity Cloud project with Relay on (**Edit > Project Settings > Services**). Relay is free up to a monthly limit; look at the dashboard before sharing the game widely.

Everyone needs the same version: raise `ProtocolVersion` in `Net/GameSession.cs` whenever you share a build that plays differently. Tests: two development builds with `-rr-host -rr-class Farmer -rr-test host` and `-rr-join 127.0.0.1 -rr-name Tester -rr-class Flapper -rr-test client`. Add `-rr-online` to both for online (the code is in the host's log and goes after `-rr-join`; the second copy also needs `-rr-profile tester`), and `-rr-web` to act as if the network blocked UDP.

## Sportsball
Pick **SPORTSBALL** in the host screen (or `-rr-map Sportsball`). Three against three, in a bigger King of the Hill arena (128 x 64 m; `Longer` and `Wider` in `Editor/SportsballMapBuilder.cs`) without the control point and with its own look (`Editor/SportsballArt.cs`) (**Raygun Rush > Build Sportsball Map** rebuilds `Assets/Scenes/Sportsball.unity` from `Editor/KothMapBuilder.cs` plus the goals; **Play Sportsball Map** plays it). Red vs Blue, 6 players at most. The ball hangs over the middle, then drops slowly: grab it by touching it, in the air too. While you hold it your weapons don't fire; **Fire** throws it where you look, into a goal or to a teammate. Catching a throw from the other team is an interception: +35% speed for 5 s. Dying drops it. Each team defends a low goal off to the side (1 point) and a high hoop above its end wall (3 points); after a goal everyone respawns and the ball drops again; first to 10 wins the match. Rules and tuning are on the `Sportsball` object (`Map/Sportsball.cs`); goals are `Map/SportsballGoal.cs`. Tests: **Raygun Rush > Test Sportsball** while playing it, or two development builds with `-rr-host -rr-map Sportsball -rr-test ball-host` and `-rr-join 127.0.0.1 -rr-test ball-client`.

## Characters and weapon models
Every class prefab has a **Character** child (`CharacterModel`): the animated model other players see, in a red or blue skin for its team, with the weapon in its hand. The rocket launcher lies on the Ranger's right shoulder instead, with one hand on the grip and the other on the side of the barrel (`CharacterModel.Carry`). Your own character is there only for its shadow. What you hold yourself hangs under the camera with your hands on it (`HeldWeapon`: where it sits, and its recoil, thrust, swing or throw). All of it is put on the prefabs by `Editor/CharacterBuilder.cs`, run by **Raygun Rush > Set Up Prototype Classes**.

- `Assets/Models/Characters`: the supplied models. **Tools > Raygun Rush > Rebuild Character Skins** smooths them, unwraps them and paints their team skins (`Editor/CharacterSkins.cs`; the strength of the tint is in `TeamColour`). What is painted where, faces included, is in `Editor/CharacterArt.cs`.
- `Assets/Models/Characters/Hands`: the first-person hands and arms, made by **Set Up Prototype Classes** (`Editor/HandModels.cs`).
- `Assets/Models/Weapons`: the supplied weapons. **Tools > Raygun Rush > Rebuild Weapon Models** makes the ones the game uses in `Built` (`Editor/WeaponModels.cs`). The rocket launcher and the shotgun are built anew after the pictures in `Models/Reference`; the Ranger's wrench, the Flapper's fan and the cigarette in its holder are made there too.
- A thrown kunai or cigarette leaves the hand when the arm has swung: **Release Delay** on `KunaiThrower` and `CigaretteWeapon` (0.23 s and 0.19 s, set in `CharacterBuilder`).
- After changing any of these, run Rebuild Character Skins, Rebuild Weapon Models, Build Weapon Effects and Set Up Prototype Classes, in that order.
- **Tools > Raygun Rush > Set Up Selected Characters** rebuilds the animation controllers (`Editor/RaygunRushAnimSetup.cs`). `AttackSpeed` and `AttackIn` there make the swing or throw land when the game does its damage. The run turns the hips toward where the player is really going, and plays backwards when backing up.

The field's tall things are in `Editor/SportsballLandmarks.cs`: a rocket gate in each half, a press box over each catwalk at halfway, a rocket monument, a fuel tank and a beacon near each spawn, and an awning over each hoop. They are there so nobody crosses the field in one jump or scores from their own half. The self-test measures that (`Editor/SportsballReach.cs`): after moving something, rebuild the map and run it.

## Weapon effects
**Raygun Rush > Build Weapon Effects** makes the gas grenade's and the cigarette's pop and smoke, the thrown cigarette and gas grenade (`prefabs/Cigarette Projectile`, `prefabs/Gas Grenade Projectile`), the rocket's model, motor and explosion (`Assets/Resources/Fx`). The gas, cigarette and kunai hitboxes are invisible; `GasSmoke` keeps the smoke inside them. The gas is purple, in the grenade and out of it. The thrown kunai is `prefabs/Kunai Projectile`. It also makes the Ranger's `prefabs/Held Ray Burster` (its **Muzzle** is where the rays are drawn from) and the two things the Flapper sees in front of the camera: `prefabs/Held Gas Grenade` (while the grenade is equipped) and `prefabs/Smoked Cigarette` (after right click; the paper burns down to the holder with the speed buff).

The Farmer's charge is locked for **Lock Time** (0.6 s), then turns toward the view at **Turn Rate** (150 degrees per second); from then on jumping hops out of it with its speed kept. Both are on `Farmer` > Farmer Boots.

The rocket pops out of the tube at the launcher's **Fire Force** (10 m/s), and its motor lights after **Ignition Delay** (0.3 s) and adds **Acceleration** (40 m/s per second) until it hits something; the last two are on `Rocket Projectile`. An overcooked grenade's damage to its thrower is **Overcook Self Damage Multiplier** on the Flapper.

The domed Martian city around Sportsball (`SportsballCity`) is drawn by **Build Sportsball Map**; none of it has collision.

## Sounds
Guns, explosions, gas, handling and movement are **real recordings** (all public domain, CC0; sources in `Audio/SOUND_CREDITS.md`): 80 takes in `Assets/Resources/Sfx/<SoundName>/`, cut, cleaned and levelled for the game. Each file in a sound's folder is one take; a different one plays each time. Delete a folder and that sound falls back to its synthesized version. `Audio/SoundBank.cs` synthesizes the rest (hit ticks, kill confirm, hurt, heartbeat, melee hits, menus). `Audio/Sfx.cs` plays them all with distance fall-off, air damping and wall muffling; `Editor/SfxImport.cs` keeps the clips' import settings right. To hear everything outside the game: **Raygun Rush > Export Sounds (WAV)**. A weapon's own `Swing Sound` / `Hit Sound` clip (BasicMelee) still overrides the built-in one.

**3D audio** (Settings > Sound > 3D AUDIO, on by default, made for headphones): every sound placed in the world reaches each ear through a model of the head (`Audio/Binaural.cs`, run by `Audio/SpatialVoice.cs`). The far ear hears it up to about 0.7 ms later and with its treble shadowed by the head, the outer ears dull a sound from behind and brighten one from above, so you can hear left or right, front or back, up or down, and a sound stays put as you turn. Switched off (for speakers), Unity's plain stereo panning places sounds instead, at the same loudness and with the same fall-off over distance. A wall between you and a sound muffles it, less so when the sound can get round an edge. `Audio/RoomAcoustics.cs` sits on the active listener and gives the space around you its echo, from rays cast four times a second: open ground stays dry, while a room or a corridor rings for a time that suits its size. Menu clicks, hit ticks, the heartbeat and other cues inside your head stay dry. Checks: the self-test measures the head model and the echo offline; a development build run with `-batchmode -nographics -rr-test audio` plays sounds around a test listener and measures each ear, with its output silenced.

## Per class (HeroLoadout slots: 1 / 2 / 3)
| Class | Stats asset | Slot 1 | Slot 2 | Slot 3 | Extra components on player |
|---|---|---|---|---|---|
| Farmer | Farmer (180 HP, 130%) | Pitchfork | - | - | FarmerBoots, FarmerShield |
| Master | Master (115 HP, 135%, bhop +15%, impact x0.7) | DoubleBarrelShotgun | KunaiThrower | BasicMelee (damage 40) | - |
| Flapper | Flapper (175 HP) | GasGrenadeLauncher | CigaretteWeapon | BasicMelee (damage 65) | - |
| Ranger | Ranger (200 HP, 90%) | RocketLauncher | RayBurster | BasicMelee (damage 65) | - |

Also on every player: Health, TeamMember (leave team 0 or set one for allies), playerMotor, playerLook, InputManagement, HeroLoadout.

## Inspector values for components you already have
Newly added fields on *existing* components take C# defaults, not the values `Reset()` sets. On your current RocketLauncher set: Damage 90, Fire Rate 1.2, Clip Size 4, Reload Time 2.2. On RocketProjectile: Explosion Radius 1.22 (4 ft). Pitchfork/Shotgun/etc. get their numbers automatically when added fresh.
BasicMelee fire rate is swings/second (old cooldown field is gone).

## What changed in existing scripts
- Health: respawn timer now runs on a separate object (old one died with the player), CharacterController-safe teleport, damage carries attacker/type, resistances, events.
- playerMotor: one Move per tick (ground speed was doubled), jump-press + held-jump double trigger guarded, wall/ceiling impacts stop you and deal momentum damage, forced-motion API, timed speed buffs, per-hop gain, class speed/mass.
- Weapon: fire-rate cooldown, clip/reload (timestamp-based, so switching weapons can't wedge it), owner/camera auto-detect. HitScan now actually fires. Dash replaced by FarmerBoots.

## Tuning knobs (GameConstants)
FatalMomentum 1600 (medium class fatal at 20 m/s), MomentumExponent 3, ImpactSafeRatio 0.5, falloff base 12 ft / far 36 ft.
