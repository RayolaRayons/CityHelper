# CityHelper

Helper tools for City of Heroes (Homecoming and other servers). .NET 9, Avalonia 12, CommunityToolkit.Mvvm.
Windows is the supported platform (the Scheduler and Chat Watcher use Windows features).

## Layout of the repository
| Folder | What it is |
|---|---|
| `CityHelper.csproj`, `Views/`, `ViewModels/`, `Services/`, `Tools/`, `Cli/` | the application (a library; the window and all tools) |
| `CityHelper.Desktop/` | the executable: starts the window, or runs the command line (`Cli/CommandLine.cs`) |
| `CityHelper.Tests/` | xUnit tests for the code that changes files (logs, backups, settings, merge, scheduler) |
| `build/` | `build.ps1` (build, test, package) and `CityHelper.iss` (installer script) |
| `Directory.Build.props` | package versions and the **version of the program** (the one place it is kept) |

## The window
Left: the installation and account selectors and the list of sections, in two groups with a divider:
Logs, PopMenu Hero, Player Notes, Character Ordering, Chat Watcher, Binds | PIGG Viewer, References | Config Sync & Backup, then **Options** (dividers between the groups). Logs (Log Viewer, Log Manager, Private), References (Commands, Badges, Icons, Powers) and Config Sync & Backup (Config Sync, Backup, Scheduler) are each one tool with tabs.
A section may have a menu bar above its page (`ITool.FileGroups` / `RibbonGroups`). Options holds System (theme, macro image cache), Installations, and a page per tool (Logs and Config Sync & Backup each have one page for both of their tabs).

## Settings
One file, `CityHelper.ini`. Each part owns the sections that start with its name (`[LogManager.Options]`, `[ConfigSync.Environment1]`, `[Backup.Options]`...); see `Services/IniStore.cs`. Which items are synced and which are backed up is chosen per installation in one grid (Options > Config Sync & Backup): the `[ConfigSync.EnvironmentN]` sections hold both, the backup flags as `backup_item_<item> = true|false`. Older settings are migrated: an installation without backup flags gets the old global backup list (or its synced items).
- Standalone: beside the program when `portable.txt` (or an existing `CityHelper.ini`) is there.
- Installed: `%APPDATA%\CityHelper`.
The macro image cache (`Cache\MacroImages`), backups (default: `Backup` inside Config Sync's sync folder) and `CityHelper-cli.log` live next to / under the same settings folder.

## Adding a tool
1. A view model deriving from `ViewModelBase` (it takes `AppState` to read the selected installation and account).
2. A view `FooView` next to it; `ViewLocator` pairs `FooViewModel` with `FooView` by name, so no registration is needed.
3. A `FooTool : ITool` (name, `CreateViewModel`, optional `CreateOptionsSection`, `SaveCommand`, `RefreshCommand`, `InformationGroups`).
4. Register it in `Tools/ToolRegistry.cs` and give it a place in the order lists there.

## Building and releasing
`powershell -File build\build.ps1` builds Release, runs the tests (a failing test stops the build), publishes a self-contained single file and makes, in `dist\`:
- `CityHelper-<version>-portable-win-x64.zip`: standalone; its `portable.txt` keeps settings beside the exe.
- `CityHelper-<version>-setup-win-x64.exe`: installer (needs Inno Setup 6 or 7; skipped with a warning if missing).

The version is set from the script, so nothing is edited by hand:
`build\build.ps1 -Version 20261124` sets the shown version; add `-BumpMinor` to also raise the internal assembly version's minor number (2026.15.0 becomes 2026.16.0).
Other switches: `-SkipTests`, `-SkipInstaller`, `-Runtime`.

## Tests
`dotnet test CityHelper.Tests`. The tests use temporary folders and keep their settings beside the test program, never in your profile.

## Command line
`CityHelper.exe /Command [/Command ...] [options]` runs functions without opening the window (for scheduled tasks and scripts). Commands run in the order given:
- `/ConfigSync` Config Sync's copy process (newer side copied across, logs merged: see *Config Sync log merging*)
- `/MergeLog` merge the daily logs into weekly / monthly logs (Options > Logs > Merge type; `/type:weekly|monthly` overrides). With *System channel fix: At merge* the files are fixed first.
- `/FixChannels` insert channels (`[Combat] [System] [Reward] [Auction]`) into lines that have none
- `/FixSystem` a timestamp used as a channel, e.g. `[05:53]`, becomes `[System]`
- `/CleanupLog` log cleanup with the saved settings (a file that would lose more than 20% / 5000 lines is skipped unless `/force`)
- `/Backup` a fresh backup in the configured backup location

Options: `/installation:Name`, `/account:Name` (default: the default installation, its first account), `/file:Path` (FixChannels, FixSystem, CleanupLog: one log only), `/help`.
Results go to the console it was started from and to `CityHelper-cli.log` in the settings folder. Exit code 0 = done, 1 = a problem was reported, 2 = bad command line.
The **Scheduler** tab of Config Sync & Backup creates Windows Task Scheduler tasks (folder `\CityHelper`) that run these commands.

## Player powers (References > Powers)
`Assets/Powers.json` is a built-in list of the player powers from City of Data: the 15 archetypes, their power sets (primary, secondary, pool, epic, inherent) and the full power names as the game uses them (`blaster_ranged.archery.blazing_arrow`); `Services/Powers`, `PowerCache.Load()`. **Options > Update > Powers** downloads a newer copy into `Cache\Powers`, which is used from then on. `Assets/powers_table.csv` (category, powerset, powerset_display_name, power_name, power_display_name) is merged into whichever copy is used when it is loaded: it adds the **Incarnate**, **Inspirations**, **Prestige** and **Temporary Powers** types (given to every archetype) and the powers of the Epic, Inherent and Pool sets that the archetype pages leave out. The filter drills down: the first level is the **category** (*Archetype*, or one of the types that belong to no archetype: Pool, Epic, Inherent, Incarnate, Inspirations, Prestige, Temporary Powers); for *Archetype* the **archetype** comes next, then **Primary** or **Secondary** once an archetype is chosen; the last level is the **power set** (sets with the same name, such as the many Mace Masteries, show their internal name too). Power sets with `_silent` in their internal name (the silent copies of the Incarnate powers) are hidden. The **Powers** tab of References searches it by category, archetype, power set and name, and **Copy Name** copies the name shown in the game while **Copy System Name** copies the full name (`blaster_ranged.archery.blazing_arrow`). PopMenu Hero's **Lookup...** buttons beside *Power Ready* and *Power Owned* open the same search in a window, where **Select** fills the field.

## PopMenu Hero: Get Strings
The **Get Strings...** button at the top of PopMenu Hero opens a window with the commands that open the menu in game, updated as you type, each with a **Copy** button. The menu name is the name of the menu's file (without `.mnu`; for a menu that is not saved yet, the name of its first menu) and can be changed in the window.
- **Macro**: a display name and an optional icon (the same picker as a Locked Option's icon). Without an icon it is `/macro "<displayname>" "popmenu <menuname>"`; with one, `/macro_image "<icon>" "<displayname>" "popmenu <menuname>"`.
- **Bind**: a key gives `/bind "<key>" "popmenu <menuname>"`.
A name with a double quote in it is wrapped in `<& &>` instead of the outside quotes (as a popmenu file does), here and in the Binds tool.

## Private logs (Logs > Private)
`accounts\<account>\logs\private` has one file per person you talked to, named for their account. A line is `MM-dd-yyyy HH:mm:ss Name: text`; one that starts with `-->` is a tell you sent to that character, the others are messages from them. The **Private** tab picks the account from a dropdown, shows or hides the date, time and name (and sent / received messages), and searches the messages. **Scan Characters** reads every private log once and keeps the character names of each file in `Cache\PrivateLogs\characters.json` (a log that has not changed is skipped on the next scan; progress shows in the status bar), so **Find account by character** can look a character up by name and open the account it was seen in. Picking a character opens its account at once and reads that log from disk again (an open chat included), clearing any message search. Each folder's last scan time is kept in the ini (`[PrivateLogs.Scans]`); when the tab loads, only the logs modified after that time are scanned again (a folder never scanned is left to **Scan Characters**), and a log that has changed since the last scan is brought up to date when it is opened. **Remove AFK Messages** takes every message that contains `[AUTO-REPLY -- User is away]` (sent or received, with any lines that continue it) out of the open log, after asking and saying how many there are. The lines that stay are written back unchanged (line endings and text included); a copy of the log is kept first when the Log Manager option *Keep copies* is on (in its copies folder, by default `Archive` in the logs folder), and a log the game has open is skipped.

## Config Sync log merging
With **Merge Logs** (the logs folder) and **Merge Private Logs** (`logs\private`) on, a sync merges instead of copying the newer side:
- A file on one side only is copied to the other. A file on both sides with different content is merged: the unique lines of both, ordered by the timestamp each line starts with (`yyyy-MM-dd` for chat logs, `MM-dd-yyyy` for private logs), and the **same file is written to both sides**. A line repeated inside one file is kept as many times as the file with the most copies has it.
- This applies to private logs and to weekly / monthly logs that changed, and to any daily logs that differ. The weekly and monthly logs are brought up to date first.
- With **Validate orphaned daily logs when merging logs**: a daily log that is in only one of the two folders is checked against the weekly or monthly log of its period (the logs of both folders taken together). If every entry is already in it, the daily log is **discarded** (moved to the `Archive` folder of the side it was on) rather than copied across, and the weekly / monthly log goes to both sides. A log the game has open is not discarded, and nothing is discarded if a weekly / monthly log could not be brought up to date.
- Merging reads both files into memory, so a log over 250 MB is skipped with a message (in the Log Manager, *Remove AFK Messages* shrinks a private log that is mostly auto-replies). Files are compared in blocks, so large logs are not loaded just to see whether they differ.

## Log Manager options in short
(The Log Manager part of Options > Logs.)

- *Keep copies of changed logs* (+ *Copies folder*, default `Archive` inside the logs folder): merged sources are moved there; fixes, inserted channels and cleanups leave a copy with the date and time in its name.
- *System channel fix*: Manual (button, `/FixSystem`) or At merge.
- *Merge type*: No merge, Weekly or Monthly. **Merge** always combines the selected files into one; Weekly / Monthly add a **Merge Weekly / Merge Monthly** button for the daily logs (and set what `/MergeLog` does): each selected log, even a single day, is merged into the log of its week / month, which is created if it is not there yet. **Select Daily Logs** selects every log that is not a merged log.

## Slash command list
`Assets/SlashCommands.json` holds the commands of the wiki's [List of Slash Commands](https://homecoming.wiki/wiki/List_of_Slash_Commands) (working commands only), plus what each command's own page says (one level below the list; no other links are followed): `name`, `aliases`, `description`, `defaultKey`, `wikiUrl`, `params` (`name`, `type`, `min`, `max`, `optional`, and when the page gives them `default` and `numbers`: value and meaning), `rawSyntax`, `toggle` (`++name`, for commands that take 0 or 1), `details`, `examples` and `source`. Saved names, aliases, toggles, examples and text never carry the leading slash (every command is assumed to have it); the References > Commands adds it when showing. It is built into the program (`Services/SlashCommands`, `SlashCommandCache.Load()`), so nothing is parsed at run time. **Options > Update (Slash Commands row, update button)** reads the wiki page again and keeps the result in `Cache\SlashCommands` beside the settings, which then takes over. To refresh the built-in copy, reparse and copy that cache file over `Assets/SlashCommands.json`.

## Macro image cache
`Assets/MacroImages.zip` (the macro image list `macroimages.json` and its 3,280 pictures, from the wiki's Macro image page) is built into the program. The first time the icon lookup (or the start-up check) needs it and there is no `Cache\MacroImages` beside the settings, it is unpacked there (`MacroImageCache.SeedIfMissing()`), so nothing is downloaded and no question is asked. **Options > Update (Macro Images row, update button)** still updates a cache from the wiki. To refresh the built-in copy, sync, then zip the `Cache\MacroImages` folder (`macroimages.json` and `Images/`) over `Assets/MacroImages.zip`.

## Emote list
`Assets/Emotes.json` holds the emotes of the wiki's [Emotes](https://homecoming.wiki/wiki/Emotes) page: `name`, `aliases` and `description` (333 emotes). It is built into the program like the slash command list (`Services/Emotes`, `EmoteCache.Load()`). **Options > Update (Emotes row, update button)** reads the page again and keeps the result in the `Cache/Emotes` folder beside the settings. **References > Commands** shows the two lists as an accordion, **Commands** and **Emotes**, one open at a time, with one search box for both.
