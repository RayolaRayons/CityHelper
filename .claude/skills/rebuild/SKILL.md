---
name: rebuild
description: Rebuild CityHelper for release by running build\build.ps1 (Release build, unit tests, self-contained publish, portable zip and installer in dist\). Use when the user types /rebuild, with optional script arguments such as -Version 20261201, -SkipTests, -SkipInstaller or -BumpMinor, or asks to rebuild, repackage or produce a new CityHelper build.
---

# Rebuild CityHelper

Run the repo's own build script and report what it produced. The script does the work (build, tests, publish, zip, installer); this skill only runs it safely and reports honestly.

## Run it

1. Use the PowerShell tool from the repo root (`H:\SoftwareDevelopment\source\CityHelper`). Pass along whatever the user typed after `/rebuild` as script arguments (`-Version 20261201`, `-SkipTests`, `-SkipInstaller`, `-BumpMinor`, `-Runtime`). PowerShell parameters are case-insensitive, so `-version` works.

2. First check whether CityHelper is running from `dist\CityHelper`:
   `Get-Process CityHelper -ErrorAction SilentlyContinue | Select-Object Id, Path`
   The script refuses to run in that case (the exe is locked) and says so before changing anything. If it is running, tell the user to close the app and run `/rebuild` again. Do not kill the process: it is the user's own session.

3. Run the script with a timeout of 600000 ms (a build takes about a minute). Keep the output short but keep what matters:
   ```powershell
   .\build\build.ps1 <arguments> *>&1 | Select-String -Pattern ' error |warning CS|Passed!|Failed!|Saved|Restored|running|Successful compile|^==|\.zip|setup-win|CityHelper 2' | ForEach-Object { $_.Line }; "exit: $LASTEXITCODE"
   Get-ChildItem dist -File | Select-Object Name, Length
   ```

## What the script does to `dist\CityHelper`

`dist\CityHelper` is the unzipped portable copy the user runs from. The script saves its `CityHelper.ini` and `Cache` folder to a temp folder before clearing `dist`, and restores them after the zip is made, so settings and downloaded caches survive every rebuild (and are not in the zip). The "Saved" and "Restored" lines in the output confirm it.

Never write test or scratch files into `dist\CityHelper`: they would be treated as the user's settings and kept. If you need to test the script itself, copy it to a scratch folder in the temp directory instead.

## Report

- The result of the tests (`Passed!`/`Failed!` line with counts) and the exit code.
- The artifacts in `dist\` with their sizes, and the version label used. Without `-Version` it is the one already in `Directory.Build.props`; with `-Version` the script rewrites that file.
- Report faithfully. If the build or a test fails, show the failing output and say it failed; do not claim success. If the installer step was skipped (for example Inno Setup was not found), say that.
- Do not commit or push anything.
