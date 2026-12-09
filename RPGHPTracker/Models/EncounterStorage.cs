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
    public double PhysicalReduction { get; set; }
    public double ElementalReduction { get; set; }
    public double MagicReduction { get; set; }
    public Dictionary<string, string> Affinities { get; set; } = new();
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
                PhysicalReduction = e.PhysicalReduction,
                ElementalReduction = e.ElementalReduction,
                MagicReduction = e.MagicReduction,
                Affinities = e.Affinities
                    .Where(kv => kv.Value != DamageAffinity.Normal)
                    .OrderBy(kv => kv.Key)
                    .ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.ToString())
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
                PhysicalReduction = Math.Clamp(item.PhysicalReduction, 0, 100),
                ElementalReduction = Math.Clamp(item.ElementalReduction, 0, 100),
                MagicReduction = Math.Clamp(item.MagicReduction, 0, 100)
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

            result.Add(enemy);
        }

        return result;
    }
}
