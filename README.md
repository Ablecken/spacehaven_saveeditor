# Space Haven Save Editor

Give yourself credits, change what's in your storages, edit your crew, build for free, and roll back when you go too far. Everything is shown by name, on a map laid out like the game.

![The Storage tab](docs/storage.png)  

This was created fully by Claude code (including this README). I had an issue with a save game that I needed to fix to be able to load and I decided to see what Claude could do.

## Quick start

1. Download `SpaceHavenEditor.exe` from the [latest release](../../releases/latest) and put it in a folder of its own, outside the Space Haven folder and not under Program Files. There is nothing to install.
2. Save in Space Haven and go back to the main menu.
3. Run `SpaceHavenEditor.exe`. Windows may warn you about it, because it isn't signed. Click **More info**, then **Run anyway**.
4. Pick your save at the top left. The newest one is already selected.
5. Make your changes: **Credits** at the top, everything else on the **Storage**, **Crew** and **Build** tabs. Anything you've changed turns orange.
6. Click **Save changes**. The old version is backed up first.
7. Load that save in the game.

The game only reads a save when you load it. If you save in the game before loading your edited save, the game overwrites your edit.

## Credits

Type a new amount in **Credits** at the top, up to 999,999,999.

## Alien warning

If there are aliens on any of your own ships, stations or bases, a box with a ⚠ next to **Credits** says how many, what kind and on which ship. Point at it to see more about the parasites. There's no box when there are none, and it doesn't tell you about aliens on other ships, such as derelicts.

It counts:

- Parasites that are hiding, awake or on someone's face. The game doesn't show you where these are.
- Corpses with a parasite in them. They hatch unless the room is colder than 8 °C.
- People with a spore infection, even when the game hasn't shown you yet. When it bursts, it can spread to anyone nearby.
- Living aliens and their eggs, hives, evolving cores and caves.

You can remove the parasites on the **Crew** tab. The editor doesn't remove other aliens.

## Storage

Pick a ship at the top left. Your own ships are listed first, followed by any others in the save. Then pick a device in the list or click it on the map.

On the map, general storages are green, everything else that holds items is blue and the selected device is orange. Hover over a device to see its name. Devices with the same name are numbered, such as Large Storage #1 and #2.

- **Find something:** type an item or device name in the search box. Searching for "carbon" lists every device on that ship that holds carbon.
- **Change a count:** type a number or use the arrows. Set it to 0 to remove the item.
- **Add an item the storage doesn't have:** start typing in **Add an item**, pick it from the list, set the amount and click **Add**. The list comes from your installed game, so you don't need to have the item already. If the storage does have it, the amount is added to what's there.

### Move items

**Move items...** moves things out of the storage you have selected and into another one. Pick where they go, set how many of each, or click **Everything**, then click **Move**.

- They can go to any general storage on the same ship, or on another ship of yours.
- Worn and part-used items stay worn. If a stack has both, the good ones go first.
- Items reserved by crew stay where they are.

### Top up basics

**Top up basics...** under the device list fills the selected ship up to the amounts on your list. If the list says 30 Energium and the ship has 7, it adds 23. If the ship already has 30 or more, it adds nothing.

- The list starts with 30 each of Infrablock, Hull Block, Energy block, Energium and Fertilizer. Change the amounts, or add and remove items. Changes are saved right away, for all your ships and saves.
- Only general storages count. What's inside machines and cabinets doesn't.
- Items go where most of that item already is, then to wherever there's room. It never overfills a storage, and tells you when something didn't fit.

### Some things to know

- You can only add new items to general storages, such as Large Storage. Machines and special storages, such as cabinets and turrets, only take certain items, so there you can only change what they already hold.
- The editor lets you go over a storage's capacity and shows the total in red. The crew can't put anything else in there until it drops below the limit.
- "Reserved by crew" means someone is already on their way to collect those items, so the count can't go below that number.
- "Being used by the machine" is what a machine is working with, not what's stored in it.

## Crew

![The Crew tab](docs/crew.png)

Pick someone on the left. The list has your own crew, on whichever ship or shuttle they are.

Crew on an away mission are listed too, with **Away mission on** and the name of the ship they're visiting. Save in the game during the mission, and you can heal them and change everything else here like for anyone at home.

| What | Limits |
| --- | --- |
| First and last name | The first name can't be empty |
| Traits | As many as you like, though the game itself gives people one |
| Attributes | 1 to 5 |
| Skill level | 0 to 10 |
| Can learn up to | 0 to 10. This is how far the person can train that skill |
| Augmentations | Two |
| Gear | One item per slot |

- Raising a skill past what the person can learn raises that limit too. Lowering the limit below the level lowers the level.
- **Max all skills** sets every skill to its highest level.
- **Heal all injuries and illnesses** removes them all. It's greyed out when there are none.
- **Clear tiredness** resets the tiredness built up from being awake and working.
- **Fill food** fills their stomach and their reserves of every nutrient, and removes toxins.
- **Clear bad moods** removes the ones listed under it, such as Sleep deprived or My friend died. If something on the ship causes one, such as uncomfortable beds, it comes back. Moods from being hungry, tired, hurt or uncomfortable right now aren't listed, because the game puts them straight back.

If someone's skill was 0, the game had turned that job off for them. Turn it on again in the game's crew menu.

Health and rest can't be typed in, because the game works them out again when it loads the save. Healing and clearing tiredness change what it works them out from.

### Add crew members

**Add crew member**, under the list of people, gives you a new one. They start with the traits, attributes, skills, augmentations and gear of whoever you have selected, and with a made-up name. Change whatever you like, then click **Save changes**.

- The game picks their body, face and clothes when it loads the save. Tick **Look just like...** to get a twin instead.
- They show up next to the person you had selected. If that person is out in a shuttle, in space or on an away mission, they show up next to someone on board one of your ships.
- They start healthy, fed and rested, and don't know anybody yet.
- You need air, food and beds for them, like for anyone else.
- Changed your mind? **Don't add this person** takes them off the list, as long as you haven't saved.

You can't base someone on a prisoner or a refugee.

### Parasites

**Remove all parasites**, under the list of people, gets rid of every parasite on your ships, bases and shuttles, and on crew on an away mission, when you save. The line under it says what there is to remove:

- Parasites that are loose, even the ones still hiding.
- Parasites that haven't hatched yet. The corpse they're in stays.
- A parasite on someone's face. They wake up again.
- Spore infections.

It's greyed out when there are none. New ones can still come from aliens you kill later.

### Augmentations

They're installed right away, with no surgery, parts or research. The line under each box says what it does.

- Skill chips, such as Mining +1, only go in the second slot, like in the game. They let someone train that skill one level higher, and don't raise the level itself.
- If you haven't researched one, the game shows empty slots, but lists it under **Implanted augmentations** and it works.

### Gear

The lists have what the game's own loadout screen offers, and new gear is in perfect condition.

- Changing a slot gets rid of what was in it. To keep it, unequip it in the game first.
- The person's loadout changes too, so they don't go and swap the new item for the old one.
- You can give someone a weapon they don't have the Weapons skill for. The game won't let them pick it up again if they put it down.

## Build

![The Build tab](docs/build.png)

**Sandbox building** turns on the game's own sandbox menu for the save you have open:

- Open the build menu in the game and you get a **Sandbox** section, with free resources and crew.
- The bottom of the three small buttons to the left of the build menu places objects at once, for free, even while paused.
- Your crew still has to build hull, with real materials.
- Untick it and save to turn it off again. Everything you built stays.

**Buildable area** is the space your ship or base can grow into, shown as the outline on the map:

- Sizes are in squares of 28 by 28 tiles. The game allows 3 × 3 at most, and 9 squares for all your ships together.
- The new space is added at the top right and top left of the map. The ship itself doesn't move.
- A size is greyed out when an asteroid, another ship or the edge of the sector is in the way. Fly somewhere emptier and save there.
- It can't be made smaller here. The game can do that, and can also move the ship within its area: when you drop out of hyperspace, drag the ship to **Undeployed**.

Stations and asteroid bases have a buildable area too, with a few differences:

- In a game you play from a base, it can be up to 4 × 4. It doesn't count towards the 9 squares for your ships.
- The new space has no rock in it. You build hull out into it, like you would on a ship.
- A base can't fly somewhere emptier. If something is in the way, play on until it has drifted off, then save.
- It can't be made smaller again, in the game or here. Restore a backup if you change your mind.
- The map's colors show what is on each free square of the asteroid: open ground you can build on, rock, each kind of mineral, salvage, an area you still have to claim, or a square that is blocked by something next to it. The list under the sizes says which color is which. Point at a square to see what it is.

## Backups

Every **Save changes** makes a backup first. Click **Backups** at the top right to manage the ones for the selected save:

- **Back up now** makes one whenever you want.
- **Restore** puts the save back to how it was. It backs up the current version first, so you can undo a restore.
- **Delete** removes a backup for good.
- **Open folder** shows the files.

Each backup is a zip of the whole save, and there are two copies of it:

1. **Next to the save's `game` file.** The game wipes these when it reuses an autosave, or when Steam Cloud brings in a newer copy of your save.
2. **A safe copy** in the `Backups` folder next to the exe, in a folder for each save. The game and Steam never touch it.

The list shows both as one backup, and **Safe copy only** when the first one is gone. You can restore it all the same. **Delete** removes both. Backups from before safe copies existed get one the next time that save is backed up.

Nothing cleans up old backups, so delete them when you have too many.

## If something goes wrong

| Problem | What to do |
| --- | --- |
| "Couldn't find Space Haven" | Click **Game folder** and pick the folder that contains `spacehaven.jar`. The editor remembers it for next time |
| A save you just made isn't in the list | Click **Reload** |
| "The save changed on disk after it was opened" | The game saved after you opened the file, and nothing was written. Click **Reload** and make the change again |
| Your edit isn't in the game | Check that you loaded the same save you edited, and that the game didn't save over it |
| "Unknown item" or "Unknown trait" | The game's own files have no name for it. It probably came from a mod |
| You broke your save | Click **Backups**, pick one from before the damage and click **Restore** |

## Portable

The editor is one exe, and everything it keeps is in the same folder:

| File | What it is |
| --- | --- |
| `SpaceHavenEditor.exe` | The editor |
| `settings.json` | Your settings. If it's missing, the editor makes it with the defaults when it starts |
| `Backups` | The safe copies of your backups |

`settings.json` has two settings, and you can change both in the editor:

- `GameFolder` is the folder you picked with **Game folder**. `null` means the editor looks for your Steam install.
- `Basics` is your **Top up basics** list, with the item numbers the Storage tab shows after each name.

Delete a setting, or the whole file, to get the default back. If you edit it by hand and it can't be read, the editor renames it to `settings.unreadable.json` and starts with the defaults.

The exe unpacks a few DLLs to `%TEMP%\.net\SpaceHavenEditor`. That's only a cache, and it's safe to delete.

To move the editor, move the whole folder. Keep it outside the Space Haven folder, and somewhere you're allowed to write, so not under Program Files.

**If you build it yourself, don't delete the `bin` folder to clean up.** If you run the editor from there, your settings and safe backups are in it. Building again doesn't touch them, and you can also move the contents of `bin` somewhere else.

Older versions kept their files in `%LocalAppData%\SpaceHavenEditor`. The editor moves them over the first time it starts.

## Where the game folder comes from

The editor uses the first of these that has the game in it:

1. The folder you last picked with **Game folder**, kept in `settings.json`.
2. Your Steam install, in any Steam library.

To open another folder just once, start the editor with it: `SpaceHavenEditor.exe "D:\Games\SpaceHaven"`.

## Build it yourself

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). You don't need Visual Studio, or the game to be installed.

1. Get the source. Either clone it, or use **Code > Download ZIP** on GitHub and unzip it:

       git clone https://github.com/Ablecken/spacehaven_saveeditor.git

2. Open a terminal in that folder, the one with `SpaceHavenEditor.slnx` in it.
3. Close the editor if it's running, or the exe can't be replaced.
4. Build the exe. The first time takes longer, because it downloads the packages it needs:

       dotnet publish src/App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o bin

5. Run `bin\SpaceHavenEditor.exe`.

The exe is about 47 MB because .NET is packed inside it, so it runs on a PC that doesn't have .NET. It's the only file you need. Any `.pdb` files next to it are debug info that comes with the packages, and you can delete them.

### Working on the code

| Command | What it does |
| --- | --- |
| `dotnet run --project src/App` | Builds and starts the editor without making the single exe |
| `dotnet test` | Runs the tests |

- `src/Core` reads and writes saves.
- `src/App` is the window, made with Avalonia.
- `tests` has the tests for `src/Core`.

You can also open `SpaceHavenEditor.slnx` in an IDE that supports .NET 10.

To also check that every real save in a game folder is read and written back unchanged, set `SPACEHAVEN_DIR` to that folder before running the tests. This never writes to the folder. In PowerShell:

    $env:SPACEHAVEN_DIR = "C:\Program Files (x86)\Steam\steamapps\common\SpaceHaven"
    dotnet test

## License

[MIT](LICENSE)
