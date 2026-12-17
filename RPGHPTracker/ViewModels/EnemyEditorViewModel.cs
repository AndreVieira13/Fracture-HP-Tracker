using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGHPTracker.Models;

namespace RPGHPTracker.ViewModels;

public sealed class DamageAffinityItem : INotifyPropertyChanged
{
    private DamageAffinity _affinity;

    public DamageAffinityItem(DamageTypeInfo info, DamageAffinity initialAffinity = DamageAffinity.Normal)
    {
        Info = info;
        _affinity = initialAffinity;
    }

    public DamageTypeInfo Info { get; }

    public DamageAffinity Affinity
    {
        get => _affinity;
        set
        {
            if (_affinity == value) return;
            _affinity = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNormal));
            OnPropertyChanged(nameof(IsResistance));
            OnPropertyChanged(nameof(IsWeakness));
            OnPropertyChanged(nameof(IsImmunity));
        }
    }

    public bool IsNormal
    {
        get => _affinity == DamageAffinity.Normal;
        set { if (value) Affinity = DamageAffinity.Normal; }
    }

    public bool IsResistance
    {
        get => _affinity == DamageAffinity.Resistance;
        set { if (value) Affinity = DamageAffinity.Resistance; }
    }

    public bool IsWeakness
    {
        get => _affinity == DamageAffinity.Weakness;
        set { if (value) Affinity = DamageAffinity.Weakness; }
    }

    public bool IsImmunity
    {
        get => _affinity == DamageAffinity.Immunity;
        set { if (value) Affinity = DamageAffinity.Immunity; }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class EnemyEditorViewModel : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private string _maxHpText = "50";
    private string _physicalReductionText = "0";
    private string _elementalReductionText = "0";
    private string _magicReductionText = "0";
    private string _validationMessage = string.Empty;

    public EnemyEditorViewModel(Enemy? existingEnemy = null)
    {
        IsEditing = existingEnemy is not null;
        WindowTitle = IsEditing ? $"Edit Enemy — {existingEnemy!.Name}" : "Add New Enemy";
        SaveButtonText = IsEditing ? "Save Changes" : "Add Enemy";

        if (existingEnemy is not null)
        {
            _name = existingEnemy.Name;
            _maxHpText = existingEnemy.MaxHp.ToString(CultureInfo.InvariantCulture);
            _physicalReductionText = existingEnemy.PhysicalReduction.ToString("0.#", CultureInfo.InvariantCulture);
            _elementalReductionText = existingEnemy.ElementalReduction.ToString("0.#", CultureInfo.InvariantCulture);
            _magicReductionText = existingEnemy.MagicReduction.ToString("0.#", CultureInfo.InvariantCulture);
        }

        PhysicalAffinities = BuildItems(DamageCategory.Physical, existingEnemy);
        ElementalAffinities = BuildItems(DamageCategory.Elemental, existingEnemy);
        MagicalAffinities = BuildItems(DamageCategory.Magical, existingEnemy);
    }

    public bool IsEditing { get; }
    public string WindowTitle { get; }
    public string SaveButtonText { get; }

    public string Name
    {
        get => _name;
        set { if (SetField(ref _name, value)) ValidationMessage = string.Empty; }
    }

    public string MaxHpText
    {
        get => _maxHpText;
        set { if (SetField(ref _maxHpText, value)) ValidationMessage = string.Empty; }
    }

    public string PhysicalReductionText
    {
        get => _physicalReductionText;
        set { if (SetField(ref _physicalReductionText, value)) ValidationMessage = string.Empty; }
    }

    public string ElementalReductionText
    {
        get => _elementalReductionText;
        set { if (SetField(ref _elementalReductionText, value)) ValidationMessage = string.Empty; }
    }

    public string MagicReductionText
    {
        get => _magicReductionText;
        set { if (SetField(ref _magicReductionText, value)) ValidationMessage = string.Empty; }
    }

    public string ValidationMessage
    {
        get => _validationMessage;
        private set
        {
            if (SetField(ref _validationMessage, value))
            {
                OnPropertyChanged(nameof(HasValidationError));
            }
        }
    }

    public bool HasValidationError => !string.IsNullOrWhiteSpace(ValidationMessage);

    public IReadOnlyList<DamageAffinityItem> PhysicalAffinities { get; }
    public IReadOnlyList<DamageAffinityItem> ElementalAffinities { get; }
    public IReadOnlyList<DamageAffinityItem> MagicalAffinities { get; }

    private IEnumerable<DamageAffinityItem> AllAffinities =>
        PhysicalAffinities.Concat(ElementalAffinities).Concat(MagicalAffinities);

    public bool TryValidate(out int maxHp, out double pr, out double er, out double mr)
    {
        maxHp = 0;
        pr = 0;
        er = 0;
        mr = 0;

        if (string.IsNullOrWhiteSpace(Name))
        {
            ValidationMessage = "Please enter an enemy name.";
            return false;
        }

        if (!int.TryParse(MaxHpText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out maxHp) || maxHp <= 0)
        {
            ValidationMessage = "Max HP must be a positive whole number.";
            return false;
        }

        if (!TryParsePercent(PhysicalReductionText, out pr))
        {
            ValidationMessage = "Physical Reduction (PR) must be a number between 0 and 75 (max 75%).";
            return false;
        }

        if (!TryParsePercent(ElementalReductionText, out er))
        {
            ValidationMessage = "Elemental Reduction (ER) must be a number between 0 and 75 (max 75%).";
            return false;
        }

        if (!TryParsePercent(MagicReductionText, out mr))
        {
            ValidationMessage = "Magic Reduction (MR) must be a number between 0 and 75 (max 75%).";
            return false;
        }

        ValidationMessage = string.Empty;
        return true;
    }

    public Enemy? BuildEnemy()
    {
        if (!TryValidate(out var maxHp, out var pr, out var er, out var mr))
        {
            return null;
        }

        var enemy = new Enemy
        {
            Name = Name.Trim(),
            MaxHp = maxHp,
            CurrentHp = maxHp,
            PhysicalReduction = pr,
            ElementalReduction = er,
            MagicReduction = mr
        };

        enemy.ReplaceAffinities(AllAffinities.Select(a => new KeyValuePair<DamageType, DamageAffinity>(a.Info.Type, a.Affinity)));
        return enemy;
    }

    public bool ApplyTo(Enemy enemy)
    {
        if (!TryValidate(out var maxHp, out var pr, out var er, out var mr))
        {
            return false;
        }

        var wasFullHp = enemy.CurrentHp == enemy.MaxHp;
        enemy.Name = Name.Trim();
        enemy.MaxHp = maxHp;
        if (wasFullHp)
        {
            enemy.CurrentHp = maxHp;
        }
        enemy.PhysicalReduction = pr;
        enemy.ElementalReduction = er;
        enemy.MagicReduction = mr;
        enemy.ReplaceAffinities(AllAffinities.Select(a => new KeyValuePair<DamageType, DamageAffinity>(a.Info.Type, a.Affinity)));
        return true;
    }

    private static bool TryParsePercent(string text, out double value)
    {
        var trimmed = text.Trim().TrimEnd('%');
        if (string.IsNullOrEmpty(trimmed))
        {
            value = 0;
            return true;
        }

        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
               && value >= 0
               && value <= Enemy.MaxDamageReductionPercent;
    }

    private static IReadOnlyList<DamageAffinityItem> BuildItems(DamageCategory category, Enemy? existingEnemy) =>
        DamageCatalog.GetByCategory(category)
            .Select(info => new DamageAffinityItem(
                info,
                existingEnemy?.GetAffinityFor(info.Type) ?? DamageAffinity.Normal))
            .ToList();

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
