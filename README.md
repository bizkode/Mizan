<p align="center"><img src="src/Mizan.App/Assets/mizan_logo.jpg" alt="Mizan" width="360"></p>

# Mizan: weighbridge management system

[![CI](https://github.com/OWNER/REPO/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/OWNER/REPO/actions/workflows/ci.yml)

**Mizan** (Amharic for "balance") manages an industrial weighbridge: it reads the weight from the indicator over a serial
port, records two-pass weighings (loaded and empty), charges a fee per truck type, prints dealer and driver receipts in
English or Amharic, and keeps searchable, tamper-resistant records with an append-only activity log.
It is a Windows desktop application built with **.NET 10**, **Avalonia UI** and **SQLite**, and runs fully offline.

Capstone project, Department of Software Engineering, Adama Science and Technology University (ASTU).
Pilot site: Alpha Food Complex, Adama.

| | |
|---|---|
| Runs on | Windows 10 (1607) or newer, 64-bit or 32-bit. *.NET 10 does not run on Windows 7 / 8.1.* |
| Built with | .NET 10 SDK, Avalonia 11.3, SQLite (Microsoft.Data.Sqlite 10) |
| Languages | English, Amharic (switch any time, nothing needs a restart) |
| Time | 12-hour clock, always Ethiopia time (GMT+3), whatever the PC's own time zone is |

## Contents

1. [Features](#features)
2. [Requirements and dependencies](#requirements-and-dependencies)
3. [Setup](#setup)
4. [Usage](#usage)
5. [Tests](#tests)
6. [Project structure and architecture](#project-structure-and-architecture)
7. [Contributing and branching](#contributing-and-branching)
8. [Team](#team)
9. [Credits and acknowledgements](#credits-and-acknowledgements)

## Features


* **Modern interface** - light and dark theme, collapsible navigation, responsive layout (the window can be resized freely), clear line icons, bundled fonts (Noto Sans + Noto Sans Ethiopic) so Amharic text is drawn correctly on every PC.
* **Live weight shows digits only.** *Stable / moving / no signal* and the COM status are shown around the number, never inside it.
* **More COM settings** - port (automatic or chosen), baud rate (any value, with presets), data bits 5-8, parity none/odd/even/mark/space, stop bits 1/1.5/2, flow control none/RTS-CTS/DTR-DSR/XON-XOFF, DTR/RTS lines, plus stable-weight tuning and a live serial monitor. Defaults are the original 9600 8N1.
* **Sign-in with name and password** - four levels: *Agent* (the seller / owner of the system), *Super-Admin*, *Admin* and *Operator*. The very first start asks you to create the Agent (there is no default password); an installation updated from an older version keeps its users and tickets and asks for the Agent on its first start after the update. Only the Agent creates Super-Admins, only a Super-Admin creates Admins, an Admin creates Operators. The Agent can use every operating, reporting, monitoring and configuration feature; Super-Admins and Agents get the **detailed reports** (the operator of the 1st and of the 2nd weighing, both alibi numbers) on screen, in CSV and in PDF.
* **Manual weight entry** for operators and administrators. The 1st and the 2nd weight can be typed together (saved once) or the 2nd weight later. A saved weight is locked (database triggers).
* **Customer and material are required** at the 2nd weighing and for every manual entry (checked in the service *and* by a database constraint).
* **Reports** can export *the search results only* or *all tickets* - to CSV or PDF.
* **Receipts** no longer show the barcode or the weighing fee. They show the operator of the **2nd weighing**. On A4 there is a wide gap with a dashed cut line between the two copies, so they are easy to tear apart. The bottom line reads: *Developed by Papi: +251924939752 (Telegram icon) t.me/bekaloo*.
* **Success animation** - creating or completing a ticket shows a green check card for a moment.
* **Truck types and weighing fees** - different trucks pay different fees. At the weighing, the operator taps the truck's picture (*Isuzu*, *Isuzu FSR*, *Container truck*, *Sino truck with trailer*, all drawn facing right, or *Other*); the fee of that type goes on the ticket. Administrators set the fee of each type under *Master data > Fees*. *Other* uses the company fee. A completed ticket keeps the fee it was charged, whatever the fee is later. The truck type is also shown in the reports, the CSV and the PDF.
* **Activity log** - what administrators do (changing fees, master data, users, settings, backups, exports, voiding tickets ...) is written to an append-only log (the database refuses any change or deletion of a log line). The **Super-Admin** and the **Agent** read it under *Activity*: search, dates, newest first, 100 lines per page.
* **Fast on years of data** - searches, totals and exports are quick with 150,000+ tickets; see *Speed* below.
* **Free trial and paid features** - see below and [docs/LICENSING.md](docs/LICENSING.md).
* **Clean installation** - the installer ships no database. The program creates an empty one on first start.

The weighing fee is kept per ticket for reports and CSV (see *Truck types and weighing fees* above); it is not printed on the receipt.

### Free trial and paid features


Every feature works during a **free trial** (hours and/or completed tickets, set by the Agent under *Settings*). The trial is **invisible**: no countdown, no reminder, no "trial" text anywhere (only the Agent sees the trial boxes, to set it up). The first sign is the moment it ends: the padlocks appear. After it, these features show a padlock and ask for an **activation key**: receipts in bulk (tick receipts or *Select all* in the reports, one PDF or print, one copy each, portrait, no dealer / driver line), receipt PDF, CSV and PDF report export, database backup, customers / materials / vehicles / places, serial monitoring and configuration, and the weighing fee by truck type (without it weighing carries on and every ticket pays the standard fee). The activation window offers monthly, annual and lifetime keys and shows the seller's contact details (mailbekalu@gmail.com). Keys are made with the **key maker window** (`tools\KeyMaker.bat`; a command-line version is `tools/Mizan.KeyGen`) - **read [docs/LICENSING.md](docs/LICENSING.md) before selling**: press *Set up now* once to make your own key pair.

## Requirements and dependencies

**To build and develop**

* Windows 10 or 11 (the program uses Windows printing and the Win32 serial API; the business layer and tests also build on Linux and macOS).
* [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.100 or newer, pinned by `global.json`).
* An IDE: Visual Studio 2022 (17.14+) or JetBrains Rider, or VS Code with the C# Dev Kit.
* Optional: [Inno Setup 6.3+](https://jrsoftware.org/isinfo.php) to build the installer.

**NuGet packages** (restored automatically by `dotnet restore`)

| Package | Version | Used for |
|---|---|---|
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent | 11.3.23 | User interface |
| Avalonia.Controls.DataGrid | 11.3.13 | Report tables |
| Microsoft.Data.Sqlite | 10.0.15 | Database (includes the native SQLite engine) |
| System.Drawing.Common | 10.0.15 | Windows printing, receipt logo conversion |

**Hardware (optional):** a weighbridge indicator with RS-232 or USB-serial output (default 9600 8N1). Without one the
program runs normally and weights can be entered manually.

## Setup

```
git clone https://github.com/OWNER/REPO.git
cd REPO
dotnet restore
dotnet build -c Release
dotnet run --project src/Mizan.App
```

On the first start the program asks you to create the **Agent** account (there is no default password). The Agent then
creates a Super-Admin, the Super-Admin creates Admins, and Admins create Operators.

Program options: `--data "D:\folder"` (use another data folder), `--software-render` (draw with the CPU, for very old
graphics drivers or remote desktop).

**Installer**

```
build_installer.bat           (64-bit)
build_installer.bat x86       (32-bit)
```

The result is `installer\output\Mizan_Setup_v2.0.0_x64.exe`. The program is published *self-contained*, so the target PC
needs no .NET installation. `publish.bat` alone only publishes the folder `publish\win-x64`.

## Usage

1. **Sign in** with your account. The menu shows only what your role may use.
2. **Settings > Scale:** choose the COM port (or *Automatic*) and check that the live weight appears. Choose the receipt printer and language under *Settings > Printing*.
3. **Master data** (Admin): add customers, materials, vehicles and places, and set the fee of each truck type under *Fees*. The Super-Admin sets the company name, address, phones and receipt logo under *Company*.
4. **Weighing:** type the plate, choose customer, material and truck type, wait for **STABLE** and press *Capture 1st weight*. When the truck returns, type the plate again (the open ticket is found) and press *Capture 2nd weight*. The net weight is calculated and the dealer and driver receipts are printed.
5. **No signal from the scale?** Switch to *Manual entry* and type the weights; the ticket is marked "Manual".
6. **Reports:** search as you type, open a ticket, reprint, void with a reason, or export to CSV or PDF.
7. **Activity** (Super-Admin, Agent): see every administrative change, newest first.
8. **Back up** from *Settings > Data > Back up the database*.

## Tests

```
dotnet run --project tests/Mizan.SelfCheck -c Release
```

This runs 184 automated checks against a real SQLite database: the scale protocol and stable-weight detection, business
rules, numbering, search and totals, rollback, sign-in lock-out, manual entry, receipts and reports, 12-hour GMT+3 times,
export scope, COM settings, the licence and its trial rules, truck fees, the activity log, the company logo rules, speed on a
150,000-ticket database, and the translation table (every key in English and Amharic, no missing or unused text).
`AWB_PERF_TICKETS=20000` runs a smaller, quicker speed test; `AWB_PERF_REPORT=1` prints every timing.

The same command runs on every push and pull request in GitHub Actions (`.github/workflows/ci.yml`).

### Speed


* **Searches never freeze the screen.** The Reports search reads the database on a background thread; the table is replaced in one step when the answer arrives, and a newer search always wins over an older, slower one.
* **The database does the work.** Tickets are found through indexes (including one for "status + newest first"), the list and the totals come out of one read, and reads take no write lock, so a long report never delays a weighing.
* **Exports stream.** CSV is written row by row straight from the database, so years of tickets never have to fit in memory.
* **Cheap screens.** Lists are refreshed with one change notice, the weighing screen reloads with one database read after every weighing, truck pictures are decoded once, and the live weight is read by a timer (10 times a second) instead of being pushed from the serial thread.
* **Fast start.** `publish.bat` publishes ReadyToRun code (no JIT warm-up for the program's own code), with tiered compilation and no profiling overhead.

The check program measures it: `AWB_PERF_REPORT=1 dotnet run --project tests/Mizan.SelfCheck -c Release` prints the time of every search and export on a 150,000-ticket database (a typical search takes 40-100 ms; `AWB_PERF_TICKETS=20000` runs a smaller, quicker version).

## Project structure and architecture

```
src/
  Mizan.Core        rules and documents, no UI, no database      (domain, services, receipts, PDF, translations, settings)
  Mizan.Scale       the serial port: Win32 COM, protocol, stable-weight detection
  Mizan.Data        SQLite: schema, triggers, repositories
  Mizan.ViewModels  what each screen shows and does (MVVM, no Avalonia types)
  Mizan.App         the Avalonia screens, styles, icons, printing, dialogs (composition root)
tests/Mizan.SelfCheck   the automated check program
tools/Mizan.KeyTool     the key maker's logic (tested by the check program)
tools/Mizan.KeyGen.Ui   the key maker window (tools\KeyMaker.bat)
tools/Mizan.KeyGen      the key maker on the command line      (all three tools: seller only, NOT shipped to customers)
installer/              Inno Setup script
docs/                   ARCHITECTURE.md, TRANSLATIONS.md, LICENSING.md
```

Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) first: it explains the layers and where to change what.
Most public types (about 70% today) carry XML documentation comments (`///`); completing them is part of the QA checklist.

### Data


Everything is stored in `C:\ProgramData\Mizan` (created by the installer, writable by every Windows user; a PC updated from the
program's old name keeps using `C:\ProgramData\AlphaWeighingBridge`):
`weighbridge.db` (tickets, users, master data), `settings.json` (COM port, printing, language, theme), `logs\`, `exports\`.
Back the database up from *Settings > Data > Back up the database*.

### Good to know


* The Amharic texts were written for this project and should be read once by a native speaker (see [docs/TRANSLATIONS.md](docs/TRANSLATIONS.md) - fixing a word is a one-line change).
* Receipts print in English by default; choose the receipt language under *Settings > Printing*.
* Printing uses the Windows printer (A4 page with two copies, or an 80 mm roll with two slips). *Save as PDF* works without a printer.

## Contributing and branching

We use **main / develop / feature branches**. Read [CONTRIBUTING.md](CONTRIBUTING.md) before your first change.
In short: branch from `develop` as `feature/<issue>-<short-name>`, keep the checks green, open a pull request into
`develop`, and get one review from another team member. `main` only receives tested releases.

## Team

| Member | ID | Role |
|---|---|---|
| Bekalu Tilahun | UGE/31630/15 | [role] |
| Gedam Shawul | UGE/31613/15 | [role] |
| Habtamu Tesfaye | UGE/31592/15 | [role] |
| Kasahun Birhanu | UGE/31593/15 | [role] |
| Mesfin Gezahegn | UGE/31620/15 | [role] |
| Nibret Dereje | UGE/31595/15 | [role] |
| Sisay Shewarega | UGE/31600/15 | [role] |
| Sultan Dekebi | UGE/31623/15 | [role] |
| Urgesa Alemayehu | UGE/31624/15 | [role] |

Faculty supervisor: [name].

## Credits and acknowledgements

* Parts of the code, documentation and diagrams were produced with the help of an AI assistant (Claude, by Anthropic),
  with the approval of our faculty supervisor. The team reviewed, tested and is responsible for all of it.
* [Avalonia UI](https://avaloniaui.net) (MIT), [.NET](https://dotnet.microsoft.com) (MIT),
  [Microsoft.Data.Sqlite](https://learn.microsoft.com/dotnet/standard/data/sqlite/) (MIT) and [SQLite](https://sqlite.org) (public domain).
* [Noto Sans and Noto Sans Ethiopic](https://fonts.google.com/noto) fonts (SIL Open Font License 1.1).
* [Inno Setup](https://jrsoftware.org/isinfo.php) for the installer.
