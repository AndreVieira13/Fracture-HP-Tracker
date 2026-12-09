# TTRPG Encounter HP Tracker

A lightweight, dark-themed Windows desktop app built with **C# and WPF (.NET 9)** for tracking enemy HP during tabletop RPG encounters. Enter incoming damage, pick the damage type, and the app automatically calculates percentage reductions, resistances, weaknesses, and immunities.

---

## Features

- **Enemy Roster Management:** Add, edit, duplicate, and remove enemies during combat.
- **Category-Based Damage Reduction (%):**
  - **PR** — Physical Reduction (`0–100%`)
  - **ER** — Elemental Reduction (`0–100%`)
  - **MR** — Magic Reduction (`0–100%`)
- **Per-Type Affinities:** Configure **Resistance (`×0.5`)**, **Weakness (`×2`)**, or **Immunity (`×0`)** for each of the 13 damage types.
- **One-Click Damage Calculation:** Select the damage type and enter the raw damage—the app shows a live formula preview and always rounds fractional damage **down** (floor).
- **Undo (`Ctrl+Z` & Button):** Revert damage, healing, HP resets, edits, additions, removals, duplicates, and imports.
- **JSON Encounter Export & Import:** Save all creatures' stats and current HP to JSON (without logs) to resume encounters later.
- **Combat Log:** Timestamped breakdown of every hit and heal during the session.

---

## Option 1: Ready-to-Use Portable App (No Installation Needed)

If you just want to run the app on Windows without installing Visual Studio or .NET:

1. Go to the **[Latest Release](https://github.com/AndreVieira13/TTRPG-HP-Tracker/releases/latest)**.
2. Download **`RPGHPTracker.exe`** from the release assets.
3. Double-click `RPGHPTracker.exe` to run it on any 64-bit Windows PC.
   - *(Optional)* If Windows SmartScreen warns about an unrecognized publisher on first launch, click **More info → Run anyway**.

### How to Use the App
1. **Add Enemies:** Click **`+ Add Enemy`** in the top-right corner, enter the enemy's **Name**, **Max HP**, **PR / ER / MR (%)**, and set any **Resist**, **Weak**, or **Immune** damage types.
2. **Deal Damage or Heal:**
   - Select an enemy on the left.
   - Click one of the **13 damage type buttons** (hover any button to see its description).
   - Type the raw damage amount and click **`Apply Damage`** (or press **`Enter`**), or click **`+ Heal`** to restore HP.
   - The input box clears automatically after each hit/heal.
3. **Undo Mistakes:** Click **`↶ Undo`** in the top bar or press **`Ctrl+Z`**.
4. **Save / Resume Encounters:** Use **`Export JSON`** to save all enemies' stats and current HP, and **`Import JSON`** to load them back later.

---

## Option 2: Build & Run from Source (Developers)

### Prerequisites
- **Windows 10/11 (64-bit)**
- **[.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)** (or **Visual Studio 2022 17.12+** with the *.NET desktop development* workload)

### Clone & Run
```powershell
git clone https://github.com/AndreVieira13/TTRPG-HP-Tracker.git
cd TTRPG-HP-Tracker
dotnet run --project RPGHPTracker
```

Or open **`RPGHPTracker.sln`** in Visual Studio and press **`F5`**.

### Build the Standalone Portable `.exe`
To generate a single-file, self-contained Windows executable (no .NET installation required on the target PC):

```powershell
dotnet publish RPGHPTracker\RPGHPTracker.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  -o publish\RPGHPTracker-Portable
```

The standalone executable will be output to `publish\RPGHPTracker-Portable\RPGHPTracker.exe`.

---

## Damage Calculation & Types

Damage is computed using exact `decimal` arithmetic and always rounded **down** (`Math.Floor`):

```text
Final Damage = Floor( RawDamage × (1 - CategoryReduction% / 100) × AffinityMultiplier )
```

- **Normal:** `×1.0`
- **Resistance:** `×0.5`
- **Weakness:** `×2.0`
- **Immunity:** `×0.0` (always `0` damage)

### Damage Categories

| Category | Reduction Stat | Damage Types |
| :--- | :---: | :--- |
| **Physical** | `PR` | Bludgeoning, Piercing, Slashing |
| **Elemental** | `ER` | Acid, Cold, Fire, Lightning, Thunder |
| **Magical** | `MR` | Force, Necrotic, Poison, Psychic, Radiant |

---

## License

This project is open source under the [MIT License](LICENSE).
