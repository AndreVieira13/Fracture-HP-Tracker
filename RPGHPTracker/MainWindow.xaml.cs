using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using RPGHPTracker.Models;
using RPGHPTracker.ViewModels;
using RPGHPTracker.Views;

namespace RPGHPTracker;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    private void OnAddEnemyClick(object sender, RoutedEventArgs e)
    {
        var dialog = new EnemyEditorWindow { Owner = this };
        if (dialog.ShowDialog() == true && dialog.ResultEnemy is not null)
        {
            _viewModel.AddEnemy(dialog.ResultEnemy);
        }
    }

    private void OnEditEnemyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Enemy enemy })
        {
            OpenEditorFor(enemy);
        }
    }

    private void OnEditSelectedEnemyClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedEnemy is not null)
        {
            OpenEditorFor(_viewModel.SelectedEnemy);
        }
    }

    private void OpenEditorFor(Enemy enemy)
    {
        var beforeSnapshot = EnemySnapshot.From(enemy);
        var dialog = new EnemyEditorWindow(enemy) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.NotifyEnemyEdited(enemy, beforeSnapshot);
        }
    }

    private void OnDamageInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.ApplyDamageCommand.CanExecute(null))
        {
            _viewModel.ApplyDamageCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnSetHpInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.SetEnemyHpCommand.CanExecute(null))
        {
            _viewModel.SetEnemyHpCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnSetShieldInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.SetEnemyShieldCommand.CanExecute(null))
        {
            _viewModel.SetEnemyShieldCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnExportEncounterClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Encounter to JSON",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json",
            FileName = $"encounter-{DateTime.Now:yyyyMMdd-HHmm}.json"
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            EncounterStorage.ExportToFile(dialog.FileName, _viewModel.Enemies);
            _viewModel.LogExport(Path.GetFileName(dialog.FileName));
            MessageBox.Show(
                this,
                $"Exported {_viewModel.Enemies.Count} enemy(s) to:\n{dialog.FileName}",
                "Encounter Exported",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Could not export encounter:\n{ex.Message}",
                "Export Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OnImportEncounterClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import Encounter from JSON",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var enemies = EncounterStorage.ImportFromFile(dialog.FileName);
            _viewModel.LoadEncounter(enemies, Path.GetFileName(dialog.FileName));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Could not import encounter:\n{ex.Message}",
                "Import Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
