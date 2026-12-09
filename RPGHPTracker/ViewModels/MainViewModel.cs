using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGHPTracker.Models;

namespace RPGHPTracker.ViewModels;

public sealed record EnemySnapshot(
    string Name,
    int MaxHp,
    int CurrentHp,
    double PhysicalReduction,
    double ElementalReduction,
    double MagicReduction,
    Dictionary<DamageType, DamageAffinity> Affinities)
{
    public static EnemySnapshot From(Enemy enemy) => new(
        enemy.Name,
        enemy.MaxHp,
        enemy.CurrentHp,
        enemy.PhysicalReduction,
        enemy.ElementalReduction,
        enemy.MagicReduction,
        new Dictionary<DamageType, DamageAffinity>(enemy.Affinities));

    public void RestoreTo(Enemy enemy)
    {
        enemy.Name = Name;
        enemy.MaxHp = MaxHp;
        enemy.CurrentHp = CurrentHp;
        enemy.PhysicalReduction = PhysicalReduction;
        enemy.ElementalReduction = ElementalReduction;
        enemy.MagicReduction = MagicReduction;
        enemy.ReplaceAffinities(Affinities);
    }
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private sealed record UndoEntry(string Description, Action Revert);

    private readonly Stack<UndoEntry> _undoStack = new();
    private Enemy? _selectedEnemy;
    private string _damageAmountText = "10";
    private DamageTypeInfo _selectedDamageType = DamageCatalog.GetInfo(DamageType.Slashing);
    private DamageCalculationResult? _livePreview;

    public MainViewModel()
    {
        PhysicalDamageTypes = DamageCatalog.GetByCategory(DamageCategory.Physical);
        ElementalDamageTypes = DamageCatalog.GetByCategory(DamageCategory.Elemental);
        MagicalDamageTypes = DamageCatalog.GetByCategory(DamageCategory.Magical);

        ApplyDamageCommand = new RelayCommand(ApplyDamage, CanApplyDamage);
        HealEnemyCommand = new RelayCommand(HealEnemy, CanHealEnemy);
        ResetEnemyHpCommand = new RelayCommand(ResetSelectedEnemyHp, () => SelectedEnemy is not null);
        RemoveEnemyCommand = new RelayCommand(RemoveEnemy, param => (param as Enemy ?? SelectedEnemy) is not null);
        DuplicateEnemyCommand = new RelayCommand(DuplicateEnemy, param => (param as Enemy ?? SelectedEnemy) is not null);
        SelectDamageTypeCommand = new RelayCommand(param =>
        {
            if (param is DamageTypeInfo info)
            {
                SelectedDamageType = info;
            }
        });
        ClearLogCommand = new RelayCommand(() => CombatLog.Clear(), () => CombatLog.Count > 0);
        UndoCommand = new RelayCommand(UndoLastAction, () => _undoStack.Count > 0);

        SeedSampleEncounter();
        UpdateLivePreview();
    }

    public ObservableCollection<Enemy> Enemies { get; } = [];
    public ObservableCollection<CombatLogEntry> CombatLog { get; } = [];

    public IReadOnlyList<DamageTypeInfo> PhysicalDamageTypes { get; }
    public IReadOnlyList<DamageTypeInfo> ElementalDamageTypes { get; }
    public IReadOnlyList<DamageTypeInfo> MagicalDamageTypes { get; }

    public RelayCommand ApplyDamageCommand { get; }
    public RelayCommand HealEnemyCommand { get; }
    public RelayCommand ResetEnemyHpCommand { get; }
    public RelayCommand RemoveEnemyCommand { get; }
    public RelayCommand DuplicateEnemyCommand { get; }
    public RelayCommand SelectDamageTypeCommand { get; }
    public RelayCommand ClearLogCommand { get; }
    public RelayCommand UndoCommand { get; }

    public bool CanUndo => _undoStack.Count > 0;

    public string UndoTooltip =>
        _undoStack.Count > 0
            ? $"Undo: {_undoStack.Peek().Description} (Ctrl+Z)"
            : "Nothing to undo (Ctrl+Z)";

    public Enemy? SelectedEnemy
    {
        get => _selectedEnemy;
        set
        {
            if (_selectedEnemy == value) return;
            if (_selectedEnemy is not null)
            {
                _selectedEnemy.PropertyChanged -= OnSelectedEnemyPropertyChanged;
            }

            _selectedEnemy = value;

            if (_selectedEnemy is not null)
            {
                _selectedEnemy.PropertyChanged += OnSelectedEnemyPropertyChanged;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedEnemy));
            UpdateLivePreview();
        }
    }

    public bool HasSelectedEnemy => SelectedEnemy is not null;

    public string DamageAmountText
    {
        get => _damageAmountText;
        set
        {
            if (SetField(ref _damageAmountText, value))
            {
                UpdateLivePreview();
            }
        }
    }

    public DamageTypeInfo SelectedDamageType
    {
        get => _selectedDamageType;
        set
        {
            if (SetField(ref _selectedDamageType, value))
            {
                UpdateLivePreview();
            }
        }
    }

    public DamageCalculationResult? LivePreview
    {
        get => _livePreview;
        private set
        {
            if (SetField(ref _livePreview, value))
            {
                OnPropertyChanged(nameof(LivePreviewFinalText));
                OnPropertyChanged(nameof(LivePreviewBreakdown));
                OnPropertyChanged(nameof(HasLivePreview));
            }
        }
    }

    public bool HasLivePreview => LivePreview is not null;

    public string LivePreviewFinalText =>
        LivePreview is null ? "—" : $"{LivePreview.FinalDamage} dmg";

    public string LivePreviewBreakdown =>
        LivePreview is null
            ? "Select an enemy and enter a damage amount to preview."
            : LivePreview.Breakdown;

    public void AddEnemy(Enemy enemy)
    {
        var previousSelection = SelectedEnemy;
        Enemies.Add(enemy);
        SelectedEnemy = enemy;
        PushUndo($"Add {enemy.Name}", () =>
        {
            Enemies.Remove(enemy);
            SelectedEnemy = previousSelection is not null && Enemies.Contains(previousSelection)
                ? previousSelection
                : Enemies.LastOrDefault();
        });
        AddLog(enemy.Name, "Added", $"Joined encounter ({enemy.MaxHp} HP | PR {enemy.PhysicalReduction:0.#}% / ER {enemy.ElementalReduction:0.#}% / MR {enemy.MagicReduction:0.#}%)", "#38BDF8");
    }

    public void NotifyEnemyEdited(Enemy enemy, EnemySnapshot? beforeSnapshot = null)
    {
        if (beforeSnapshot is not null)
        {
            PushUndo($"Edit {beforeSnapshot.Name}", () =>
            {
                beforeSnapshot.RestoreTo(enemy);
                SelectedEnemy = enemy;
            });
        }

        UpdateLivePreview();
        AddLog(enemy.Name, "Updated", $"Stats updated ({enemy.CurrentHp}/{enemy.MaxHp} HP | PR {enemy.PhysicalReduction:0.#}% / ER {enemy.ElementalReduction:0.#}% / MR {enemy.MagicReduction:0.#}%)", "#A855F7");
    }

    public void LoadEncounter(IEnumerable<Enemy> loadedEnemies, string fileName)
    {
        var previousEnemies = Enemies.ToList();
        var previousSelection = SelectedEnemy;

        Enemies.Clear();
        foreach (var enemy in loadedEnemies)
        {
            Enemies.Add(enemy);
        }

        SelectedEnemy = Enemies.Count > 0 ? Enemies[0] : null;
        PushUndo($"Import {fileName}", () =>
        {
            Enemies.Clear();
            foreach (var e in previousEnemies)
            {
                Enemies.Add(e);
            }
            SelectedEnemy = previousSelection is not null && Enemies.Contains(previousSelection)
                ? previousSelection
                : Enemies.FirstOrDefault();
        });
        AddLog("Encounter", "Imported", $"Loaded {Enemies.Count} enemy(s) from {fileName}.", "#38BDF8");
    }

    public void LogExport(string fileName)
    {
        AddLog("Encounter", "Exported", $"Saved {Enemies.Count} enemy(s) to {fileName}.", "#22C55E");
    }

    private bool TryGetPositiveAmount(out int amount) =>
        int.TryParse(DamageAmountText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) && amount > 0;

    private bool CanApplyDamage() => SelectedEnemy is not null && TryGetPositiveAmount(out _);

    private bool CanHealEnemy() => SelectedEnemy is not null && TryGetPositiveAmount(out _);

    private void ApplyDamage()
    {
        if (SelectedEnemy is null || !TryGetPositiveAmount(out var rawAmount))
        {
            return;
        }

        var target = SelectedEnemy;
        var previousHp = target.CurrentHp;
        var result = DamageCalculator.Calculate(target, rawAmount, SelectedDamageType.Type);
        target.ApplyDamage(result.FinalDamage);

        PushUndo($"-{result.FinalDamage} HP on {target.Name}", () =>
        {
            target.CurrentHp = previousHp;
            SelectedEnemy = target;
        });

        var statusSuffix = target.IsDefeated ? " [DEFEATED]" : $" ({target.CurrentHp}/{target.MaxHp} HP)";
        AddLog(
            target.Name,
            $"-{result.FinalDamage} HP",
            $"{result.Breakdown}{statusSuffix}",
            result.DamageInfo.AccentHex);

        DamageAmountText = string.Empty;
        UpdateLivePreview();
    }

    private void HealEnemy()
    {
        if (SelectedEnemy is null || !TryGetPositiveAmount(out var amount))
        {
            return;
        }

        var target = SelectedEnemy;
        var before = target.CurrentHp;
        target.Heal(amount);
        var healed = target.CurrentHp - before;

        PushUndo($"+{healed} HP on {target.Name}", () =>
        {
            target.CurrentHp = before;
            SelectedEnemy = target;
        });

        AddLog(
            target.Name,
            $"+{healed} HP",
            $"Healed {healed} HP ({target.CurrentHp}/{target.MaxHp} HP)",
            "#22C55E");

        DamageAmountText = string.Empty;
    }

    private void ResetSelectedEnemyHp()
    {
        if (SelectedEnemy is null) return;
        var target = SelectedEnemy;
        var previousHp = target.CurrentHp;
        if (previousHp == target.MaxHp) return;

        target.ResetHp();
        PushUndo($"Full HP on {target.Name}", () =>
        {
            target.CurrentHp = previousHp;
            SelectedEnemy = target;
        });
        AddLog(target.Name, "Full HP", $"Reset to {target.MaxHp}/{target.MaxHp} HP", "#22C55E");
    }

    private void RemoveEnemy(object? param)
    {
        var target = param as Enemy ?? SelectedEnemy;
        if (target is null) return;

        var index = Enemies.IndexOf(target);
        if (index < 0) return;

        var previousSelection = SelectedEnemy;
        Enemies.RemoveAt(index);
        PushUndo($"Remove {target.Name}", () =>
        {
            var insertAt = Math.Clamp(index, 0, Enemies.Count);
            Enemies.Insert(insertAt, target);
            SelectedEnemy = previousSelection ?? target;
        });
        AddLog(target.Name, "Removed", "Removed from encounter.", "#94A3B8");

        if (SelectedEnemy == target)
        {
            SelectedEnemy = Enemies.Count > 0
                ? Enemies[Math.Min(index, Enemies.Count - 1)]
                : null;
        }
    }

    private void DuplicateEnemy(object? param)
    {
        var source = param as Enemy ?? SelectedEnemy;
        if (source is null) return;

        var baseName = source.Name;
        var count = 2;
        var candidate = $"{baseName} #{count}";
        while (ContainsName(candidate))
        {
            count++;
            candidate = $"{baseName} #{count}";
        }

        var previousSelection = SelectedEnemy;
        var copy = source.Clone(candidate);
        Enemies.Add(copy);
        SelectedEnemy = copy;
        PushUndo($"Duplicate {source.Name}", () =>
        {
            Enemies.Remove(copy);
            SelectedEnemy = previousSelection is not null && Enemies.Contains(previousSelection)
                ? previousSelection
                : Enemies.LastOrDefault();
        });
        AddLog(copy.Name, "Duplicated", $"Cloned from {source.Name} ({copy.MaxHp} HP).", "#38BDF8");
    }

    private void PushUndo(string description, Action revert)
    {
        _undoStack.Push(new UndoEntry(description, revert));
        NotifyUndoChanged();
    }

    private void UndoLastAction()
    {
        if (_undoStack.Count == 0) return;

        var entry = _undoStack.Pop();
        entry.Revert();
        NotifyUndoChanged();
        UpdateLivePreview();
        AddLog("Undo", "Reverted", entry.Description, "#F59E0B");
    }

    private void NotifyUndoChanged()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(UndoTooltip));
        UndoCommand.RaiseCanExecuteChanged();
    }

    private bool ContainsName(string name)
    {
        foreach (var e in Enemies)
        {
            if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private void OnSelectedEnemyPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        UpdateLivePreview();
    }

    private void UpdateLivePreview()
    {
        if (SelectedEnemy is not null && TryGetPositiveAmount(out var rawAmount))
        {
            LivePreview = DamageCalculator.Calculate(SelectedEnemy, rawAmount, SelectedDamageType.Type);
        }
        else
        {
            LivePreview = null;
        }

        ApplyDamageCommand.RaiseCanExecuteChanged();
        HealEnemyCommand.RaiseCanExecuteChanged();
        ResetEnemyHpCommand.RaiseCanExecuteChanged();
    }

    private void AddLog(string enemyName, string actionLabel, string details, string accentHex)
    {
        CombatLog.Insert(0, new CombatLogEntry(DateTime.Now, enemyName, actionLabel, details, accentHex));
        ClearLogCommand.RaiseCanExecuteChanged();
    }

    private void SeedSampleEncounter()
    {
        var ironGolem = new Enemy
        {
            Name = "Iron Golem",
            MaxHp = 120,
            CurrentHp = 120,
            PhysicalReduction = 25,
            ElementalReduction = 10,
            MagicReduction = 15
        };
        ironGolem.SetAffinity(DamageType.Slashing, DamageAffinity.Resistance);
        ironGolem.SetAffinity(DamageType.Poison, DamageAffinity.Immunity);
        ironGolem.SetAffinity(DamageType.Lightning, DamageAffinity.Weakness);
        ironGolem.SetAffinity(DamageType.Acid, DamageAffinity.Weakness);

        var frostWraith = new Enemy
        {
            Name = "Frost Wraith",
            MaxHp = 75,
            CurrentHp = 75,
            PhysicalReduction = 10,
            ElementalReduction = 20,
            MagicReduction = 30
        };
        frostWraith.SetAffinity(DamageType.Cold, DamageAffinity.Resistance);
        frostWraith.SetAffinity(DamageType.Necrotic, DamageAffinity.Resistance);
        frostWraith.SetAffinity(DamageType.Fire, DamageAffinity.Weakness);
        frostWraith.SetAffinity(DamageType.Radiant, DamageAffinity.Weakness);

        Enemies.Add(ironGolem);
        Enemies.Add(frostWraith);
        SelectedEnemy = ironGolem;
    }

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
