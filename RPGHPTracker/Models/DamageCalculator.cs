using System;
using System.Collections.Generic;

namespace RPGHPTracker.Models;

public enum DefenseSaveModifier
{
    None,
    PartialBlockMinus50,
    AoeSaveMinus50,
    DefenseFailPlus50
}

public sealed record DamageCalculationResult(
    int RawDamage,
    DamageTypeInfo DamageInfo,
    double CategoryReductionPercent,
    DamageAffinity Affinity,
    double AffinityMultiplier,
    double ExactDamage,
    int FinalDamage,
    string Breakdown,
    double GeneralModifierPercent = 0,
    DefenseSaveModifier DefenseModifier = DefenseSaveModifier.None,
    double ArmorPenetrationPercent = 0,
    bool IsUnmitigated = false,
    int ShieldAbsorbed = 0,
    int HpDamage = 0);

public static class DamageCalculator
{
    public const decimal ResistanceMultiplier = 0.5m;
    public const decimal WeaknessMultiplier = 2.0m;
    public const decimal ImmunityMultiplier = 0.0m;
    public const double MaxOutputReductionPercent = 75.0;
    public const double MaxDefenseReductionPercent = Enemy.MaxDamageReductionPercent;

    public static DamageCalculationResult Calculate(
        Enemy enemy,
        int rawDamage,
        DamageType damageType,
        double generalModifierPercent = 0,
        DefenseSaveModifier defenseModifier = DefenseSaveModifier.None,
        double armorPenetrationPercent = 0,
        bool isUnmitigated = false)
    {
        ArgumentNullException.ThrowIfNull(enemy);

        var info = DamageCatalog.GetInfo(damageType);
        var sanitizedRaw = Math.Max(0, rawDamage);
        var steps = new List<string> { $"{sanitizedRaw} {info.Name}" };

        if (sanitizedRaw == 0)
        {
            steps.Add("= 0 dmg");
            return new DamageCalculationResult(
                0,
                info,
                0,
                enemy.GetEffectiveAffinityFor(damageType),
                1.0,
                0,
                0,
                string.Join(" → ", steps),
                0,
                defenseModifier,
                0,
                isUnmitigated,
                0,
                0);
        }

        // Unmitigated Damage: skips Steps 2 through 5 and applies directly to Step 6 (Shields & HP)
        if (isUnmitigated)
        {
            steps.Add("Unmitigated (skips Steps 2–5)");
            var unmitShield = Math.Min(enemy.ShieldHp, sanitizedRaw);
            var unmitHp = sanitizedRaw - unmitShield;
            if (unmitShield > 0)
            {
                steps.Add($"Shield -{unmitShield}");
                steps.Add($"= {sanitizedRaw} dmg ({unmitHp} HP)");
            }
            else
            {
                steps.Add($"= {sanitizedRaw} dmg");
            }

            return new DamageCalculationResult(
                sanitizedRaw,
                info,
                0,
                DamageAffinity.Normal,
                1.0,
                sanitizedRaw,
                sanitizedRaw,
                string.Join(" → ", steps),
                0,
                DefenseSaveModifier.None,
                0,
                true,
                unmitShield,
                unmitHp);
        }

        var baseAffinity = enemy.GetAffinityFor(damageType);
        var affinity = enemy.GetEffectiveAffinityFor(damageType);
        var affinityOverridden = affinity != baseAffinity;

        // Step 5 Immunity check (damage becomes 0, exempt from minimum 1 damage rule)
        if (affinity == DamageAffinity.Immunity)
        {
            steps.Add(affinityOverridden ? "Immune ×0 [effect]" : "Immune ×0");
            steps.Add("= 0 dmg");
            return new DamageCalculationResult(
                sanitizedRaw,
                info,
                enemy.GetEffectiveReductionFor(info.Category),
                affinity,
                (double)ImmunityMultiplier,
                0,
                0,
                string.Join(" → ", steps),
                Math.Clamp(generalModifierPercent, -MaxOutputReductionPercent, 1000),
                defenseModifier,
                Math.Clamp(armorPenetrationPercent, 0, 100),
                false,
                0,
                0);
        }

        // Step 1: Base Damage & Modifiers
        decimal working = sanitizedRaw;

        // Step 2: Attacker Output Debuffs (reduction capped at -75%) / Augmentation %
        var outputCapped = generalModifierPercent < -MaxOutputReductionPercent;
        var clampedGeneralMod = Math.Clamp(generalModifierPercent, -MaxOutputReductionPercent, 1000);
        if (clampedGeneralMod != 0)
        {
            working = Math.Floor(working * (1.0m + (decimal)clampedGeneralMod / 100.0m));
            var modPrefix = clampedGeneralMod > 0 ? $"+{clampedGeneralMod:0.#}%" : $"{clampedGeneralMod:0.#}%";
            var capTag = outputCapped ? " [cap -75%]" : string.Empty;
            steps.Add($"{modPrefix} out{capTag} ({working:0})");
        }

        // Step 3: Defense & Save Modifiers (round fractions down)
        switch (defenseModifier)
        {
            case DefenseSaveModifier.PartialBlockMinus50:
                working = Math.Floor(working * 0.5m);
                steps.Add($"Partial Block -50% ({working:0})");
                break;
            case DefenseSaveModifier.AoeSaveMinus50:
                working = Math.Floor(working * 0.5m);
                steps.Add($"AOE Save -50% ({working:0})");
                break;
            case DefenseSaveModifier.DefenseFailPlus50:
                working = Math.Floor(working * 1.5m);
                steps.Add($"Defense Fail +50% ({working:0})");
                break;
        }

        // Step 4: Target Damage Reduction (PR/ER/MR + positive specific-type DR, capped at 75%), then Armor Penetration
        var baseReduction = Math.Clamp(enemy.GetReductionFor(info.Category), 0, MaxDefenseReductionPercent);
        var bonusReduction = enemy.GetReductionBonusFor(info.Category);
        var specificDelta = enemy.GetSpecificDamageReductionFor(damageType);
        var specificReduction = specificDelta > 0 ? specificDelta : 0;
        var specificVulnerability = specificDelta < 0 ? Math.Abs(specificDelta) : 0;

        var rawDefensePool = baseReduction + bonusReduction + specificReduction;
        var defenseCapped = rawDefensePool > MaxDefenseReductionPercent;
        var cappedReduction = Math.Clamp(rawDefensePool, 0, MaxDefenseReductionPercent);

        var clampedPen = Math.Clamp(armorPenetrationPercent, 0, 100);
        var finalReduction = clampedPen > 0
            ? cappedReduction * (1.0 - clampedPen / 100.0)
            : cappedReduction;

        working = Math.Floor(working * (1.0m - (decimal)finalReduction / 100.0m));

        var drDetails = new List<string>();
        if (bonusReduction != 0)
            drDetails.Add($"base {baseReduction:0.#}% {(bonusReduction > 0 ? "+" : "")}{bonusReduction:0.#}%");
        if (specificReduction > 0)
            drDetails.Add($"+{specificReduction:0.#}% {info.Name}");
        if (defenseCapped)
            drDetails.Add($"cap {MaxDefenseReductionPercent:0.#}%");
        if (clampedPen > 0 && cappedReduction > 0)
            drDetails.Add($"pen {clampedPen:0.#}%");

        var drTag = drDetails.Count > 0 ? $" [{string.Join(", ", drDetails)}]" : string.Empty;
        if (finalReduction > 0)
        {
            steps.Add($"-{finalReduction:0.##}% {info.CategoryShortLabel}{drTag} ({working:0})");
        }
        else
        {
            steps.Add($"0% {info.CategoryShortLabel}{drTag}");
        }

        // Specific damage-type vulnerability debuff (+X% damage taken)
        if (specificVulnerability > 0)
        {
            working = Math.Floor(working * (1.0m + (decimal)specificVulnerability / 100.0m));
            steps.Add($"+{specificVulnerability:0.#}% {info.Name} vuln ({working:0})");
        }

        // Step 5: Resistance (÷2 round down) or Weakness (×2)
        var multiplier = affinity switch
        {
            DamageAffinity.Resistance => ResistanceMultiplier,
            DamageAffinity.Weakness => WeaknessMultiplier,
            _ => 1.0m
        };

        if (affinity == DamageAffinity.Resistance)
        {
            working = Math.Floor(working / 2.0m);
            steps.Add(affinityOverridden ? $"Resist ÷2 [effect] ({working:0})" : $"Resist ÷2 ({working:0})");
        }
        else if (affinity == DamageAffinity.Weakness)
        {
            working *= 2.0m;
            steps.Add(affinityOverridden ? $"Weak ×2 [effect] ({working:0})" : $"Weak ×2 ({working:0})");
        }
        else if (affinityOverridden)
        {
            steps.Add("Normal ×1 [effect]");
        }

        // Minimum 1 damage rule (unless negated by Dodge, Block, or Immunity)
        var appliedMinOne = working < 1m;
        var finalDamage = Math.Max(1, (int)working);
        if (appliedMinOne)
        {
            steps.Add("min 1 dmg");
        }

        // Step 6: Shields & HP Application
        var shieldAbsorbed = Math.Min(enemy.ShieldHp, finalDamage);
        var hpDamage = finalDamage - shieldAbsorbed;

        if (shieldAbsorbed > 0)
        {
            steps.Add($"Shield -{shieldAbsorbed}");
            steps.Add($"= {finalDamage} dmg ({hpDamage} HP)");
        }
        else
        {
            steps.Add($"= {finalDamage} dmg");
        }

        return new DamageCalculationResult(
            sanitizedRaw,
            info,
            finalReduction,
            affinity,
            (double)multiplier,
            (double)working,
            finalDamage,
            string.Join(" → ", steps),
            clampedGeneralMod,
            defenseModifier,
            clampedPen,
            false,
            shieldAbsorbed,
            hpDamage);
    }
}
