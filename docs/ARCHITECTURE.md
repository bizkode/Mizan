# Architecture

The program is split in layers. A layer only knows the layers above it in this list, so every piece can be understood and tested on its own.

```
Core  <-  Scale  <-  ViewModels  <-  App (Avalonia)
Core  <-  Data   <-  App (only the composition root)
```

| Project | Contains | Knows about |
|---|---|---|
| **Core** | Domain classes, business rules (`WeighingService`, `AuthService`, `MasterDataService`), receipt and report layout, the small PDF writer, translations, settings files | .NET only |
| **Scale** | `Win32Serial` (the original raw COM code), `ScaleProtocol` (reads the indicator's text lines), `StableWeightTracker`, `ScaleConnection` (opens the port, reconnects, serial log) | Core |
| **Data** | `SqliteStore`, schema with triggers and CHECK constraints, repositories | Core |
| **ViewModels** | One view-model per screen. Plain classes with properties and commands | Core, Scale |
| **App** | Windows, views (`.axaml`), styles, icons, printing, file dialogs, the composition root (`AppHost`) | everything |

**Rules**

* A *rule* (who may do what, what must be filled in, how a number is built) lives in Core and is also enforced by the database where possible. Screens never decide anything.
* A view-model never uses an Avalonia type. Things only Windows can do (dialogs, printing, opening files) are small interfaces (`IDialogService`, `IReceiptPrinter`, `IFileLauncher`, `IUiDispatcher`, `IPdfAssets`) that App implements and the tests replace with fakes.
* A screen never reads the serial port. A timer asks `LiveWeightViewModel` for the latest value 10 times per second, so heavy serial traffic can never slow the interface.

## Following one action: "Capture 1st weight"

1. `WeighingView.axaml` - the button is bound to `CaptureCommand`.
2. `WeighingViewModel.Capture` - checks the scale reading (signal, not zero, stable), then calls
3. `WeighingService.RecordFirstWeight` (Core) - validates, numbers the ticket, saves through
4. `SqliteStore` / `TicketRepository` (Data) - one transaction; triggers lock the weight.
5. The view-model refreshes its lists; the view updates through bindings.

## Screens

| Screen | View | View-model |
|---|---|---|
| Sign-in / first start | `Views/Login/LoginView` | `LoginViewModel` |
| Frame (navigation, header) | `Views/Shell/ShellView` | `ShellViewModel` |
| Weighing | `Views/Weighing/WeighingView` | `WeighingViewModel`, `LiveWeightViewModel` |
| Reports | `Views/Reports/HistoryView` | `HistoryViewModel` |
| Master data (admin; customers / materials / vehicles / places are paid features) | `Views/MasterData/*` | `MasterDataViewModel` + one tab view-model per list (`FeesTabViewModel` for the truck fees) |
| Activity log (Super-Admin and Agent) | `Views/Activity/ActivityView` | `ActivityViewModel` |
| Settings (admin) | `Views/Settings/SettingsView` | `SettingsViewModel` |

## Users and rights

Four levels, each created by the one above it: **Agent** (made at first start) creates **Super-Admins**, a Super-Admin creates **Admins**, an Admin creates **Operators** (`Roles.CreatableBy` / `CanCreate`). The Agent has every operating, reporting, monitoring and configuration right; Super-Admins and Agents get the *detailed* reports (`AppSession.IsSuperAdmin`, `HistoryViewModel.IsDetailed`). The rules are in Core (`MasterDataService.SaveUser`), the Users tab only offers the roles the signed-in user may create.

## Truck types and weighing fees

* `Core/Domain/TruckTypes` - the five types (`ISUZU`, `ISUZU_FSR`, `CONTAINER`, `SINO_TRAILER`, `OTHER`) and `FeeSchedule` (type to ETB). Fees live in the `truck_fees` table (migration 3); `OTHER` is the company fee. `MasterDataService.SaveFees` is the only writer (admins; validated; every change is logged).
* A ticket stores its `TruckType` and the fee it was charged when completed (`WeighingService`); changing a fee never rewrites finished tickets. The type is required before a ticket can be completed.
* The weighing screen shows one picture tile per type (`TruckOption`, `Button.truck` style, `TruckIconConverter` decodes each picture once). Pictures are `App/Assets/Trucks/*.png`, drawn facing right.

## Activity log

* `Core/Domain/Activity.cs` (`ActivityEntry`, `ActivityActions`), `ActivityService` (read, only for the Super-Admin and Agent), `ActivityLog.Write` (called inside the same transaction as the change it records, so a change and its log line are saved together or not at all), `ActivityDescriber` (the sentence in English or Amharic).
* Only actors with admin rights are logged. The table is append-only: database triggers refuse UPDATE and DELETE (migration 3).
* To log another action: add a code to `ActivityActions`, call `ActivityLog.Write` (or `Activity.Record` from a screen for things that are not a database change, like an export), and add its two sentences to `Strings.Fees.cs` (the `activity.*` keys).

## Speed

* **Reads and writes are different.** `SqliteStore.Run` is a write transaction (`BEGIN IMMEDIATE`, `synchronous=FULL`: a committed ticket survives a power cut). `SqliteStore.Read` takes no write lock, sees one consistent snapshot and refuses writes (`query_only`), so reports never delay a weighing (WAL mode).
* **Indexes** answer the common searches (`ix_tickets_status_nr` for "this status, newest first", plate, date, customer). The status filter is written so the index is used (`TicketRepository.AddStatus`).
* **One read per screen refresh** (`WeighingService.GetScreenData`, `SearchWithSummary`) instead of one per list.
* **Streaming**: `Db.QueryStream`, `ITicketRepository.Stream` and `WeighingService.ExportCsv` hand rows over one at a time. The typed `Rd.*` getters read values without boxing.
* **Background searches**: `IBackground` (`ThreadPoolBackground` in the program, `InlineBackground` in the tests) runs the Reports search away from the screen's thread; `LatestOnly` makes sure an old answer never replaces a newer one. `BulkObservableCollection.ReplaceAll` refreshes a list with one change notice.
* `PerformanceChecks` in the check program fills a database with 150,000 tickets and gives every search and export a time budget.

## Free trial, locks and activation

* **Core/Licensing** - `LicenseService` (trial by hours and/or tickets, signed activation keys, tamper-resistant state in three files), `LicenseKeyCodec` (ECDSA P-256 signature check; the shipped program has only the *public* key), `MachineCode`. `LicenseService.Require(PaidFeature)` is the service-side guard.
* **ViewModels/Licensing/LicenseViewModel** - what the screens need: status text, `Allow(feature)` (opens the activation window when locked), offers, contact details, copy / paste / activate commands, the Agent's trial boxes. A paid feature's command starts with `if (!License.Allow(PaidFeature.X)) return;`.
* **App** - `Controls/LockOverlay` (put it last inside a `Panel` on top of what it locks; `Compact="True"` for a single button), `Views/Licensing/ActivationPanel` (the window, hosted by `ShellView`), the header chip in `ShellView`, the licence card in `SettingsView`. While the trial runs, nothing about it is shown to anybody but the Agent (`LicenseViewModel.ShowStatusChip` / `ShowStatusLine` / `ShowLicenseCard` are false); the lock overlays are the first sign when it ends. `WindowsMachineId`, `AvaloniaClipboardService` and `FileLauncher.OpenUrl` are the Windows parts.
* **tools/** (the seller's key maker, never shipped, not in the solution): `Mizan.KeyTool` is the library with all the work - `KeyMaker` (setup check, `CreatePair`, `Issue`, `Check`, `History`, `BackupTo`), `KeyMakerSettings` and `ViewModels/KeyMakerViewModel` (no Avalonia, tested by the check program like every other view-model). `Mizan.KeyGen.Ui` is the window (`MainWindow.axaml` plus `WindowHost`, which does the folder dialogs, the clipboard and Explorer) and `Mizan.KeyGen` is the command line; both are thin layers over KeyTool. The window is English only. See `LICENSING.md`.

To make another feature paid: add it to `PaidFeature`, start its command with `License.Allow`, call `Require` in the service that does the work, and put a `LockOverlay` over its button.

A paid feature that **must not stop everyday work** (the weighing fee by truck type) degrades instead of throwing: the services take a `Func<bool>` (`WeighingService`, `MasterDataService`: `() => license.IsUnlocked(PaidFeature.TruckFees)`), and while it is false the truck type is ignored and never required, every ticket pays the standard fee (`TruckTypes.Other`), and only the per-type fees are refused (`err.feature_locked`). The view-models mirror it (`TruckFeesLocked`, `FeesTabViewModel.PerTypeLocked`), re-evaluated when the licence changes, and the screens put a compact `LockOverlay` over just the tiles and the per-type fee boxes.

## Look and feel

* `Styles/Theme.axaml` - every colour and font. Change the brand colour here.
* `Styles/Controls.axaml` - how buttons, inputs, cards, lists and tables look (by class: `Classes="primary"`, `Classes="card"`).
* `Styles/Icons.axaml` + `Controls/Icon.cs` - line icons (`<c:Icon Key="print" />`). To add one, add a `StreamGeometry` named `Icon.<name>` (24 x 24 grid).
* `Controls/AdaptiveGrid.cs`, `Controls/SplitPanel.cs` - the two layout panels behind the responsive screens: forms and cards switch between 1, 2, 3 or 4 columns, and the side panels move below the main area on a narrow window.
* The navigation shows icons only below 1120 px width.

## Language

Every visible text is `{loc:T some.key}` in XAML (or a `Localizer` call in code). See `TRANSLATIONS.md`.
Text that must change with the language but is built in a view-model (a step name, a tab title) is a property that re-raises on language change (`RefreshOnLanguageChange`).

## Time

`EthiopiaClock` returns UTC + 3 hours. Tickets store that company time as text (`yyyy-MM-dd HH:mm:ss`); `TimeFormat` is the only place that formats it, always as `dd/MM/yyyy hh:mm tt`.
