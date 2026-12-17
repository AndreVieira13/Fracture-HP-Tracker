using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace RPGHPTracker.Models;

public class Enemy : INotifyPropertyChanged
{
    public const double MaxDamageReductionPercent = 75.0;

    private string _name = string.Empty;
    private int _maxHp = 1;
    private int _currentHp = 1;
    private int _shieldHp;
    private double _physicalReduction;
    private double _elementalReduction;
    private double _magicReduction;
    private readonly Dictionary<DamageType, DamageAffinity> _affinities = new();

    public Enemy()
    {
        ActiveEffects.CollectionChanged += OnEffectsCollectionChanged;
    }

    public Guid Id { get; } = Guid.NewGuid();
    public ObservableCollection<EnemyEffect> ActiveEffects { get; } = [];

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public int MaxHp
    {
        get => _maxHp;
        set
        {
            var clamped = Math.Max(1, value);
            if (SetField(ref _maxHp, clamped))
            {
                if (_currentHp > clamped)
                {
                    CurrentHp = clamped;
                }
                OnPropertyChanged(nameof(HpPercent));
                OnPropertyChanged(nameof(HpDisplay));
            }
        }
    }

    public int CurrentHp
    {
        get => _currentHp;
        set
        {
            var clamped = Math.Clamp(value, 0, MaxHp);
            if (SetField(ref _currentHp, clamped))
            {
                OnPropertyChanged(nameof(HpPercent));
                OnPropertyChanged(nameof(HpDisplay));
                OnPropertyChanged(nameof(IsDefeated));
            }
        }
    }

    public int ShieldHp
    {
        get => _shieldHp;
        set
        {
            var clamped = Math.Max(0, value);
            if (SetField(ref _shieldHp, clamped))
            {
                OnPropertyChanged(nameof(HasShield));
                OnPropertyChanged(nameof(ShieldDisplay));
            }
        }
    }

    public bool HasShield => ShieldHp > 0;
    public string ShieldDisplay => $"+{ShieldHp} Shield";

    // Base Armor Reductions (Fracture cap: 75% max)
    public double PhysicalReduction
    {
        get => _physicalReduction;
        set
        {
            if (SetField(ref _physicalReduction, Math.Clamp(value, 0, MaxDamageReductionPercent)))
            {
                NotifyReductionsChanged();
            }
        }
    }

    public double ElementalReduction
    {
        get => _elementalReduction;
        set
        {
            if (SetField(ref _elementalReduction, Math.Clamp(value, 0, MaxDamageReductionPercent)))
            {
                NotifyReductionsChanged();
            }
        }
    }

    public double MagicReduction
    {
        get => _magicReduction;
        set
        {
            if (SetField(ref _magicReduction, Math.Clamp(value, 0, MaxDamageReductionPercent)))
            {
                NotifyReductionsChanged();
            }
        }
    }

    // Effective Armor Reductions (Base + Active Buffs/Debuffs, capped at 75% per Fracture rules)
    public double PhysicalReductionBonus => ActiveEffects.Sum(e => e.PhysicalReductionDelta);
    public double ElementalReductionBonus => ActiveEffects.Sum(e => e.ElementalReductionDelta);
    public double MagicReductionBonus => ActiveEffects.Sum(e => e.MagicReductionDelta);

    public double EffectivePhysicalReduction => Math.Clamp(PhysicalReduction + PhysicalReductionBonus, 0, MaxDamageReductionPercent);
    public double EffectiveElementalReduction => Math.Clamp(ElementalReduction + ElementalReductionBonus, 0, MaxDamageReductionPercent);
    public double EffectiveMagicReduction => Math.Clamp(MagicReduction + MagicReductionBonus, 0, MaxDamageReductionPercent);

    public string PhysicalDeltaText => FormatDelta(PhysicalReductionBonus);
    public string ElementalDeltaText => FormatDelta(ElementalReductionBonus);
    public string MagicDeltaText => FormatDelta(MagicReductionBonus);

    public bool HasPhysicalDelta => PhysicalReductionBonus != 0;
    public bool HasElementalDelta => ElementalReductionBonus != 0;
    public bool HasMagicDelta => MagicReductionBonus != 0;

    public double HpPercent => MaxHp > 0 ? (double)CurrentHp / MaxHp * 100.0 : 0.0;
    public string HpDisplay => $"{CurrentHp} / {MaxHp} HP";
    public bool IsDefeated => CurrentHp <= 0;

    // Active Effects Summaries
    public bool HasActiveEffects => ActiveEffects.Count > 0;
    public int ActiveBuffCount => ActiveEffects.Count(e => !e.IsDebuff);
    public int ActiveDebuffCount => ActiveEffects.Count(e => e.IsDebuff);
    public string ActiveEffectsSummary => HasActiveEffects
        ? string.Join(" · ", ActiveEffects.Select(e => $"{e.Name} ({e.DurationDisplay})"))
        : "None";

    // Effective Affinities (Base + Active Buff/Debuff Overrides)
    public IReadOnlyList<DamageTypeInfo> ResistantTypes =>
        DamageCatalog.All.Where(d => GetEffectiveAffinityFor(d.Type) == DamageAffinity.Resistance).ToList();

    public IReadOnlyList<DamageTypeInfo> WeakTypes =>
        DamageCatalog.All.Where(d => GetEffectiveAffinityFor(d.Type) == DamageAffinity.Weakness).ToList();

    public IReadOnlyList<DamageTypeInfo> ImmuneTypes =>
        DamageCatalog.All.Where(d => GetEffectiveAffinityFor(d.Type) == DamageAffinity.Immunity).ToList();

    public bool HasResistances => ResistantTypes.Count > 0;
    public bool HasWeaknesses => WeakTypes.Count > 0;
    public bool HasImmunities => ImmuneTypes.Count > 0;

    public string ResistancesSummary =>
        HasResistances
            ? string.Join(", ", ResistantTypes.Select(FormatEffectiveAffinityName))
            : "None";

    public string WeaknessesSummary =>
        HasWeaknesses
            ? string.Join(", ", WeakTypes.Select(FormatEffectiveAffinityName))
            : "None";

    public string ImmunitiesSummary =>
        HasImmunities
            ? string.Join(", ", ImmuneTypes.Select(FormatEffectiveAffinityName))
            : "None";

    public IReadOnlyDictionary<DamageType, DamageAffinity> Affinities => _affinities;

    public double GetReductionFor(DamageCategory category) => category switch
    {
        DamageCategory.Physical => PhysicalReduction,
        DamageCategory.Elemental => ElementalReduction,
        DamageCategory.Magical => MagicReduction,
        _ => 0
    };

    public double GetReductionBonusFor(DamageCategory category) => category switch
    {
        DamageCategory.Physical => PhysicalReductionBonus,
        DamageCategory.Elemental => ElementalReductionBonus,
        DamageCategory.Magical => MagicReductionBonus,
        _ => 0
    };

    public double GetEffectiveReductionFor(DamageCategory category) => category switch
    {
        DamageCategory.Physical => EffectivePhysicalReduction,
        DamageCategory.Elemental => EffectiveElementalReduction,
        DamageCategory.Magical => EffectiveMagicReduction,
        _ => 0
    };

    /// <summary>
    /// Net specific percentage reduction (+) or increased damage taken (-) for a single DamageType.
    /// Positive reductions combine with category DR and cap at 75% total in DamageCalculator.
    /// </summary>
    public double GetSpecificDamageReductionFor(DamageType damageType) =>
        Math.Clamp(ActiveEffects
            .Where(e => e.TargetDamageType == damageType && e.SpecificDamageReductionDelta != 0)
            .Sum(e => e.SpecificDamageReductionDelta), -500, MaxDamageReductionPercent);

    public DamageAffinity GetAffinityFor(DamageType damageType) =>
        _affinities.TryGetValue(damageType, out var affinity) ? affinity : DamageAffinity.Normal;

    public DamageAffinity GetEffectiveAffinityFor(DamageType damageType)
    {
        var current = GetAffinityFor(damageType);
        foreach (var effect in ActiveEffects)
        {
            if (effect.AffinityEffect == AffinityEffectKind.None || effect.TargetDamageType != damageType)
                continue;

            current = effect.AffinityEffect switch
            {
                AffinityEffectKind.GrantImmunity => DamageAffinity.Immunity,
                AffinityEffectKind.GrantResistance => current == DamageAffinity.Immunity ? DamageAffinity.Immunity : DamageAffinity.Resistance,
                AffinityEffectKind.InflictWeakness => DamageAffinity.Weakness,
                AffinityEffectKind.RemoveImmunity => current == DamageAffinity.Immunity ? DamageAffinity.Normal : current,
                AffinityEffectKind.ForceNormal => DamageAffinity.Normal,
                _ => current
            };
        }
        return current;
    }

    public bool IsAffinityModifiedByEffect(DamageType damageType) =>
        GetEffectiveAffinityFor(damageType) != GetAffinityFor(damageType);

    public void SetAffinity(DamageType damageType, DamageAffinity affinity)
    {
        if (affinity == DamageAffinity.Normal)
        {
            _affinities.Remove(damageType);
        }
        else
        {
            _affinities[damageType] = affinity;
        }
        NotifyAffinitiesChanged();
    }

    public void ReplaceAffinities(IEnumerable<KeyValuePair<DamageType, DamageAffinity>> affinities)
    {
        _affinities.Clear();
        foreach (var (type, affinity) in affinities)
        {
            if (affinity != DamageAffinity.Normal)
            {
                _affinities[type] = affinity;
            }
        }
        NotifyAffinitiesChanged();
    }

    public void ReplaceEffects(IEnumerable<EnemyEffect> effects)
    {
        ActiveEffects.Clear();
        foreach (var effect in effects)
        {
            ActiveEffects.Add(effect.Clone());
        }
        NotifyEffectsChanged();
    }

    public void ApplyDamage(int finalDamage)
    {
        if (finalDamage <= 0) return;

        var remaining = finalDamage;
        if (ShieldHp > 0)
        {
            var absorbed = Math.Min(ShieldHp, remaining);
            ShieldHp -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0)
        {
            CurrentHp = Math.Max(0, CurrentHp - remaining);
        }
    }

    public void Heal(int amount)
    {
        if (amount <= 0) return;
        CurrentHp = Math.Min(MaxHp, CurrentHp + amount);
    }

    public void ResetHp()
    {
        CurrentHp = MaxHp;
    }

    public Enemy Clone(string? overrideName = null)
    {
        var copy = new Enemy
        {
            Name = overrideName ?? $"{Name} (Copy)",
            MaxHp = MaxHp,
            CurrentHp = MaxHp,
            ShieldHp = ShieldHp,
            PhysicalReduction = PhysicalReduction,
            ElementalReduction = ElementalReduction,
            MagicReduction = MagicReduction
        };
        copy.ReplaceAffinities(_affinities);
        copy.ReplaceEffects(ActiveEffects);
        return copy;
    }

    private string FormatEffectiveAffinityName(DamageTypeInfo info) =>
        IsAffinityModifiedByEffect(info.Type) ? $"{info.Name}*" : info.Name;

    private static string FormatDelta(double delta) =>
        delta == 0 ? string.Empty : $"{(delta > 0 ? "+" : "")}{delta:0.#}%";

    private void OnEffectsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (var item in e.OldItems)
            {
                if (item is INotifyPropertyChanged npc) npc.PropertyChanged -= OnEffectItemPropertyChanged;
            }
        }
        if (e.NewItems is not null)
        {
            foreach (var item in e.NewItems)
            {
                if (item is INotifyPropertyChanged npc) npc.PropertyChanged += OnEffectItemPropertyChanged;
            }
        }
        NotifyEffectsChanged();
    }

    private void OnEffectItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        NotifyEffectsChanged();
    }

    private void NotifyEffectsChanged()
    {
        OnPropertyChanged(nameof(HasActiveEffects));
        OnPropertyChanged(nameof(ActiveBuffCount));
        OnPropertyChanged(nameof(ActiveDebuffCount));
        OnPropertyChanged(nameof(ActiveEffectsSummary));
        NotifyReductionsChanged();
        NotifyAffinitiesChanged();
    }

    private void NotifyReductionsChanged()
    {
        OnPropertyChanged(nameof(PhysicalReductionBonus));
        OnPropertyChanged(nameof(ElementalReductionBonus));
        OnPropertyChanged(nameof(MagicReductionBonus));
        OnPropertyChanged(nameof(EffectivePhysicalReduction));
        OnPropertyChanged(nameof(EffectiveElementalReduction));
        OnPropertyChanged(nameof(EffectiveMagicReduction));
        OnPropertyChanged(nameof(PhysicalDeltaText));
        OnPropertyChanged(nameof(ElementalDeltaText));
        OnPropertyChanged(nameof(MagicDeltaText));
        OnPropertyChanged(nameof(HasPhysicalDelta));
        OnPropertyChanged(nameof(HasElementalDelta));
        OnPropertyChanged(nameof(HasMagicDelta));
    }

    private void NotifyAffinitiesChanged()
    {
        OnPropertyChanged(nameof(ResistantTypes));
        OnPropertyChanged(nameof(WeakTypes));
        OnPropertyChanged(nameof(ImmuneTypes));
        OnPropertyChanged(nameof(HasResistances));
        OnPropertyChanged(nameof(HasWeaknesses));
        OnPropertyChanged(nameof(HasImmunities));
        OnPropertyChanged(nameof(ResistancesSummary));
        OnPropertyChanged(nameof(WeaknessesSummary));
        OnPropertyChanged(nameof(ImmunitiesSummary));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
