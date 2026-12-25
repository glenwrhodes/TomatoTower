<div align="center">

# 🍅 Tomato Tower

**A Pomodoro timer that stacks a block on today's tower for every work session you finish.**

[![Download for Windows](https://img.shields.io/badge/Download-Windows%20x64-E5533D?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/glenwrhodes/TomatoTower/releases/latest)

[![Build and release](https://github.com/glenwrhodes/TomatoTower/actions/workflows/build.yml/badge.svg)](https://github.com/glenwrhodes/TomatoTower/actions/workflows/build.yml)
![Platform: Windows 10 and 11, x64](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-8E2A1F)

![Tomato Tower: the task list, a work session counting down, and today's tower of five blocks](docs/screenshot.png)

</div>

Focus for 25 minutes and a block drops onto your tower. Each task has its own shade of warm red,
so by the end of the day the tower shows what your time went into. Tomorrow it starts again.

## Features

- **Work and break timer.** 25 minutes of work, a 5 minute break, and every 4th break is a
  15 minute long break. The next phase starts on its own; **Skip** ends the current one early.
  Each phase has its own colour: cream for work, tomato for a break, deep red for a long break.
- **Today's tower.** Every work session that runs all the way out drops a block onto the tower
  (skipped ones don't). It's laid out for an 8-session day, so the empty slots show how far you
  have to go, and it empties at midnight.
- **Tasks linked to sessions.** Add tasks, tick them off, and click one to make it the active
  task. Each finished session is credited to the task that's active when it ends, its block takes
  that task's shade, and every task shows how many sessions it has had.
- **Always-on-top mini mode.** Shrink to a small card that floats above your other windows, with
  the time left, a tiny tower and play/pause. Drag it anywhere.
- **Weekly stats.** A bar chart of this week, Monday to Sunday, with each bar stacked in the task
  shades (today's bar matches today's tower) and the week's total sessions and focus time.
- **Saves as you go.** Tasks and finished sessions are kept between runs, so today's tower is
  standing when you open the app again.

| Mini mode | Weekly stats |
| --- | --- |
| ![The mini window: time left, a tiny tower and play/pause](docs/mini.png) | ![This week's chart, bars stacked in task shades](docs/stats.png) |

## Download and run

1. Download **TomatoTower-windows.zip** from the
   [latest release](https://github.com/glenwrhodes/TomatoTower/releases/latest).
2. Unzip it anywhere and double-click **TomatoTower.exe**.

There's nothing to install and you don't need .NET: everything the app needs is inside the exe.

The app isn't code-signed yet, so the first time you run it Windows may show "Windows protected
your PC". Click **More info**, then **Run anyway**.

### What it needs

- Windows 10 or Windows 11, 64-bit (x64)
- About 70 MB of disk space

## How to use it

1. **Add a task:** type in the box at the top left and press Enter (or click **+**). The first
   task you add becomes the active one; click any other task's name to switch.
2. **Start the timer.** When the 25 minutes run out, a block drops onto the tower in the active
   task's shade, and the break starts. Pause whenever you like; **Skip** moves on without a block.
3. **Tick tasks off** with the circle beside them. Ticking off the active task clears the
   highlight, so pick the next one.
4. **Mini** (top right) swaps the big window for the small floating timer. Its arrows button
   brings the big window back.
5. **Stats** (top centre) shows this week's chart; **Timer** goes back.

Your tasks and sessions are saved in `%APPDATA%\TomatoTower\data.json` after every change. To
start completely fresh, close the app and delete that file. If the file ever can't be read, the
app keeps it aside as `data.unreadable-<time>.json` instead of overwriting it.

## FAQ

**Can I change the 25 / 5 / 15 minute lengths?** Not yet; they're fixed in this version.

**What happens if I close the app mid-session?** Finished sessions are always saved, but a
session that's still running is lost: the timer starts again at 25:00.

**Can I run two copies at once?** Please don't: they would overwrite each other's saved data.

**Does it make sounds or send notifications?** No.

## For video makers

The app can film itself. `--frames` renders its own frames straight to PNG files (no screen
capture and no window), with a scripted take; `--check` builds everything offscreen, tests it and
exits.

```
TomatoTower.exe --frames <folder> [--seconds 6] [--fps 30] [--size 1920x1080] [--speed 600]
                [--task "Write the intro"]... [--start] [--press <second>:<action>]...
                [--demo-week] [--data <file>]
TomatoTower.exe --check
```

Actions for `--press`: `start`, `pause`, `toggle`, `skip`, `mini`, `main`, `stats`, `timer`,
`select:N`, `done:N`, `undone:N` and `add:Title`. `--speed` makes the timer run faster than the
video while the animations stay at normal speed. `--demo-week` fills the earlier days of the week
with made-up sessions (in memory only). Neither mode touches your real data file. Both are
windowless programs, so in PowerShell pipe the output (`| Out-String`) to see it and get the exit
code.

## Building from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows.

```
dotnet build
dotnet test
./tools/run_check.ps1 -Exe src/TomatoTower.App/bin/Debug/net8.0-windows/TomatoTower.exe
./tools/pack.ps1 -Version 1.0.0                      # makes dist/TomatoTower-windows.zip
./tools/verify_package.ps1 -Zip dist/TomatoTower-windows.zip
```

The code is in three projects: `src/TomatoTower.Core` (timer, tasks, sessions, tower and chart
layout, saving; no UI), `src/TomatoTower.App` (the WPF app) and `tests/TomatoTower.Tests`.
Every push to `main` builds, tests and packs the app on GitHub Actions, checks the zip from an
empty folder, and publishes it as the latest release.

---

© 2026 Tiny Moosh Games Inc.
