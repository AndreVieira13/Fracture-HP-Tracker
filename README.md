# Fracture Encounter HP Tracker

A lightweight, dark-themed Windows desktop app built with **C# and WPF (.NET 9)** for tracking enemy HP, armor reductions, affinities, and active buffs/debuffs during tabletop RPG encounters.

---

## Features

- **Enemy Roster Management:** Add, edit, duplicate, and remove enemies during combat.
- **Manual HP & Shield Controls:** Set an enemy's current HP or active Shield / Temp HP directly (`Set HP` / `Shield`) with instant Undo (`Ctrl+Z`) and Combat Log entries.
- **Category-Based Damage Reduction (% — 75% Max Cap):**
  - **PR** — Physical Reduction (`0–75%`)
  - **ER** — Elemental Reduction (`0–75%`)
  - **MR** — Magic Reduction (`0–75%`)
- **Per-Type Affinities:** Configure **Resistance (`÷2`, round down)**, **Weakness (`×2`)**, or **Immunity (`×0`)** for each of the 13 damage types.
- **Active Buffs & Debuffs (Wired Directly into Damage Math):**
  - Track timed (rounds) or permanent **Buffs** and **Debuffs** per enemy with optional status notes.
  - **Armor Modifiers (`PR Δ%`, `ER Δ%`, `MR Δ%`):** Dynamically increase or shred enemy armor reductions (combined Defense Pool capped at **75%** per Fracture rules) with delta badges on both cards and details.
  - **Specific Damage-Type `%` Modifiers (`Type DR%`):** Apply percentage damage reduction (`+25%`, stacks into the 75% cap) or increased damage taken (`-30%` → `+30%` vulnerability) to any individual damage type.
  - **Affinity Overrides:** Temporarily **Inflict Weakness (`×2`)**, **Grant Resistance (`÷2`)**, **Grant Immunity (`×0`)**, **Remove Immunity**, or **Force Normal (`×1`)** on any of the 13 damage types.
  - **Round Tracker (`▶ Next Round`):** Follows Fracture's *Cast Turn Does Not Count* rule — both buffs and debuffs skip ticking on the round they are applied and start counting down on subsequent rounds, automatically clearing expired effects.
- **Fracture 6-Step Damage Calculator (Auto-Clearing One-Shot Inputs):**
  - Supports **Step 1 Raw Damage**, **Step 2 Output Debuff / Augmentation (`MOD %`, max `-75%` reduction)**, **Step 3 Defense / Save Modifiers (`Partial Block -50%`, `AOE Save -50%`, `Fail Penalty +50%`)**, **Step 4 Capped Defense Pool (`75%`) + Armor Penetration (`PEN %`)**, **Step 5 Immunity / Resistance / Weakness + Minimum 1 Damage**, **Step 6 Shield / Temp HP absorption**, and an **Unmitigated** toggle (skips Steps 2–5).
  - Live formula breakdown rounds fractions **down** at each step, and all one-shot fields clear automatically after applying damage.
- **Undo (`Ctrl+Z` & Button):** Revert damage, shields, healing, manual HP sets, HP resets, buff/debuff changes, round advances, edits, additions, removals, duplicates, and imports.
- **JSON Encounter Export & Import:** Save all creatures' stats, current HP, shields, and active buffs/debuffs to JSON to resume encounters later.
- **Combat Log:** Timestamped breakdown of every hit, heal, shield change, manual HP edit, buff/debuff, and round change during the session.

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

Damage follows the **Fracture 6-Step Damage Calculation Order** using exact `decimal` arithmetic, rounding fractions **down** (`Math.Floor`) at each step (minimum **1 damage** on non-immune hits):

```text
Step 1: Base Damage
Step 2: Attacker Output Debuffs / Augmentation (MOD %, reduction capped at -75%)
Step 3: Defense & Save Modifiers (Partial Block -50%, AOE Save -50%, Fail Penalty +50%)
Step 4: Target Defense Pool (PR/ER/MR + positive Type DR%, capped at 75%), then Armor Pen (PEN %)
Step 5: Immunity (0) | Resistance (÷2, floor) | Weakness (×2)  [min 1 dmg unless Immune]
Step 6: Subtract active Shield / Temp HP, then apply remainder to HP
```

- **Unmitigated Damage:** Skips Steps 2–5 and applies directly to Step 6 (Shields & HP).
- **Normal:** `×1` · **Resistance:** `÷2` (floor) · **Weakness:** `×2` · **Immunity:** `0` damage.

### Damage Categories

| Category | Reduction Stat | Damage Types |
| :--- | :---: | :--- |
| **Physical** | `PR` | Bludgeoning, Piercing, Slashing |
| **Elemental** | `ER` | Acid, Cold, Fire, Lightning, Thunder |
| **Magical** | `MR` | Force, Necrotic, Poison, Psychic, Radiant |

---

## License

This project is open source under the [MIT License](LICENSE).
