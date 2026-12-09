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
        var reductionPercent = Math.Clamp(enemy.GetReductionFor(info.Category), 0, 100);
        var affinity = enemy.GetAffinityFor(damageType);

        var multiplier = affinity switch
        {
            DamageAffinity.Immunity => ImmunityMultiplier,
            DamageAffinity.Resistance => ResistanceMultiplier,
            DamageAffinity.Weakness => WeaknessMultiplier,
            _ => 1.0m
        };

        var reductionDecimal = (decimal)reductionPercent;
        var afterReduction = sanitizedRaw * (1.0m - reductionDecimal / 100.0m);
        var exactDamage = afterReduction * multiplier;
        var finalDamage = Math.Max(0, (int)Math.Floor(exactDamage));

        var steps = new List<string> { $"{sanitizedRaw} {info.Name}" };

        if (affinity == DamageAffinity.Immunity)
        {
            steps.Add("Immune ×0");
        }
        else
        {
            if (reductionPercent > 0)
            {
                steps.Add($"-{reductionPercent:0.#}% {info.CategoryShortLabel} ({afterReduction:0.##})");
            }
            else
            {
                steps.Add($"0% {info.CategoryShortLabel}");
            }

            if (affinity == DamageAffinity.Resistance)
            {
                steps.Add("Resistant ×0.5");
            }
            else if (affinity == DamageAffinity.Weakness)
            {
                steps.Add("Weak ×2");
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
