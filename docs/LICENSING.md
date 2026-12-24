# Free trial, paid features and activation keys

This page is for the **seller** (the Agent). Customers see nothing about the trial while it runs; they only see the lock overlays, the header chip (after the trial) and the activation window.

## What is free and what is paid

Everything works for the free trial. **The trial is invisible**: there is no countdown, chip, card or reminder, in the header or in Settings (only the Agent sees the trial boxes, to set the limits). The end of the trial is noticed only when it happens: these features are then locked (a padlock covers them; a click opens the activation window):

| Feature | Where |
|---|---|
| Receipts in bulk (tick receipts or *Select all*, export one PDF or print them) | Reports |
| Save a receipt as PDF | Reports, Weighing (last result) |
| Export CSV, export PDF report | Reports |
| Database backup (and *Rescan* / *Defaults* of the COM port) | Settings |
| Customers, materials, vehicles and places | Master data |
| Serial monitor and COM / reading settings | Settings |
| Weighing fee by truck type (the picture tiles on the weighing screen and the fee of each truck type) | Weighing, Master data > Fees |

Weighing, ticket creation, printing a single receipt, reports on screen, users and company settings stay free.

**Truck types never stop the weighing.** While that feature is locked the weighing screen does not ask for a truck type (the tiles are covered by a small padlock), a ticket does not need one, and every ticket pays the **standard fee** - the *Other truck* row in *Master data > Fees*, which an administrator can always change. The fee of each truck type (Isuzu, Isuzu FSR, container, Sino with trailer) is covered by padlocks until a key is activated; the fees already saved are kept and apply again at once.

## The free trial

The Agent decides how long it lasts: **Settings > License & free trial** (visible to the Agent only).

* *Trial hours* - the trial ends after this many hours (counted from the first start).
* *Trial tickets* - the trial ends after this many completed tickets.
* Whichever limit is reached first ends the trial. **0 means "no limit" on that side; 0 and 0 means there is no trial at all.**
* *Restart trial* starts the countdown again from now (the Agent decides when a customer deserves another go).

Changes are saved automatically a moment after typing.

## Selling a key

1. The customer opens the activation window (a click on any locked feature, or the header chip, which appears once the trial is over) and sends you the **machine code** (`XXXXX-XXXXX`) - by e-mail, Telegram or phone. The window also has a button that opens an e-mail with the code and the chosen offer already written.
2. You make the key on your own computer with the key maker window (see below): paste the machine code, pick the plan, press *Make key*.
3. The customer pastes the key (*Paste* button) and presses *Activate*.

A key works on **one computer only** (it is made for that machine code) and carries its own end date: monthly = 31 days, annual = 366 days, lifetime = never. The end date is counted from the day you make the key, so make it when the customer pays. A key that is already used (or older than the one in use) is refused.

### The key maker (window)

Open it with **`tools\KeyMaker.bat`** (the first time it builds the window, about a minute; then it opens at once). It is **not** part of the customer's installation and is not in the solution file. Keep it on your own computer.

**The first time - one button.** The card on top says *Not set up yet*. Press **Set up now**. It

1. makes your key pair (a private key and a public key) in `Documents\Mizan Keys` - outside the program folder, so the private key can never be zipped, committed or copied with the program by accident (*Change* picks another folder);
2. finds the program's `LicenseKeys.cs` by itself (the window sits inside the program folder) and writes the public key into it - nothing to copy by hand.

Then **rebuild the program and the installer**, and press **Back up keys** to copy the private key to a USB drive. The card turns green and says *Ready*. If the program folder cannot be found (a stand-alone copy of the window), press *Choose program folder* once and pick the folder that contains `src`; the window remembers it.

**Already made keys with the old command-line tool?** That tool left `license_private.key` and `issued_keys.csv` next to the program (`tools\Mizan.KeyGen\bin\Debug\...`), where a *Clean* or rebuild can erase them - and then nobody can ever make a key for the programs you already sold. The key maker finds such keys by itself: the card says *Keys from an earlier setup were found* and offers **Copy found keys** instead of *Set up now*. One click copies the private key, the public key and the list of keys made into your safe key folder (the originals stay where they were, and the numbering of the keys goes on). *Set up now* is not offered while such keys exist, because a new pair would stop every key already made from working (to really start over, move the old folder away first).

The card also protects you from the classic mistake: if `LicenseKeys.cs` contains a different public key than your private key (a new copy of the program, a restored backup), it says *The program does not trust these keys yet*. **Fix program** writes the right key into it - rebuild afterwards. Keys made while it shows that warning would be refused by the program you build from it.

**Making a key (every sale).** *Make key* tab:

1. paste the customer's machine code (*Paste* takes it from the clipboard; the customer's whole e-mail may be pasted, the window finds the code in it) - the window tells at once whether it is a valid code;
2. choose *Monthly*, *Annual* or *Lifetime* (optionally the number of days; the window shows the last day before you press the button);
3. optionally type the customer's name (only for your own list);
4. press **Make key**. The key appears, is saved in the list, and **the message for the customer is copied** (computer, plan, end date, the key, and how to use it) - just paste it into e-mail or Telegram. Before it is shown the key is checked against your own public key, so a key that would not work is never handed out.

**Keys sold** tab: every key you made - customer, computer, plan, dates, and whether it still runs ("31 days left", "ended 9 days ago"). Type in the search box to find one; **Renew** fills the *Make key* tab with the same computer and customer; **Copy key** copies it again.

**Check a key** tab: a customer says a key does not work? Paste it (or the whole message): the window says whether it is valid, for which computer, which plan, when it ends, and who it was made for.

`tools\publish_keymaker.bat` makes a stand-alone copy (`publish\KeyMaker`) for another PC or a USB drive.

### The key tool (command line)

The same work is available without the window (`tools/Mizan.KeyGen`); both use the same code (`tools/Mizan.KeyTool`), so they always agree and share the same key folder and list.

```
dotnet run --project tools/Mizan.KeyGen -- setup
dotnet run --project tools/Mizan.KeyGen -- status
dotnet run --project tools/Mizan.KeyGen -- issue --machine ABCDE-FGHJG --plan annual --customer "Abebe Trading"
dotnet run --project tools/Mizan.KeyGen -- issue --machine ABCDE-FGHJG --plan monthly --days 45
dotnet run --project tools/Mizan.KeyGen -- issue --machine ABCDE-FGHJG --plan lifetime
dotnet run --project tools/Mizan.KeyGen -- verify THE-KEY
dotnet run --project tools/Mizan.KeyGen -- list
```

`setup` and `status` do what *Set up now* and the card do. Every command finds the key folder (the one used last time, else `Documents\Mizan Keys`) and `LicenseKeys.cs` (from the current folder upwards) by itself; `--keys <folder>` and `--program <path to LicenseKeys.cs>` override that. Older commands (`genpair`, `--private`, `--public`) are gone: the folder is remembered instead.

Every key you make is written to `issued_keys.csv` next to the private key (date, machine, plan, end date, serial, key, customer), so you always know what you sold.

### First thing to do before selling: make your own key pair

Keys are signed with a private key (ECDSA P-256). The program contains only the matching **public** key, so nobody can make keys from the installed program.

The program as delivered contains a **sample** public key whose private key you do not hold. **Open the key maker and press *Set up now* before you build the program you sell** - that replaces it with a pair only you have.

1. Press *Set up now* (or `keygen setup`).
2. Rebuild the program and the installer.
3. **Keep `license_private.key` secret and back it up** (*Back up keys*). Whoever has it can make keys; if you lose it you cannot make keys for programs built with the matching public key.

Keys made with an old pair do not work on programs built with a new public key. The setup refuses to overwrite an existing private key for exactly that reason.

### Prices

The offers (monthly, annual, lifetime) show *Contact for price* until you set prices. Put them in `LicenseOffers.All` (`src/Mizan.Core/Licensing/LicenseModels.cs`) and rebuild. The last value of each line is the price: replace `null` with text such as `"1,500 ETB"`. The contact details (e-mail, phone, Telegram) are in `LicenseContact` in the same file.

## How the protection works (and what it cannot do)

* Keys are signed, so they cannot be invented; they are bound to the machine code, so they cannot be shared between computers.
* The trial state (start, hours used, tickets counted, last time seen) is kept in three protected files (data folder, `C:\ProgramData`, the user's `AppData`). Each copy is checksummed with a key inside the program; if one is edited or deleted, the others restore it. If someone moves the PC clock back, the program keeps using the latest time it has seen.
* The paid features check the licence twice: the screen asks (and shows the activation window), and the service behind it refuses as well.

This is **practical protection against ordinary use, not copy protection against a determined programmer**: a person who can decompile and rebuild the program can remove the checks, and someone who deletes every state file *and* knows where they are can restart the trial. For a weighbridge sold to local businesses this is a normal compromise; the real protection is the support, updates and the signed keys.

## Existing installations

A program updated from an earlier version has no licence state yet, so its free trial starts at the first start after the update (with the limits the Agent has set, or the defaults: 72 hours or 50 completed tickets).

An earlier version also has no **Agent** account. So the first start after the update shows *"Updated - create the Agent account"* before anybody can sign in. The existing users, tickets, customers and numbering stay exactly as they are; the new Agent is added next to them and the program then signs in as usual. The screen appears only while no Agent exists, and the Agent can be created only once.

**Do the first start yourself.** Whoever creates the Agent is the person who sets the trial, creates Super-Admins and sees every licence setting. When you update a customer's computer, start the program once, create your own Agent account, and only then hand the computer back.
