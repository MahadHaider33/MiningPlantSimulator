# MiningPlantSimulator

MiningPlantSimulator is a 3D operator training simulator built in Unity 6.7 LTS (6000.7.0f1, URP). Trainees walk around a three-machine line (Feeder, Crusher, Conveyor) to inspect equipment and handle faults safely.

## Demo Video

2-minute walkthrough: https://youtu.be/ax1ckvnfHZA

## How to Run

**Windows Build**
Download the zip from the [Releases page](https://github.com/MahadHaider33/MiningPlantSimulator/releases), extract it, and run `MiningPlantSimulator.exe`.

**In Unity**
Open the project in Unity `6000.7.0f1` and open `Assets/Scenes/PlantFloor.unity`.

## Training Modules

**Module 1 - Conveyor Jam**
The Conveyor gets jammed. Stop the Feeder and Crusher first (before the Crusher overflows), press `F` at the Conveyor to clear the jam, then reset and start the machines in reverse order (Conveyor, then Crusher, then Feeder).

**Module 2 - Crusher Overheat**
The Crusher motor overheats and shuts down. Stop the Feeder, leave the Conveyor running so the Crusher cools below 65 C, then reset and start the Crusher and Feeder.

## Controls

- `WASD` + Mouse: Move and look around
- `E`: Open or close a machine's control panel
- `F`: Clear a jam at the Conveyor
- `H`: Hide or show the procedure box
- `Esc`: Close panel or open pause menu
- `J`: Shortcut to trigger the fault right away (instead of waiting 15 seconds)

## Code & Tests

- `Assets/Scripts/Core/` (`MiningSim.Core`): Main plant rules, machine states, interlocks, and session scoring (kept separate from UI).
- `Assets/Scripts/`: HUD, player interaction, sound/visual effects.
- `Assets/Scripts/Tests/`: 10 EditMode unit tests (`PlantSimulationTests.cs`) checking start interlocks, jam clearing, overflow, and overheat cooling.

To run the tests in Unity, open `Window > General > Test Runner > EditMode > Run All`.
