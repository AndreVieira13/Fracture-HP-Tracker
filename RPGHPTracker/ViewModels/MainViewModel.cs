using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGHPTracker.Models;

namespace RPGHPTracker.ViewModels;

public sealed record NamedOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

public sealed record EnemySnapshot(
    string Name,
    int MaxHp,
    int CurrentHp,
    int ShieldHp,
    double PhysicalReduction,
    double ElementalReduction,
    double MagicReduction,
    Dictionary<DamageType, DamageAffinity> Affinities,
    List<EnemyEffect> ActiveEffects)
{
    public static EnemySnapshot From(Enemy enemy) => new(
        enemy.Name,
        enemy.MaxHp,
        enemy.CurrentHp,
        enemy.ShieldHp,
        enemy.PhysicalReduction,
        enemy.ElementalReduction,
        enemy.MagicReduction,
        new Dictionary<DamageType, DamageAffinity>(enemy.Affinities),
        enemy.ActiveEffects.Select(e => e.Clone()).ToList());

    public void RestoreTo(Enemy enemy)
    {
        enemy.Name = Name;
        enemy.MaxHp = MaxHp;
        enemy.CurrentHp = CurrentHp;
        enemy.ShieldHp = ShieldHp;
        enemy.PhysicalReduction = PhysicalReduction;
        enemy.ElementalReduction = ElementalReduction;
        enemy.MagicReduction = MagicReduction;
        enemy.ReplaceAffinities(Affinities);
        enemy.ReplaceEffects(ActiveEffects);
    }
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private sealed record UndoEntry(string Description, Action Revert);

    private readonly Stack<UndoEntry> _undoStack = new();
    private Enemy? _selectedEnemy;
    private string _damageAmountText = "10";
    private string _damageModifierPercentText = string.Empty;
    private DefenseSaveModifier _selectedDefenseModifier = DefenseSaveModifier.None;
    private string _armorPenetrationPercentText = string.Empty;
    private bool _isUnmitigatedDamage;
    private string _setHpText = string.Empty;
    private string _setShieldText = string.Empty;
    private DamageTypeInfo _selectedDamageType = DamageCatalog.GetInfo(DamageType.Slashing);
    private DamageCalculationResult? _livePreview;
    private int _roundNumber = 1;

    // Buff / Debuff Quick-Add Form
    private bool _newEffectIsDebuff = true;
    private string _newEffectName = string.Empty;
    private string _newEffectPrText = "0";
    private string _newEffectErText = "0";
    private string _newEffectMrText = "0";
    private AffinityEffectKind _newEffectAffinityKind = AffinityEffectKind.None;
    private DamageType _newEffectDamageType = DamageType.Fire;
    private string _newEffectTypeDrText = "0";
    private string _newEffectRoundsText = "2";
    private bool _newEffectIsPermanent;
    private string _newEffectNotes = string.Empty;

    public MainViewModel()
    {
        PhysicalDamageTypes = DamageCatalog.GetByCategory(DamageCategory.Physical);
        ElementalDamageTypes = DamageCatalog.GetByCategory(DamageCategory.Elemental);
        MagicalDamageTypes = DamageCatalog.GetByCategory(DamageCategory.Magical);
        AllDamageTypes = DamageCatalog.All;

        EffectTypeOptions =
        [
            new(true, "Debuff"),
            new(false, "Buff")
        ];

        AffinityEffectOptions =
        [
            new(AffinityEffectKind.None, "No Affinity Change"),
            new(AffinityEffectKind.InflictWeakness, "Inflict Weakness (×2)"),
            new(AffinityEffectKind.GrantResistance, "Grant Resistance (÷2)"),
            new(AffinityEffectKind.GrantImmunity, "Grant Immunity (×0)"),
            new(AffinityEffectKind.RemoveImmunity, "Remove Immunity"),
            new(AffinityEffectKind.ForceNormal, "Force Normal (×1)")
        ];

        DefenseModifierOptions =
        [
            new(DefenseSaveModifier.None, "Direct Hit (×1)"),
            new(DefenseSaveModifier.PartialBlockMinus50, "Partial Block (-50%)"),
            new(DefenseSaveModifier.AoeSaveMinus50, "AOE Save (-50%)"),
            new(DefenseSaveModifier.DefenseFailPlus50, "Fail Penalty (+50%)")
        ];

        ApplyDamageCommand = new RelayCommand(ApplyDamage, CanApplyDamage);
        HealEnemyCommand = new RelayCommand(HealEnemy, CanHealEnemy);
        SetEnemyHpCommand = new RelayCommand(SetSelectedEnemyHp, CanSetEnemyHp);
        SetEnemyShieldCommand = new RelayCommand(SetSelectedEnemyShield, CanSetEnemyShield);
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
        AddEffectCommand = new RelayCommand(AddEffectToSelected, () => SelectedEnemy is not null);
        RemoveEffectCommand = new RelayCommand(RemoveEffectFromSelected);
        ClearEffectsCommand = new RelayCommand(ClearSelectedEffects, () => SelectedEnemy is { HasActiveEffects: true });
        NextRoundCommand = new RelayCommand(AdvanceRound, () => Enemies.Count > 0);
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
    public IReadOnlyList<DamageTypeInfo> AllDamageTypes { get; }
    public IReadOnlyList<NamedOption<bool>> EffectTypeOptions { get; }
    public IReadOnlyList<NamedOption<AffinityEffectKind>> AffinityEffectOptions { get; }
    public IReadOnlyList<NamedOption<DefenseSaveModifier>> DefenseModifierOptions { get; }

    public RelayCommand ApplyDamageCommand { get; }
    public RelayCommand HealEnemyCommand { get; }
    public RelayCommand SetEnemyHpCommand { get; }
    public RelayCommand SetEnemyShieldCommand { get; }
    public RelayCommand ResetEnemyHpCommand { get; }
    public RelayCommand RemoveEnemyCommand { get; }
    public RelayCommand DuplicateEnemyCommand { get; }
    public RelayCommand SelectDamageTypeCommand { get; }
    public RelayCommand AddEffectCommand { get; }
    public RelayCommand RemoveEffectCommand { get; }
    public RelayCommand ClearEffectsCommand { get; }
    public RelayCommand NextRoundCommand { get; }
    public RelayCommand ClearLogCommand { get; }
    public RelayCommand UndoCommand { get; }

    public int RoundNumber
    {
        get => _roundNumber;
        set => SetField(ref _roundNumber, Math.Max(1, value));
    }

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
            SetHpText = string.Empty;
            SetShieldText = string.Empty;
            UpdateLivePreview();
            SetEnemyHpCommand.RaiseCanExecuteChanged();
            SetEnemyShieldCommand.RaiseCanExecuteChanged();
            AddEffectCommand.RaiseCanExecuteChanged();
            ClearEffectsCommand.RaiseCanExecuteChanged();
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

    public string DamageModifierPercentText
    {
        get => _damageModifierPercentText;
        set
        {
            if (SetField(ref _damageModifierPercentText, value))
            {
                UpdateLivePreview();
            }
        }
    }

    public DefenseSaveModifier SelectedDefenseModifier
    {
        get => _selectedDefenseModifier;
        set
        {
            if (SetField(ref _selectedDefenseModifier, value))
            {
                UpdateLivePreview();
            }
        }
    }

    public string ArmorPenetrationPercentText
    {
        get => _armorPenetrationPercentText;
        set
        {
            if (SetField(ref _armorPenetrationPercentText, value))
            {
                UpdateLivePreview();
            }
        }
    }

    public bool IsUnmitigatedDamage
    {
        get => _isUnmitigatedDamage;
        set
        {
            if (SetField(ref _isUnmitigatedDamage, value))
            {
                UpdateLivePreview();
            }
        }
    }

    public string SetHpText
    {
        get => _setHpText;
        set
        {
            if (SetField(ref _setHpText, value))
            {
                SetEnemyHpCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SetShieldText
    {
        get => _setShieldText;
        set
        {
            if (SetField(ref _setShieldText, value))
            {
                SetEnemyShieldCommand.RaiseCanExecuteChanged();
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
        LivePreview is null
            ? "—"
            : LivePreview.ShieldAbsorbed > 0
                ? $"{LivePreview.FinalDamage} dmg ({LivePreview.HpDamage} HP)"
                : $"{LivePreview.FinalDamage} dmg";

    public string LivePreviewBreakdown =>
        LivePreview is null
            ? "Select an enemy and enter a damage amount to preview."
            : LivePreview.Breakdown;

    // --- Buff / Debuff Form Properties ---
    public bool NewEffectIsDebuff
    {
        get => _newEffectIsDebuff;
        set => SetField(ref _newEffectIsDebuff, value);
    }

    public string NewEffectName
    {
        get => _newEffectName;
        set => SetField(ref _newEffectName, value);
    }

    public string NewEffectPrText
    {
        get => _newEffectPrText;
        set => SetField(ref _newEffectPrText, value);
    }

    public string NewEffectErText
    {
        get => _newEffectErText;
        set => SetField(ref _newEffectErText, value);
    }

    public string NewEffectMrText
    {
        get => _newEffectMrText;
        set => SetField(ref _newEffectMrText, value);
    }

    public AffinityEffectKind NewEffectAffinityKind
    {
        get => _newEffectAffinityKind;
        set
        {
            if (SetField(ref _newEffectAffinityKind, value))
            {
                OnPropertyChanged(nameof(ShowNewEffectDamageType));
                if (value is AffinityEffectKind.InflictWeakness or AffinityEffectKind.RemoveImmunity or AffinityEffectKind.ForceNormal)
                {
                    NewEffectIsDebuff = true;
                }
                else if (value is AffinityEffectKind.GrantImmunity or AffinityEffectKind.GrantResistance)
                {
                    NewEffectIsDebuff = false;
                }
            }
        }
    }

    public bool ShowNewEffectDamageType => NewEffectAffinityKind != AffinityEffectKind.None;

    public DamageType NewEffectDamageType
    {
        get => _newEffectDamageType;
        set => SetField(ref _newEffectDamageType, value);
    }

    public string NewEffectTypeDrText
    {
        get => _newEffectTypeDrText;
        set => SetField(ref _newEffectTypeDrText, value);
    }

    public string NewEffectRoundsText
    {
        get => _newEffectRoundsText;
        set => SetField(ref _newEffectRoundsText, value);
    }

    public bool NewEffectIsPermanent
    {
        get => _newEffectIsPermanent;
        set => SetField(ref _newEffectIsPermanent, value);
    }

    public string NewEffectNotes
    {
        get => _newEffectNotes;
        set => SetField(ref _newEffectNotes, value);
    }

    // --- Enemy Roster Actions ---
    public void AddEnemy(Enemy enemy)
    {
        var previousSelection = SelectedEnemy;
        Enemies.Add(enemy);
        SelectedEnemy = enemy;
        NextRoundCommand.RaiseCanExecuteChanged();
        PushUndo($"Add {enemy.Name}", () =>
        {
            Enemies.Remove(enemy);
            NextRoundCommand.RaiseCanExecuteChanged();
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
        AddLog(enemy.Name, "Updated", $"Stats updated ({enemy.CurrentHp}/{enemy.MaxHp} HP | PR {enemy.EffectivePhysicalReduction:0.#}% / ER {enemy.EffectiveElementalReduction:0.#}% / MR {enemy.EffectiveMagicReduction:0.#}%)", "#A855F7");
    }

    public void LoadEncounter(IEnumerable<Enemy> loadedEnemies, string fileName)
    {
        var previousEnemies = Enemies.ToList();
        var previousSelection = SelectedEnemy;
        var previousRound = RoundNumber;

        Enemies.Clear();
        foreach (var enemy in loadedEnemies)
        {
            Enemies.Add(enemy);
        }

        RoundNumber = 1;
        SelectedEnemy = Enemies.Count > 0 ? Enemies[0] : null;
        NextRoundCommand.RaiseCanExecuteChanged();

        PushUndo($"Import {fileName}", () =>
        {
            Enemies.Clear();
            foreach (var e in previousEnemies)
            {
                Enemies.Add(e);
            }
            RoundNumber = previousRound;
            NextRoundCommand.RaiseCanExecuteChanged();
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

    // --- Buff / Debuff & Round Management ---
    private void AddEffectToSelected()
    {
        if (SelectedEnemy is null) return;
        var target = SelectedEnemy;
        var beforeSnap = EnemySnapshot.From(target);

        var prDelta = ParseSignedDouble(NewEffectPrText, -100, 100);
        var erDelta = ParseSignedDouble(NewEffectErText, -100, 100);
        var mrDelta = ParseSignedDouble(NewEffectMrText, -100, 100);
        var typeDrDelta = ParseSignedDouble(NewEffectTypeDrText, -500, 100);
        var rounds = int.TryParse(NewEffectRoundsText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) && r > 0 ? r : 2;
        var hasDamageTypeTarget = NewEffectAffinityKind != AffinityEffectKind.None || typeDrDelta != 0;

        var effect = new EnemyEffect
        {
            IsDebuff = NewEffectIsDebuff,
            RoundsRemaining = rounds,
            IsPermanent = NewEffectIsPermanent,
            SkipNextTick = !NewEffectIsPermanent, // Both buffs and debuffs skip ticking on their 1st active turn
            PhysicalReductionDelta = prDelta,
            ElementalReductionDelta = erDelta,
            MagicReductionDelta = mrDelta,
            TargetDamageType = hasDamageTypeTarget ? NewEffectDamageType : null,
            AffinityEffect = NewEffectAffinityKind,
            SpecificDamageReductionDelta = typeDrDelta,
            Notes = NewEffectNotes.Trim()
        };

        effect.Name = !string.IsNullOrWhiteSpace(NewEffectName)
            ? NewEffectName.Trim()
            : BuildAutoEffectName(effect);

        target.ActiveEffects.Add(effect);

        PushUndo($"Add {effect.KindLabel} '{effect.Name}' on {target.Name}", () =>
        {
            beforeSnap.RestoreTo(target);
            SelectedEnemy = target;
        });

        AddLog(target.Name, effect.IsDebuff ? "Debuff" : "Buff", $"{effect.Name}: {effect.Summary} ({effect.DurationDisplay})", effect.AccentHex);

        // Reset quick-add fields cleanly
        NewEffectName = string.Empty;
        NewEffectPrText = "0";
        NewEffectErText = "0";
        NewEffectMrText = "0";
        NewEffectTypeDrText = "0";
        NewEffectAffinityKind = AffinityEffectKind.None;
        NewEffectNotes = string.Empty;

        UpdateLivePreview();
        ClearEffectsCommand.RaiseCanExecuteChanged();
    }

    private void RemoveEffectFromSelected(object? param)
    {
        if (SelectedEnemy is null || param is not EnemyEffect effect) return;
        var target = SelectedEnemy;
        if (!target.ActiveEffects.Contains(effect)) return;

        var beforeSnap = EnemySnapshot.From(target);
        target.ActiveEffects.Remove(effect);

        PushUndo($"Remove '{effect.Name}' from {target.Name}", () =>
        {
            beforeSnap.RestoreTo(target);
            SelectedEnemy = target;
        });

        AddLog(target.Name, "Cleared", $"Ended '{effect.Name}'.", "#94A3B8");
        UpdateLivePreview();
        ClearEffectsCommand.RaiseCanExecuteChanged();
    }

    private void ClearSelectedEffects()
    {
        if (SelectedEnemy is not { HasActiveEffects: true } target) return;
        var beforeSnap = EnemySnapshot.From(target);
        var count = target.ActiveEffects.Count;
        target.ActiveEffects.Clear();

        PushUndo($"Clear effects on {target.Name}", () =>
        {
            beforeSnap.RestoreTo(target);
            SelectedEnemy = target;
        });

        AddLog(target.Name, "Cleared", $"Cleared {count} active buff(s)/debuff(s).", "#94A3B8");
        UpdateLivePreview();
        ClearEffectsCommand.RaiseCanExecuteChanged();
    }

    private void AdvanceRound()
    {
        if (Enemies.Count == 0) return;

        var prevRound = RoundNumber;
        var snapshots = Enemies.Select(e => (Enemy: e, Snapshot: EnemySnapshot.From(e))).ToList();
        var expiredNotes = new List<string>();

        RoundNumber++;

        foreach (var enemy in Enemies)
        {
            var expired = new List<EnemyEffect>();
            foreach (var ef in enemy.ActiveEffects)
            {
                if (ef.IsPermanent) continue;
                if (ef.SkipNextTick)
                {
                    ef.SkipNextTick = false;
                }
                else
                {
                    ef.RoundsRemaining--;
                    if (ef.RoundsRemaining <= 0)
                    {
                        expired.Add(ef);
                    }
                }
            }

            foreach (var exp in expired)
            {
                enemy.ActiveEffects.Remove(exp);
                expiredNotes.Add($"{enemy.Name}: '{exp.Name}' expired");
            }
        }

        PushUndo($"Advance to Round {RoundNumber}", () =>
        {
            RoundNumber = prevRound;
            foreach (var (enemy, snap) in snapshots)
            {
                snap.RestoreTo(enemy);
            }
        });

        var details = expiredNotes.Count > 0
            ? string.Join(" · ", expiredNotes)
            : "Ticked all temporary buffs & debuffs.";
        AddLog("Encounter", $"Round {RoundNumber}", details, "#6366F1");
        UpdateLivePreview();
        ClearEffectsCommand.RaiseCanExecuteChanged();
    }

    private static string BuildAutoEffectName(EnemyEffect ef)
    {
        if (ef.TargetDamageType.HasValue)
        {
            var tName = DamageCatalog.GetInfo(ef.TargetDamageType.Value).Name;
            if (ef.AffinityEffect != AffinityEffectKind.None)
            {
                return ef.AffinityEffect switch
                {
                    AffinityEffectKind.GrantImmunity => $"{tName} Immunity",
                    AffinityEffectKind.GrantResistance => $"{tName} Resistance",
                    AffinityEffectKind.InflictWeakness => $"{tName} Weakness",
                    AffinityEffectKind.RemoveImmunity => $"Strip {tName} Immunity",
                    AffinityEffectKind.ForceNormal => $"Neutralize {tName}",
                    _ => $"{tName} Effect"
                };
            }
            if (ef.SpecificDamageReductionDelta != 0)
            {
                return ef.SpecificDamageReductionDelta > 0
                    ? $"{tName} -{ef.SpecificDamageReductionDelta:0.#}% Dmg"
                    : $"{tName} +{Math.Abs(ef.SpecificDamageReductionDelta):0.#}% Dmg";
            }
        }

        var armorParts = new List<string>();
        if (ef.PhysicalReductionDelta != 0) armorParts.Add($"{(ef.PhysicalReductionDelta > 0 ? "+" : "")}{ef.PhysicalReductionDelta:0.#}% PR");
        if (ef.ElementalReductionDelta != 0) armorParts.Add($"{(ef.ElementalReductionDelta > 0 ? "+" : "")}{ef.ElementalReductionDelta:0.#}% ER");
        if (ef.MagicReductionDelta != 0) armorParts.Add($"{(ef.MagicReductionDelta > 0 ? "+" : "")}{ef.MagicReductionDelta:0.#}% MR");
        if (armorParts.Count > 0) return string.Join(" / ", armorParts);

        return ef.IsDebuff ? "Status Debuff" : "Status Buff";
    }

    private static double ParseSignedDouble(string text, double min = -100, double max = 100)
    {
        var clean = (text ?? string.Empty).Trim().TrimEnd('%').Replace(',', '.');
        return double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out var val)
            ? Math.Clamp(val, min, max)
            : 0;
    }

    // --- Damage, Heal, Set HP/Shield, Reset, Duplicate, Remove ---
    private double GetGeneralModifierPercent() =>
        ParseSignedDouble(DamageModifierPercentText, -1000, 1000);

    private double GetArmorPenetrationPercent() =>
        ParseSignedDouble(ArmorPenetrationPercentText, 0, 100);

    private bool TryGetPositiveAmount(out int amount) =>
        int.TryParse(DamageAmountText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) && amount > 0;

    private bool TryGetNonNegativeHp(out int hp) =>
        int.TryParse(SetHpText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out hp) && hp >= 0;

    private bool TryGetNonNegativeShield(out int shield) =>
        int.TryParse(SetShieldText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out shield) && shield >= 0;

    private bool CanApplyDamage() => SelectedEnemy is not null && TryGetPositiveAmount(out _);
    private bool CanHealEnemy() => SelectedEnemy is not null && TryGetPositiveAmount(out _);
    private bool CanSetEnemyHp() => SelectedEnemy is not null && TryGetNonNegativeHp(out _);
    private bool CanSetEnemyShield() => SelectedEnemy is not null && TryGetNonNegativeShield(out _);

    private void ApplyDamage()
    {
        if (SelectedEnemy is null || !TryGetPositiveAmount(out var rawAmount))
        {
            return;
        }

        var target = SelectedEnemy;
        var previousHp = target.CurrentHp;
        var previousShield = target.ShieldHp;
        var result = DamageCalculator.Calculate(
            target,
            rawAmount,
            SelectedDamageType.Type,
            GetGeneralModifierPercent(),
            SelectedDefenseModifier,
            GetArmorPenetrationPercent(),
            IsUnmitigatedDamage);
        target.ApplyDamage(result.FinalDamage);

        PushUndo($"-{result.FinalDamage} dmg on {target.Name}", () =>
        {
            target.CurrentHp = previousHp;
            target.ShieldHp = previousShield;
            SelectedEnemy = target;
        });

        var shieldSuffix = target.HasShield ? $" +{target.ShieldHp} Shield" : string.Empty;
        var statusSuffix = target.IsDefeated ? " [DEFEATED]" : $" ({target.CurrentHp}/{target.MaxHp} HP{shieldSuffix})";
        AddLog(
            target.Name,
            result.ShieldAbsorbed > 0 ? $"-{result.FinalDamage} dmg" : $"-{result.FinalDamage} HP",
            $"{result.Breakdown}{statusSuffix}",
            result.DamageInfo.AccentHex);

        DamageAmountText = string.Empty;
        DamageModifierPercentText = string.Empty;
        ArmorPenetrationPercentText = string.Empty;
        SelectedDefenseModifier = DefenseSaveModifier.None;
        IsUnmitigatedDamage = false;
        UpdateLivePreview();
    }

    private void SetSelectedEnemyHp()
    {
        if (SelectedEnemy is null || !TryGetNonNegativeHp(out var requestedHp))
        {
            return;
        }

        var target = SelectedEnemy;
        var previousHp = target.CurrentHp;
        var clampedHp = Math.Clamp(requestedHp, 0, target.MaxHp);
        target.CurrentHp = clampedHp;

        if (clampedHp != previousHp)
        {
            PushUndo($"Set HP to {clampedHp} on {target.Name}", () =>
            {
                target.CurrentHp = previousHp;
                SelectedEnemy = target;
            });

            var statusSuffix = target.IsDefeated ? " [DEFEATED]" : string.Empty;
            AddLog(
                target.Name,
                "Set HP",
                $"HP set from {previousHp} to {target.CurrentHp}/{target.MaxHp}{statusSuffix}",
                "#38BDF8");
        }

        SetHpText = string.Empty;
    }

    private void SetSelectedEnemyShield()
    {
        if (SelectedEnemy is null || !TryGetNonNegativeShield(out var requestedShield))
        {
            return;
        }

        var target = SelectedEnemy;
        var previousShield = target.ShieldHp;
        target.ShieldHp = requestedShield;

        if (requestedShield != previousShield)
        {
            PushUndo($"Set Shield to {requestedShield} on {target.Name}", () =>
            {
                target.ShieldHp = previousShield;
                SelectedEnemy = target;
            });

            AddLog(
                target.Name,
                "Shield",
                $"Shield / Temp HP set from {previousShield} to {target.ShieldHp}",
                "#38BDF8");
        }

        SetShieldText = string.Empty;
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
        NextRoundCommand.RaiseCanExecuteChanged();
        PushUndo($"Remove {target.Name}", () =>
        {
            var insertAt = Math.Clamp(index, 0, Enemies.Count);
            Enemies.Insert(insertAt, target);
            NextRoundCommand.RaiseCanExecuteChanged();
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
        NextRoundCommand.RaiseCanExecuteChanged();
        PushUndo($"Duplicate {source.Name}", () =>
        {
            Enemies.Remove(copy);
            NextRoundCommand.RaiseCanExecuteChanged();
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
        ClearEffectsCommand.RaiseCanExecuteChanged();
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
        ClearEffectsCommand.RaiseCanExecuteChanged();
    }

    private void UpdateLivePreview()
    {
        if (SelectedEnemy is not null && TryGetPositiveAmount(out var rawAmount))
        {
            LivePreview = DamageCalculator.Calculate(
                SelectedEnemy,
                rawAmount,
                SelectedDamageType.Type,
                GetGeneralModifierPercent(),
                SelectedDefenseModifier,
                GetArmorPenetrationPercent(),
                IsUnmitigatedDamage);
        }
        else
        {
            LivePreview = null;
        }

        ApplyDamageCommand.RaiseCanExecuteChanged();
        HealEnemyCommand.RaiseCanExecuteChanged();
        SetEnemyHpCommand.RaiseCanExecuteChanged();
        SetEnemyShieldCommand.RaiseCanExecuteChanged();
        ResetEnemyHpCommand.RaiseCanExecuteChanged();
        AddEffectCommand.RaiseCanExecuteChanged();
        ClearEffectsCommand.RaiseCanExecuteChanged();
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
