# CityHelper 20261202.6

A consolidation release. Related tools are now tabs of one screen, there is a new Private chat log viewer, new reference lookups (including player powers), a game-style menu preview in PopMenu Hero, and one place to update every cached list.

## Highlights

- **Logs**: Log Viewer, Log Manager and the new **Private** chat logs in one tool
- **References**: Commands, Badges, Icons and **Powers** lookups in one tool
- **Config Sync & Backup**: Config Sync, Backup and the Scheduler in one tool, with a single options grid for what to sync and what to back up. Log merging during sync is smarter.
- **Options > Update**: update every cached list (macro images, slash commands, emotes, badges, powers) from one grid
- **PopMenu Hero**: look up badges and player powers while editing menus, **Get Strings** for macros and binds, a **Game Preview** that shows the menu the way the game does, and larger, clearer toolbar icons

## New

### PopMenu Hero
- **Game Preview** (new toolbar button, beside MNU Preview): opens a window that draws the menu like the in-game popmenu. A dark panel with a white title, bold cyan entries, greyed locked entries, faint dividers, and submenus that open to the right of their entry (hover to open). The entry selected in the editor is lit green with the menus above it opened, and the window updates live as you edit. A dropdown switches between root menus when a file has more than one.
- **Get Strings** (button at the top): builds the slash commands that open a menu. Enter the menu name (filled in from the open menu), then copy the **macro** (`/macro "Name" "popmenu menu"`, or with an icon `/macro_image "icon" "Name" "popmenu menu"`) or the **bind** (`/bind "key" "popmenu menu"`). The icon has a **Lookup...** button for macro images.
- **Badge(s)** has a **Lookup...** button: pick from the cached badge list and its internal name is added to the field (duplicates are skipped).
- **Power Ready** and **Power Owned** have a **Lookup...** button: search the player powers by archetype, type, power set and name. It fills in the full power name, e.g. `blaster_ranged.archery.blazing_arrow`.
- **Larger, clearer toolbar icons**: 24 px icons in bigger buttons. Save As, Import and Collapse Root now have their own pictures instead of copies of Save, Open and Collapse All, and Expand All / Collapse All are redrawn as arrows.
- **Quotes in names**: anywhere a value goes in double quotes (Get Strings, the `.mnu` file) a value that itself contains a double quote is wrapped in the PopMenu Hero escape marks `<& ... &>` instead of outside quotes. The Binds tool does the same and writes a line you didn't edit back exactly as it was.

### References
Command Lookup, Badge Lookup and Icon Lookup are now the **Commands**, **Badges** and **Icons** tabs of one tool, joined by a new **Powers** tab. Each lookup loads when its tab is first opened. The status bar shows the count for the tab you are on.

**Powers**
- Player powers (archetype > power set > power) from City of Data, with a built-in list so it works the first time and an update under Options > Update.
- A first-level **category** filter: Archetype, Pool, Epic, Inherent, Incarnate, Inspirations, Prestige, Temporary Powers and so on. Choose **Archetype** to get the archetype filter, then Primary / Secondary, then the power set. Every level narrows the one below it.
- Powers from a built-in table (`powers_table.csv`) fill in the sets the archetype pages leave out: Incarnate, Inspirations, Prestige, Temporary Powers, and powers missing from Epic, Inherent and Pool sets.
- Sets with the same name (for example Earth Mastery as `earth_mastery` and as `stone_mastery`, or the many Mace Masteries) are **one entry** in the power set list, showing the powers of all of them.
- Sets with `_Silent` in their name are hidden.
- Two copy buttons per power: one copies the **display name**, one the **system name**.
- A built-in list of player powers is included (from City of Data).

### Logs > Private
Read and search your private chat logs (`logs\private`, one file per person you talked to).
- Pick the **account** from a dropdown. Show or hide **dates**, **times** and **names**, and show only **sent** or **received** messages. Your choices are remembered.
- **Search** lists only the matching messages and highlights the text.
- **Find account by character**: type part of a character name and click a match to open that account's log straight away, read fresh from disk.
- **Scan Characters** reads every private log once and caches each file's character names (`Cache\PrivateLogs\characters.json`). Unchanged logs are skipped on later scans, and progress shows in the status bar. The first scan of about 1,900 logs took roughly 7 seconds in testing.
- The last scan time of each folder is kept in `CityHelper.ini`. When the tab loads, only logs modified since then are scanned again.
- Logs over **100 MB** show a "Loading..." indicator and load in the background instead of looking frozen. Switching to another log cancels the read.
- **Remove AFK Messages** removes every message containing `[AUTO-REPLY -- User is away]` (sent or received, with any continuation lines) from the open log. It asks first and shows the count. A copy of the log is kept beforehand when the Log Manager option *Keep copies* is on. The lines that stay are written back byte-for-byte, and a log the game has open is skipped.

### Options > Update
One grid for **Macro Images, Slash Commands, Emotes, Badges and Powers**: built-in count, downloaded count, last updated, and an update button for each. Progress shows in the status bar. These buttons used to be spread over the System page, which now only holds the theme.

### Config Sync & Backup
- The Scheduler is now a third tab here.
- One options page for both. A grid lists each item with a **Config Sync** and a **Backup** checkbox. The backup location is on the same page.
- Backup items are now chosen **per installation**, with the same "use default" inheritance as Config Sync.
- `/Backup` on the command line uses the selected installation's backup items.
- **Smarter log merging during sync:**
  - **Private logs**: the unique lines of both copies are merged and ordered by timestamp, and both sides end up with the same file. This also fixes private logs copying their own content again and again, because the merge was applied on both sides.
  - **Weekly and monthly logs** that changed are merged the same way.
  - **Dailies in one place but not the other**: if the daily's content is already in the matching weekly or monthly log, the daily is discarded and the weekly or monthly log is synced to both locations.

### Log Manager
- Each log shows what **Clean Up Logs**, **Insert Channels** and **Fix System** would change (scan counts, cached in `Cache\LogManager`). New daily logs are scanned automatically.
- **Scan All** becomes **Scan Selected (n)** when files are selected.
- A **select all** checkbox in the header, and **sortable columns** (File, Size, Modified, Cleanup, Insert, Fix).
- The **Merge Weekly / Merge Monthly** button is always shown. It is disabled, with a tooltip, until Merge type is set to Weekly or Monthly.
- **Insert Channels, Fix System and Clean Up Logs** now live only in the Log Manager (removed from the Log Viewer). Clean Up Logs asks first when a lot would be removed.

### PIGG Viewer
- The texture preview shows the texture's archive path, its flags (with fade values), and notes for normal maps and fading textures.
- **Export with Path** exports a texture into the chosen folder, recreating its archive sub-folders.
- Packing a texture now supports uncompressed 32-bit (A8R8G8B8) images for the mip block, and fades the small mip levels of textures with the Fade flag. After packing, relevant warnings are shown.

## Changed

- **Navigation** is now in three groups with dividers: *Logs, PopMenu Hero, Player Notes, Character Ordering, Chat Watcher, Binds* | *PIGG Viewer, References* | *Config Sync & Backup, Options*.
- **Tool names**: PopMenu Hero, Chat Watcher and Binds (spaced Title Case).
- **Consistent wording**: *Sync* is used only for Config Sync; downloading lists is *Update*. Reload buttons say **Reload from disk**, and more buttons have tooltips. Clean Up Logs, Select/Selected and the Options paths (e.g. *Options > Logs*) are named consistently. The picker windows are titled Select Macro Image / Badge / Power.
- Icon-only buttons (previous/next, remove) use vector icons.
- Downloads and long scans report **what they are on and how many of how many** in the status bar.
- If the macro image list is missing, it is downloaded with status-bar progress instead of a question (the program ships with a built-in copy).
- The installation editor uses Save/Cancel.
- **Rebuilding** (`build\build.ps1`) keeps the portable copy's `CityHelper.ini` and `Cache` folder, so settings and downloaded lists survive a rebuild.

## Upgrading

- **Backup settings migrate automatically.** An installation without backup flags gets your old backup item list, or its synced items if you never set one. Backup items are now saved as `backup_item_<item>` in the `[ConfigSync.EnvironmentN]` sections.
- Settings you changed on the old Backup, Log Viewer and Log Manager option pages are kept; the pages are combined.
- New settings and cache locations: `[PrivateLogs.*]` in `CityHelper.ini`, `Cache\PrivateLogs`, `Cache\Powers`.

## Known limitations

- *Remove AFK Messages* works on the open private log only. With *Keep copies* on, a very large log is copied first, so allow disk space for it.
- If Config Sync merges private logs, a later sync can bring removed lines back from the sync folder's copy.
- *Scan Characters* must be run once per folder before character search finds anything.
- In the Powers lookup, Inherent powers are shared across archetypes in the source data, so choosing one archetype with the Inherent category lists all inherent powers.
- Game Preview shows locked options greyed and cannot evaluate requirements, so menus or entries hidden by `Requires` / `VisibleRequires` are still shown.

## Downloads

- `CityHelper-20261202.6-portable-win-x64.zip`: unzip anywhere and run `CityHelper.exe`. Settings stay beside the exe.
- `CityHelper-20261202.6-setup-win-x64.exe`: installer. Settings are kept in `%APPDATA%\CityHelper`.

Both are self-contained for 64-bit Windows; no .NET install is needed.
