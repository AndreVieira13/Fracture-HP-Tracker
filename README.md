# Fracture Encounter HP Tracker

A lightweight, dark-themed Windows desktop app built with **C# and WPF (.NET 9)** for tracking enemy HP, armor reductions, affinities, and active buffs/debuffs during tabletop RPG encounters.

---

## Features

- **Enemy Roster Management:** Add, edit, duplicate, and remove enemies during combat.
- **Category-Based Damage Reduction (%):**
  - **PR** — Physical Reduction (`0–100%`)
  - **ER** — Elemental Reduction (`0–100%`)
  - **MR** — Magic Reduction (`0–100%`)
- **Per-Type Affinities:** Configure **Resistance (`×0.5`)**, **Weakness (`×2`)**, or **Immunity (`×0`)** for each of the 13 damage types.
- **Active Buffs & Debuffs (Wired Directly into Damage Math):**
  - Track timed (rounds) or permanent **Buffs** and **Debuffs** per enemy with optional status notes.
  - **Armor Modifiers (`PR Δ%`, `ER Δ%`, `MR Δ%`):** Dynamically increase or shred enemy armor reductions (`0–100%`) with delta badges on both cards and details.
  - **Specific Damage-Type `%` Modifiers (`Type DR%`):** Apply percentage damage reduction (`+25%` → `×0.75`) or increased damage taken (`-30%` → `+30%` damage) to any individual damage type.
  - **Affinity Overrides:** Temporarily **Inflict Weakness (`×2`)**, **Grant Resistance (`×0.5`)**, **Grant Immunity (`×0`)**, **Remove Immunity**, or **Force Normal (`×1`)** on any of the 13 damage types.
  - **Round Tracker (`▶ Next Round`):** Ticks down temporary buffs and debuffs across all enemies (both buffs and debuffs skip reducing on their 1st active round and start counting down on round 2) and automatically clears expired effects.
- **One-Click Damage Calculation:** Select the damage type and enter the raw damage—the app shows a live formula breakdown (including active buff/debuff modifiers) and always rounds fractional damage **down** (floor).
- **Undo (`Ctrl+Z` & Button):** Revert damage, healing, HP resets, buff/debuff changes, round advances, edits, additions, removals, duplicates, and imports.
- **JSON Encounter Export & Import:** Save all creatures' stats, current HP, and active buffs/debuffs to JSON to resume encounters later.
- **Combat Log:** Timestamped breakdown of every hit, heal, buff/debuff, and round change during the session.

---

## Option 1: Ready-to-Use Portable App (No Installation Needed)

If you just want to run the app on Windows without installing Visual Studio or .NET:

1. Go to the **[Latest Release](https://github.com/AndreVieira13/Fracture-HP-Tracker/releases/latest)**.
2. Download **`RPGHPTracker.exe`** from the release assets.
3. Double-click `RPGHPTracker.exe` to run it on any 64-bit Windows PC.
   - *(Optional)* If Windows SmartScreen warns about an unrecognized publisher on first launch, click **More info → Run anyway**.

### How to Use the App
1. **Add Enemies:** Click **`+ Add Enemy`** in the top-right corner, enter the enemy's **Name**, **Max HP**, **PR / ER / MR (%)**, and set any **Resist**, **Weak**, or **Immune** damage types.
2. **Track Buffs & Debuffs:** Select an enemy, configure optional **PR / ER / MR Δ%**, **Damage Type + Type DR%**, or **Affinity Override** (plus duration in rounds or **Perm**), and click **`+ Add Effect`**. Click **`▶ Next Round`** to tick durations across all enemies.
3. **Deal Damage or Heal:**
   - Select an enemy on the left.
   - Click one of the **13 damage type buttons** (hover any button to see its description).
   - Type the raw damage amount and click **`Apply Damage`** (or press **`Enter`**), or click **`+ Heal`** to restore HP.
4. **Undo Mistakes:** Click **`↶ Undo`** in the top bar or press **`Ctrl+Z`**.
5. **Save / Resume Encounters:** Use **`Export JSON`** to save all enemies' stats, current HP, and active buffs/debuffs, and **`Import JSON`** to load them back later.

---

## Option 2: Build & Run from Source (Developers)

### Prerequisites
- **Windows 10/11 (64-bit)**
- **[.NET 9 or .NET 10 SDK](https://dotnet.microsoft.com/download)** (or **Visual Studio 2022 17.12+** with the *.NET desktop development* workload)

### Clone & Run
```powershell
git clone https://github.com/AndreVieira13/Fracture-HP-Tracker.git
cd Fracture-HP-Tracker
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
AfterCategory = RawDamage × (1 - EffectiveCategoryReduction% / 100)
AfterSpecific = AfterCategory × (1 - SpecificTypeDR% / 100)
Final Damage  = Floor( AfterSpecific × EffectiveAffinityMultiplier )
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
