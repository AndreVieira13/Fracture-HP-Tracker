using System.Windows;
using RPGHPTracker.Models;
using RPGHPTracker.ViewModels;

namespace RPGHPTracker.Views;

public partial class EnemyEditorWindow : Window
{
    private readonly EnemyEditorViewModel _viewModel;
    private readonly Enemy? _editingEnemy;

    public EnemyEditorWindow(Enemy? existingEnemy = null)
    {
        InitializeComponent();
        _editingEnemy = existingEnemy;
        _viewModel = new EnemyEditorViewModel(existingEnemy);
        DataContext = _viewModel;

        Loaded += (_, _) =>
        {
            NameTextBox.Focus();
            NameTextBox.SelectAll();
        };
    }

    public Enemy? ResultEnemy { get; private set; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (_editingEnemy is not null)
        {
            if (!_viewModel.ApplyTo(_editingEnemy)) return;
            ResultEnemy = _editingEnemy;
        }
        else
        {
            var created = _viewModel.BuildEnemy();
            if (created is null) return;
            ResultEnemy = created;
        }

        DialogResult = true;
        Close();
    }
}
