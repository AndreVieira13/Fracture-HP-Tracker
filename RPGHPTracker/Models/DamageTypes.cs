using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGHPTracker.Models;

public enum DamageCategory
{
    Physical,
    Elemental,
    Magical
}

public enum DamageType
{
    // Physical
    Bludgeoning,
    Piercing,
    Slashing,

    // Elemental
    Acid,
    Cold,
    Fire,
    Lightning,
    Thunder,

    // Magical
    Force,
    Necrotic,
    Poison,
    Psychic,
    Radiant
}

public enum DamageAffinity
{
    Normal,
    Resistance,
    Weakness,
    Immunity
}

public sealed record DamageTypeInfo(
    DamageType Type,
    string Name,
    DamageCategory Category,
    string Description,
    string AccentHex)
{
    public string CategoryShortLabel => Category switch
    {
        DamageCategory.Physical => "PR",
        DamageCategory.Elemental => "ER",
        DamageCategory.Magical => "MR",
        _ => ""
    };

    public string CategoryDisplayName => Category switch
    {
        DamageCategory.Physical => "Physical",
        DamageCategory.Elemental => "Elemental",
        DamageCategory.Magical => "Magical",
        _ => Category.ToString()
    };

    public override string ToString() => Name;
}

public static class DamageCatalog
{
    public static IReadOnlyList<DamageTypeInfo> All { get; } =
    [
        // Physical Damage Types
        new(
            DamageType.Bludgeoning,
            "Bludgeoning",
            DamageCategory.Physical,
            "Crushing force from heavy impacts, falls, or blunt weapons like clubs and hammers.",
            "#D97706"),
        new(
            DamageType.Piercing,
            "Piercing",
            DamageCategory.Physical,
            "Puncturing or impaling from arrows, bites, or spears.",
            "#EA580C"),
        new(
            DamageType.Slashing,
            "Slashing",
            DamageCategory.Physical,
            "Cutting and shearing from claws, swords, or axes.",
            "#DC2626"),

        // Elemental Damage Types
        new(
            DamageType.Acid,
            "Acid",
            DamageCategory.Elemental,
            "Corrosive liquids that dissolve flesh and material, like black dragon breath.",
            "#84CC16"),
        new(
            DamageType.Cold,
            "Cold",
            DamageCategory.Elemental,
            "Freezing temperatures and ice, such as an ice storm or cone of cold.",
            "#38BDF8"),
        new(
            DamageType.Fire,
            "Fire",
            DamageCategory.Elemental,
            "Heat and flames from spells like Fireball or torches.",
            "#F97316"),
        new(
            DamageType.Lightning,
            "Lightning",
            DamageCategory.Elemental,
            "Electrical shocks from Lightning Bolt or natural storms.",
            "#3B82F6"),
        new(
            DamageType.Thunder,
            "Thunder",
            DamageCategory.Elemental,
            "Concussive sound waves and sonic vibrations from spells like Shatter.",
            "#6366F1"),

        // Magical Damage Types
        new(
            DamageType.Force,
            "Force",
            DamageCategory.Magical,
            "Pure, concentrated magical energy from spells like Magic Missile.",
            "#A855F7"),
        new(
            DamageType.Necrotic,
            "Necrotic",
            DamageCategory.Magical,
            "Withering energy linked to undeath, decay, and negative emotion.",
            "#10B981"),
        new(
            DamageType.Poison,
            "Poison",
            DamageCategory.Magical,
            "Toxic substances injected or ingested, such as snake venom or a green dragon's breath.",
            "#22C55E"),
        new(
            DamageType.Psychic,
            "Psychic",
            DamageCategory.Magical,
            "Mental or psionic disruption targeting a creature's mind.",
            "#EC4899"),
        new(
            DamageType.Radiant,
            "Radiant",
            DamageCategory.Magical,
            "Divine or holy light that sears flesh and spirit, such as Divine Smite.",
            "#FACC15")
    ];

    private static readonly Dictionary<DamageType, DamageTypeInfo> ByType =
        All.ToDictionary(d => d.Type);

    public static DamageTypeInfo GetInfo(DamageType type) => ByType[type];

    public static IReadOnlyList<DamageTypeInfo> GetByCategory(DamageCategory category) =>
        All.Where(d => d.Category == category).ToList();
}
