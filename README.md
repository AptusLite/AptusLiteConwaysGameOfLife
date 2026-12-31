# AptusLiteConwaysGameOfLife
AptusLite - Conway's Game of Life Implementation

Is an implementation by AptusLite, of the famous cellular automaton 'Conway's Game of Life',
devised by the British mathematician John Horton Conway (26 December 1937 – 11 April 2020).

The rules are as follows:
	- Any live cell with two or three live neighbours survives.
	- Any dead cell with three live neighbours becomes a live cell.
	- All other live cells die in the next generation. Similarly, all other dead cells stay dead.

See https://en.wikipedia.org/wiki/Conway%27s_Game_of_Life for more information.
See https://en.wikipedia.org/wiki/John_Horton_Conway also for more information about the mathematician.

*** See https://www.youtube.com/watch?v=UCHKrGd1GOA&ab_channel=AptusLite  for video of Game being played.

For Developers:
 - The ConwaysGameOfLife folder contains the source code.

Download and play (64-bit Windows 10 or 11):
 1. Download AptusLiteConwaysGameOfLife.zip from the latest release:
    https://github.com/AptusLite/AptusLiteConwaysGameOfLife/releases/latest
 2. Right-click the zip and choose Extract All.
 3. Open the extracted folder and double-click AptusLiteConwaysGameOfLife.exe. Keep it with the other files, as it needs them to run.

 - There is nothing to install, not even .NET. To remove the game, delete the folder.
 - The game is not signed, so Windows may show "Windows protected your PC" the first time. If you downloaded it from the page above,
   you can choose More info, then Run anyway. The release notes give the zip's SHA-256, to check that your download is the same file.

Build and run in VS Code (Windows only):
 1. Install the .NET 10 SDK (https://dotnet.microsoft.com/download/dotnet/10.0) and Microsoft's C# extension for VS Code.
 2. Open this folder (the one containing README.md) in VS Code.
 3. Press Ctrl+Shift+B to build, or F5 to build and run with the debugger.

 Or, from a terminal in this folder:
	dotnet run --project ConwaysGameOfLife/ConwaysGameOfLife.csproj

Starting patterns:
 - Choose one from the Pattern list, then press START. Choosing a pattern replaces whatever is on the board.
 - CLEAR empties the board and the selection, so the same pattern can be chosen again.
 - Max Gen set to 0 means the game runs with no limit.
 - To add a pattern, draw it in ConwaysGameOfLife/Patterns/PatternLibrary.cs.

Spark:
 - Press SPARK to strike the board with lightning. It scatters new cells, adding to any already there, and sets the game going.
 - The lightning and thunder come with the microscope looks. The other looks just gain the new cells.
   The idea comes from the Miller-Urey experiment of 1953, which used sparks to make some of the building blocks of life.

Feeding:
 - Right-click in the dish to drop some food, shown as golden grains.
 - Where there is food, a dead cell needs only two live neighbours to come to life, not three. Each new cell eats a little,
   and once the food has gone the normal rules return. A dish that is never fed always follows Conway's rules.
 - Food does nothing until something living reaches it, so it can be left in the path of a Glider.
 - If the game has stopped because everything went still, feeding sets it going again.
 - The size of a drop and how much food is in it can be changed at the top of ConwaysGameOfLife/Feeding/Food.cs.

Wrap Edges:
 - Tick it to join opposite edges of the grid, so a glider leaving one side reappears on the other.

Speed:
 - Use the Speed slider to run at 1 to 30 generations per second. It can be moved while the game is running.

Drawing:
 - Click a cell to switch it on or off, or hold the left mouse button and drag to draw.
 - Start dragging on a live cell to erase instead.

Sound:
 - Tick it for the theme tune, or for a bubbling primordial soup with the microscope looks.
   The soup is created by ConwaysGameOfLife/Sound/PrimordialSoup.cs, not recorded.
 - With the microscope looks you can also hear the game: births make small bubbles, and deaths make low plops.

Music:
 - Tick it to hear the board as a music box, in any look. Each birth plays a note: higher on the board is a higher note, and left and right are heard on the left and right.
 - Each generation is a beat, so Speed sets the tempo. About 5 to 8 a second is a good place to start. Above 8, some generations are not played.
 - Nothing is born in a still life, so it is silent.
 - The number of notes, the lowest note and the scale can be changed at the top of ConwaysGameOfLife/Sound/LifeMusic.cs.

Core Sample:
 - A tube of sediment beside the dish. Each generation settles on top as a thin layer, showing which columns of the board had life in them.
 - Still lifes leave stripes, Blinkers leave a pulse, and Gliders leave a slanting line. Lightning leaves a band of ash.
 - Click a layer to put the dish back to that generation. Drag to run through them, or use the mouse wheel to go one at a time.
 - START carries on from there. The later layers stay, faintly, until something turns out differently: draw, feed or spark to begin a new history.
 - New layers glow until they have been buried for a while. The tube holds the last 312 generations.
 - Show or hide it from the Menu.

Lab Notebook:
 - Names what it recognises in the dish, such as Gliders and Blocks, and keeps a diary of what happens.
 - Something has to last a few generations before it is written down. Anything not recognised is counted as unidentified.
 - Point at a name to ring every one of them in the dish. An arrow at the edge of the lens points to any hidden by its corners.
 - The pencil graph shows the population over the whole life of the dish. A golden grain marks each feeding, and a red bolt each spark.
 - Open or close it from the Menu.
 - To add something for it to recognise, draw it in ConwaysGameOfLife/Notebook/SpeciesCatalogue.cs.

Look:
 - The game opens with Vent. Choose another from the Look list.
 - Normal: every live cell is the same colour.
 - Techno: random colours.
 - Fire: cells are born yellow and darken to deep red as they age. When they die they leave an ember that fades away.
 - Ice: the same as Fire, from white to deep blue.
 - Pond, Darkfield and Stained: see the cells as organisms under a microscope. A smaller grid is magnified to fill the lens.
   The corners of the grid are hidden by the round lens, but the game carries on there. The window becomes underwater, with drifting plankton.
   Cells swell when they are born and shrink away when they die.
 - Vent: also under the microscope, but beside a hydrothermal vent on the deep sea floor, one of the places life may have begun.
 - Deep Vent: a more realistic Vent. The organisms are wet and see-through, and are lit by cool light from above and heat from below.
   Rough chimneys give off dark smoke, among tube worms with feathery plumes. All of it is worked out by the code, not from photos.
   The brightness of the organisms can be changed at the top of ConwaysGameOfLife/Microscope/DeepVentRenderer.cs.

Licence and warranty:
 - This game is free software under the GNU General Public License, version 3 or later. It is provided "as is", without warranty of any kind,
   and you use it at your own risk, to the extent permitted by law. See sections 15 and 16 of the LICENSE file for the full terms.
