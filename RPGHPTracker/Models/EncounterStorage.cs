using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RPGHPTracker.Models;

public sealed class EncounterExportDto
{
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<EnemyExportDto> Enemies { get; set; } = [];
}

public sealed class EnemyExportDto
{
    public string Name { get; set; } = string.Empty;
    public int MaxHp { get; set; }
    public int CurrentHp { get; set; }
    public int ShieldHp { get; set; }
    public double PhysicalReduction { get; set; }
    public double ElementalReduction { get; set; }
    public double MagicReduction { get; set; }
    public Dictionary<string, string> Affinities { get; set; } = new();
    public List<EnemyEffectDto>? ActiveEffects { get; set; }
}

public sealed class EnemyEffectDto
{
    public string Name { get; set; } = string.Empty;
    public bool IsDebuff { get; set; } = true;
    public int RoundsRemaining { get; set; } = 2;
    public bool IsPermanent { get; set; }
    public bool SkipNextTick { get; set; }
    public double PhysicalReductionDelta { get; set; }
    public double ElementalReductionDelta { get; set; }
    public double MagicReductionDelta { get; set; }
    public string? TargetDamageType { get; set; }
    public string AffinityEffect { get; set; } = nameof(AffinityEffectKind.None);
    public double SpecificDamageReductionDelta { get; set; }
    public string Notes { get; set; } = string.Empty;
}

public static class EncounterStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static void ExportToFile(string filePath, IEnumerable<Enemy> enemies)
    {
        var dto = new EncounterExportDto
        {
            ExportedAtUtc = DateTime.UtcNow,
            Enemies = enemies.Select(e => new EnemyExportDto
            {
                Name = e.Name,
                MaxHp = e.MaxHp,
                CurrentHp = e.CurrentHp,
                ShieldHp = e.ShieldHp,
                PhysicalReduction = e.PhysicalReduction,
                ElementalReduction = e.ElementalReduction,
                MagicReduction = e.MagicReduction,
                Affinities = e.Affinities
                    .Where(kv => kv.Value != DamageAffinity.Normal)
                    .OrderBy(kv => kv.Key)
                    .ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.ToString()),
                ActiveEffects = e.ActiveEffects.Count > 0
                    ? e.ActiveEffects.Select(ef => new EnemyEffectDto
                    {
                        Name = ef.Name,
                        IsDebuff = ef.IsDebuff,
                        RoundsRemaining = ef.RoundsRemaining,
                        IsPermanent = ef.IsPermanent,
                        SkipNextTick = ef.SkipNextTick,
                        PhysicalReductionDelta = ef.PhysicalReductionDelta,
                        ElementalReductionDelta = ef.ElementalReductionDelta,
                        MagicReductionDelta = ef.MagicReductionDelta,
                        TargetDamageType = ef.TargetDamageType?.ToString(),
                        AffinityEffect = ef.AffinityEffect.ToString(),
                        SpecificDamageReductionDelta = ef.SpecificDamageReductionDelta,
                        Notes = ef.Notes
                    }).ToList()
                    : null
            }).ToList()
        };

        var json = JsonSerializer.Serialize(dto, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public static List<Enemy> ImportFromFile(string filePath)
    {
        var json = File.ReadAllText(filePath);
        var dto = JsonSerializer.Deserialize<EncounterExportDto>(json, JsonOptions)
                  ?? throw new InvalidDataException("The JSON file does not contain valid encounter data.");

        var result = new List<Enemy>();
        foreach (var item in dto.Enemies ?? [])
        {
            var enemy = new Enemy
            {
                Name = string.IsNullOrWhiteSpace(item.Name) ? "Unnamed Enemy" : item.Name.Trim(),
                MaxHp = Math.Max(1, item.MaxHp),
                ShieldHp = Math.Max(0, item.ShieldHp),
                PhysicalReduction = Math.Clamp(item.PhysicalReduction, 0, Enemy.MaxDamageReductionPercent),
                ElementalReduction = Math.Clamp(item.ElementalReduction, 0, Enemy.MaxDamageReductionPercent),
                MagicReduction = Math.Clamp(item.MagicReduction, 0, Enemy.MaxDamageReductionPercent)
            };
            enemy.CurrentHp = Math.Clamp(item.CurrentHp, 0, enemy.MaxHp);

            if (item.Affinities is not null)
            {
                var parsed = new List<KeyValuePair<DamageType, DamageAffinity>>();
                foreach (var (typeName, affinityName) in item.Affinities)
                {
                    if (Enum.TryParse<DamageType>(typeName, ignoreCase: true, out var dmgType) &&
                        Enum.TryParse<DamageAffinity>(affinityName, ignoreCase: true, out var affinity))
                    {
                        parsed.Add(new KeyValuePair<DamageType, DamageAffinity>(dmgType, affinity));
                    }
                }
                enemy.ReplaceAffinities(parsed);
            }

            if (item.ActiveEffects is { Count: > 0 })
            {
                var effects = new List<EnemyEffect>();
                foreach (var ef in item.ActiveEffects)
                {
                    effects.Add(new EnemyEffect
                    {
                        Name = string.IsNullOrWhiteSpace(ef.Name) ? (ef.IsDebuff ? "Debuff" : "Buff") : ef.Name.Trim(),
                        IsDebuff = ef.IsDebuff,
                        RoundsRemaining = Math.Max(0, ef.RoundsRemaining),
                        IsPermanent = ef.IsPermanent,
                        SkipNextTick = ef.SkipNextTick,
                        PhysicalReductionDelta = Math.Clamp(ef.PhysicalReductionDelta, -100, 100),
                        ElementalReductionDelta = Math.Clamp(ef.ElementalReductionDelta, -100, 100),
                        MagicReductionDelta = Math.Clamp(ef.MagicReductionDelta, -100, 100),
                        TargetDamageType = Enum.TryParse<DamageType>(ef.TargetDamageType, true, out var tdt) ? tdt : null,
                        AffinityEffect = Enum.TryParse<AffinityEffectKind>(ef.AffinityEffect, true, out var aek) ? aek : AffinityEffectKind.None,
                        SpecificDamageReductionDelta = Math.Clamp(ef.SpecificDamageReductionDelta, -500, 100),
                        Notes = ef.Notes ?? string.Empty
                    });
                }
                enemy.ReplaceEffects(effects);
            }

            result.Add(enemy);
        }

        return result;
    }
}
