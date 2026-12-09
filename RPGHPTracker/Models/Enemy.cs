using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace RPGHPTracker.Models;

public class Enemy : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private int _maxHp = 1;
    private int _currentHp = 1;
    private double _physicalReduction;
    private double _elementalReduction;
    private double _magicReduction;
    private readonly Dictionary<DamageType, DamageAffinity> _affinities = new();

    public Guid Id { get; } = Guid.NewGuid();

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

    public double PhysicalReduction
    {
        get => _physicalReduction;
        set => SetField(ref _physicalReduction, Math.Clamp(value, 0, 100));
    }

    public double ElementalReduction
    {
        get => _elementalReduction;
        set => SetField(ref _elementalReduction, Math.Clamp(value, 0, 100));
    }

    public double MagicReduction
    {
        get => _magicReduction;
        set => SetField(ref _magicReduction, Math.Clamp(value, 0, 100));
    }

    public double HpPercent => MaxHp > 0 ? (double)CurrentHp / MaxHp * 100.0 : 0.0;
    public string HpDisplay => $"{CurrentHp} / {MaxHp} HP";
    public bool IsDefeated => CurrentHp <= 0;

    public IReadOnlyList<DamageTypeInfo> ResistantTypes =>
        DamageCatalog.All.Where(d => GetAffinityFor(d.Type) == DamageAffinity.Resistance).ToList();

    public IReadOnlyList<DamageTypeInfo> WeakTypes =>
        DamageCatalog.All.Where(d => GetAffinityFor(d.Type) == DamageAffinity.Weakness).ToList();

    public IReadOnlyList<DamageTypeInfo> ImmuneTypes =>
        DamageCatalog.All.Where(d => GetAffinityFor(d.Type) == DamageAffinity.Immunity).ToList();

    public bool HasResistances => ResistantTypes.Count > 0;
    public bool HasWeaknesses => WeakTypes.Count > 0;
    public bool HasImmunities => ImmuneTypes.Count > 0;

    public string ResistancesSummary =>
        HasResistances
            ? string.Join(", ", ResistantTypes.Select(d => d.Name))
            : "None";

    public string WeaknessesSummary =>
        HasWeaknesses
            ? string.Join(", ", WeakTypes.Select(d => d.Name))
            : "None";

    public string ImmunitiesSummary =>
        HasImmunities
            ? string.Join(", ", ImmuneTypes.Select(d => d.Name))
            : "None";

    public IReadOnlyDictionary<DamageType, DamageAffinity> Affinities => _affinities;

    public double GetReductionFor(DamageCategory category) => category switch
    {
        DamageCategory.Physical => PhysicalReduction,
        DamageCategory.Elemental => ElementalReduction,
        DamageCategory.Magical => MagicReduction,
        _ => 0
    };

    public DamageAffinity GetAffinityFor(DamageType damageType) =>
        _affinities.TryGetValue(damageType, out var affinity) ? affinity : DamageAffinity.Normal;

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

    public void ApplyDamage(int finalDamage)
    {
        if (finalDamage <= 0) return;
        CurrentHp = Math.Max(0, CurrentHp - finalDamage);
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
            PhysicalReduction = PhysicalReduction,
            ElementalReduction = ElementalReduction,
            MagicReduction = MagicReduction
        };
        copy.ReplaceAffinities(_affinities);
        return copy;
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
