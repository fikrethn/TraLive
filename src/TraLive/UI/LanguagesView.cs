using System.Windows;
using System.Windows.Controls;

namespace TraLive.UI;

internal sealed class LanguagesView : StackPanel
{
    private readonly MainViewModel _vm;
    private readonly StackPanel _installed = new();
    public LanguagesView(MainViewModel vm)
    {
        _vm = vm; DataContext = vm;
        Children.Add(Ui.Text(vm.L["Languages"], 28));
        var hint = Ui.Text(vm.L["LanguageHint"], 14, "#617087", new(0, 12, 0, 22)); hint.TextWrapping = TextWrapping.Wrap; Children.Add(hint);
        var refresh = Ui.Button(vm.L["Refresh"], async () => await vm.RefreshCatalogAsync()); Ui.EnableWhenIdle(refresh); refresh.HorizontalAlignment = HorizontalAlignment.Left; Children.Add(refresh);
        Children.Add(MainWindow.Progress(vm));
        var storage = Ui.Bound(nameof(MainViewModel.StorageLabel)); storage.Margin = new(0, 20, 0, 20); Children.Add(storage); Children.Add(_installed);
        Loaded += (_, _) => { vm.PropertyChanged += Changed; Populate(); };
        Unloaded += (_, _) => vm.PropertyChanged -= Changed;
    }
    private void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e) { if (!_vm.IsBusy) Populate(); }
    private void Populate()
    {
        _installed.Children.Clear();
        if (_vm.InstalledModels.Count == 0) { _installed.Children.Add(Ui.Text(_vm.L["EmptyModels"], 14, "#617087")); return; }
        foreach (var model in _vm.InstalledModels)
        {
            var content = new StackPanel(); content.Children.Add(Ui.Text(model.Name, 18));
            content.Children.Add(Ui.Text($"{model.Id.Replace("_", " → ")} · v{model.Version} · {MainViewModel.FormatBytes(model.Bytes)}", 12, "#617087", new(0, 8, 0, 16)));
            var actions = new WrapPanel();
            actions.Children.Add(Ui.Button(_vm.L["Rename"], () => Rename(model.Id, model.Name)));
            actions.Children.Add(Ui.Button(_vm.L["Update"], async () => await _vm.ReinstallAsync(model.Id)));
            actions.Children.Add(Ui.Button(_vm.L["Delete"], async () => await _vm.DeleteAsync(model.Id)));
            Ui.EnableWhenIdle(actions); content.Children.Add(actions); _installed.Children.Add(Ui.Card(content));
        }
    }
    private void Rename(string id, string name)
    {
        var dialog = new Window { Owner = Window.GetWindow(this), Title = _vm.L["Rename"], Width = 460, Height = 220, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Style = (Style)FindResource(typeof(Window)) };
        var panel = new StackPanel { Margin = new(24) }; var input = new TextBox { Text = name, MaxLength = 80, Margin = new(0, 0, 0, 20) }; panel.Children.Add(input);
        var save = Ui.Button(_vm.L["Save"], () => { if (!string.IsNullOrWhiteSpace(input.Text)) { _vm.Rename(id, input.Text); dialog.DialogResult = true; } }, true); save.HorizontalAlignment = HorizontalAlignment.Right; panel.Children.Add(save); dialog.Content = panel; dialog.ShowDialog();
    }
}
