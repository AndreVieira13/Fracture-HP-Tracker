using System;
using System.Collections.Generic;

namespace RPGHPTracker.Models;

public sealed record DamageCalculationResult(
    int RawDamage,
    DamageTypeInfo DamageInfo,
    double CategoryReductionPercent,
    DamageAffinity Affinity,
    double AffinityMultiplier,
    double ExactDamage,
    int FinalDamage,
    string Breakdown);

public static class DamageCalculator
{
    public const decimal ResistanceMultiplier = 0.5m;
    public const decimal WeaknessMultiplier = 2.0m;
    public const decimal ImmunityMultiplier = 0.0m;

    public static DamageCalculationResult Calculate(Enemy enemy, int rawDamage, DamageType damageType)
    {
        ArgumentNullException.ThrowIfNull(enemy);

        var info = DamageCatalog.GetInfo(damageType);
        var sanitizedRaw = Math.Max(0, rawDamage);
        var baseReduction = Math.Clamp(enemy.GetReductionFor(info.Category), 0, 100);
        var bonusReduction = enemy.GetReductionBonusFor(info.Category);
        var reductionPercent = Math.Clamp(enemy.GetEffectiveReductionFor(info.Category), 0, 100);

        var baseAffinity = enemy.GetAffinityFor(damageType);
        var affinity = enemy.GetEffectiveAffinityFor(damageType);
        var affinityOverridden = affinity != baseAffinity;

        var multiplier = affinity switch
        {
            DamageAffinity.Immunity => ImmunityMultiplier,
            DamageAffinity.Resistance => ResistanceMultiplier,
            DamageAffinity.Weakness => WeaknessMultiplier,
            _ => 1.0m
        };

        var reductionDecimal = (decimal)reductionPercent;
        var afterReduction = sanitizedRaw * (1.0m - reductionDecimal / 100.0m);

        var specificDelta = enemy.GetSpecificDamageReductionFor(damageType);
        var afterSpecific = specificDelta != 0
            ? afterReduction * (1.0m - (decimal)specificDelta / 100.0m)
            : afterReduction;

        var exactDamage = afterSpecific * multiplier;
        var finalDamage = Math.Max(0, (int)Math.Floor(exactDamage));

        var steps = new List<string> { $"{sanitizedRaw} {info.Name}" };

        if (affinity == DamageAffinity.Immunity)
        {
            steps.Add(affinityOverridden ? "Immune ×0 [effect]" : "Immune ×0");
        }
        else
        {
            var modTag = bonusReduction != 0
                ? $" [base {baseReduction:0.#}% {(bonusReduction > 0 ? "+" : "")}{bonusReduction:0.#}%]"
                : string.Empty;

            if (reductionPercent > 0)
            {
                steps.Add($"-{reductionPercent:0.#}% {info.CategoryShortLabel}{modTag} ({afterReduction:0.##})");
            }
            else
            {
                steps.Add($"0% {info.CategoryShortLabel}{modTag}");
            }

            if (specificDelta > 0)
            {
                steps.Add($"-{specificDelta:0.#}% {info.Name} ({afterSpecific:0.##})");
            }
            else if (specificDelta < 0)
            {
                steps.Add($"+{Math.Abs(specificDelta):0.#}% {info.Name} dmg ({afterSpecific:0.##})");
            }

            if (affinity == DamageAffinity.Resistance)
            {
                steps.Add(affinityOverridden ? "Resistant ×0.5 [effect]" : "Resistant ×0.5");
            }
            else if (affinity == DamageAffinity.Weakness)
            {
                steps.Add(affinityOverridden ? "Weak ×2 [effect]" : "Weak ×2");
            }
            else if (affinityOverridden)
            {
                steps.Add("Normal ×1 [effect]");
            }
        }

        steps.Add($"= {finalDamage} dmg");
        var breakdown = string.Join(" → ", steps);

        return new DamageCalculationResult(
            sanitizedRaw,
            info,
            reductionPercent,
            affinity,
            (double)multiplier,
            (double)exactDamage,
            finalDamage,
            breakdown);
    }
}
