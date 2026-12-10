using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace RPGHPTracker.Models;

public enum AffinityEffectKind
{
    None,
    GrantImmunity,
    GrantResistance,
    InflictWeakness,
    RemoveImmunity,
    ForceNormal
}

public sealed class EnemyEffect : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private bool _isDebuff = true;
    private int _roundsRemaining = 2;
    private bool _isPermanent;
    private bool _skipNextTick;
    private double _physicalReductionDelta;
    private double _elementalReductionDelta;
    private double _magicReductionDelta;
    private DamageType? _targetDamageType;
    private AffinityEffectKind _affinityEffect = AffinityEffectKind.None;
    private double _specificDamageReductionDelta;
    private string _notes = string.Empty;

    public Guid Id { get; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public bool IsDebuff
    {
        get => _isDebuff;
        set
        {
            if (SetField(ref _isDebuff, value))
            {
                OnPropertyChanged(nameof(KindLabel));
                OnPropertyChanged(nameof(AccentHex));
                OnPropertyChanged(nameof(BadgeBgHex));
            }
        }
    }

    public int RoundsRemaining
    {
        get => _roundsRemaining;
        set
        {
            if (SetField(ref _roundsRemaining, Math.Max(0, value)))
            {
                OnPropertyChanged(nameof(DurationDisplay));
            }
        }
    }

    public bool IsPermanent
    {
        get => _isPermanent;
        set
        {
            if (SetField(ref _isPermanent, value))
            {
                OnPropertyChanged(nameof(DurationDisplay));
            }
        }
    }

    public bool SkipNextTick
    {
        get => _skipNextTick;
        set
        {
            if (SetField(ref _skipNextTick, value))
            {
                OnPropertyChanged(nameof(DurationDisplay));
            }
        }
    }

    public double PhysicalReductionDelta
    {
        get => _physicalReductionDelta;
        set
        {
            if (SetField(ref _physicalReductionDelta, Math.Clamp(value, -100, 100)))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public double ElementalReductionDelta
    {
        get => _elementalReductionDelta;
        set
        {
            if (SetField(ref _elementalReductionDelta, Math.Clamp(value, -100, 100)))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public double MagicReductionDelta
    {
        get => _magicReductionDelta;
        set
        {
            if (SetField(ref _magicReductionDelta, Math.Clamp(value, -100, 100)))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public DamageType? TargetDamageType
    {
        get => _targetDamageType;
        set
        {
            if (SetField(ref _targetDamageType, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public AffinityEffectKind AffinityEffect
    {
        get => _affinityEffect;
        set
        {
            if (SetField(ref _affinityEffect, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    /// <summary>
    /// Positive values reduce damage of TargetDamageType by this % (e.g. +25 = -25% dmg taken).
    /// Negative values increase damage of TargetDamageType by this % (e.g. -30 = +30% dmg taken).
    /// </summary>
    public double SpecificDamageReductionDelta
    {
        get => _specificDamageReductionDelta;
        set
        {
            if (SetField(ref _specificDamageReductionDelta, Math.Clamp(value, -500, 100)))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public string Notes
    {
        get => _notes;
        set
        {
            if (SetField(ref _notes, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    public string KindLabel => IsDebuff ? "DEBUFF" : "BUFF";
    public string AccentHex => IsDebuff ? "#EF4444" : "#22C55E";
    public string BadgeBgHex => IsDebuff ? "#450A0A" : "#14532D";

    public string DurationDisplay => IsPermanent
        ? "Perm"
        : SkipNextTick
            ? $"{RoundsRemaining} rd{(RoundsRemaining == 1 ? "" : "s")} (1st)"
            : $"{RoundsRemaining} rd{(RoundsRemaining == 1 ? "" : "s")}";

    public string Summary
    {
        get
        {
            var parts = new List<string>();
            if (PhysicalReductionDelta != 0) parts.Add($"{(PhysicalReductionDelta > 0 ? "+" : "")}{PhysicalReductionDelta:0.#}% PR");
            if (ElementalReductionDelta != 0) parts.Add($"{(ElementalReductionDelta > 0 ? "+" : "")}{ElementalReductionDelta:0.#}% ER");
            if (MagicReductionDelta != 0) parts.Add($"{(MagicReductionDelta > 0 ? "+" : "")}{MagicReductionDelta:0.#}% MR");

            if (TargetDamageType.HasValue)
            {
                var typeName = DamageCatalog.GetInfo(TargetDamageType.Value).Name;
                if (SpecificDamageReductionDelta != 0)
                {
                    parts.Add(SpecificDamageReductionDelta > 0
                        ? $"{typeName} -{SpecificDamageReductionDelta:0.#}% dmg"
                        : $"{typeName} +{Math.Abs(SpecificDamageReductionDelta):0.#}% dmg taken");
                }

                if (AffinityEffect != AffinityEffectKind.None)
                {
                    var affText = AffinityEffect switch
                    {
                        AffinityEffectKind.GrantImmunity => $"{typeName} → Immune (×0)",
                        AffinityEffectKind.GrantResistance => $"{typeName} → Resist (×0.5)",
                        AffinityEffectKind.InflictWeakness => $"{typeName} → Weak (×2)",
                        AffinityEffectKind.RemoveImmunity => $"{typeName} Immunity Removed",
                        AffinityEffectKind.ForceNormal => $"{typeName} → Normal (×1)",
                        _ => string.Empty
                    };
                    if (!string.IsNullOrEmpty(affText)) parts.Add(affText);
                }
            }

            if (!string.IsNullOrWhiteSpace(Notes)) parts.Add(Notes.Trim());
            return parts.Count > 0 ? string.Join(" · ", parts) : (IsDebuff ? "Status Debuff" : "Status Buff");
        }
    }

    public EnemyEffect Clone() => new()
    {
        Name = Name,
        IsDebuff = IsDebuff,
        RoundsRemaining = RoundsRemaining,
        IsPermanent = IsPermanent,
        SkipNextTick = SkipNextTick,
        PhysicalReductionDelta = PhysicalReductionDelta,
        ElementalReductionDelta = ElementalReductionDelta,
        MagicReductionDelta = MagicReductionDelta,
        TargetDamageType = TargetDamageType,
        AffinityEffect = AffinityEffect,
        SpecificDamageReductionDelta = SpecificDamageReductionDelta,
        Notes = Notes
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
