using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using TraLive.Infrastructure;

namespace TraLive.UI;

public sealed class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly DockPanel _root = new();
    private ContentControl _page = new();
    private string _current = "Translate";
    private readonly Dictionary<string, Button> _tabs = new();
    private System.Windows.Forms.NotifyIcon? _tray;
    private GlobalHotkeys? _hotkeys;
    private FloatingControls? _mini;
    private bool _exiting;
    private Localization L => _vm.L;
    public MainWindow(MainViewModel vm)
    {
        _vm = vm; DataContext = vm; Style = (Style)FindResource(typeof(Window));
        Title = "TraLive"; Width = 860; Height = 820; MinWidth = 740; MinHeight = 640; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = _root; _root.Margin = new(32, 24, 32, 20);
        _vm.RebuildRequested += Build; _vm.SettingsApplied += ApplySystemSettings;
        SourceInitialized += (_, _) =>
        {
            _hotkeys = new(this); _hotkeys.Pressed += id => { if (id == 1) { if (_vm.IsRunning) _ = _vm.StopAsync(); else _ = _vm.StartAsync(); } else _ = _vm.SelectAsync(); };
            try { _hotkeys.Configure(vm.Settings.ToggleHotkey, vm.Settings.RegionHotkey); } catch (ServiceException ex) { vm.SetStatus(ex.Code); }
            SetupTray();
        };
        Loaded += (_, _) =>
        {
            _mini ??= new FloatingControls(vm, OpenMain, () => _ = ExitAsync());
            if (!_vm.Settings.WelcomeCompleted) ShowWelcome();
            UpdateMini(); _ = _vm.EstimateSizeAsync();
        };
        _vm.SelectingRegion += selecting => { if (selecting) _mini?.Hide(); else UpdateMini(); };
        Closing += async (_, e) =>
        {
            if (_exiting) return; e.Cancel = true;
            if (_vm.Settings.MinimizeToTray && _vm.Settings.WelcomeCompleted) { Hide(); UpdateMini(); }
            else await ExitAsync();
        };
        Build();
    }
    private void Build()
    {
        FlowDirection = L.Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _root.Children.Clear(); _tabs.Clear();
        var header = new DockPanel { Margin = new(0, 0, 0, 28) };
        var miniButton = Ui.Button(L["Mini"], () => { _vm.Settings.ShowFloatingMenu = true; _vm.Save(false); UpdateMini(); Hide(); }); miniButton.ToolTip = L["MiniHint"];
        DockPanel.SetDock(miniButton, Dock.Right); header.Children.Add(miniButton);
        var brand = Ui.Text("TraLive", 23); brand.FontWeight = FontWeights.SemiBold; header.Children.Add(brand); DockPanel.SetDock(header, Dock.Top); _root.Children.Add(header);
        var tabs = new WrapPanel { Margin = new(0, 0, 0, 22) };
        foreach (var name in new[] { "Translate", "Languages", "Settings" }) { var button = Ui.Button(L[name], () => Navigate(name)); _tabs[name] = button; tabs.Children.Add(button); }
        DockPanel.SetDock(tabs, Dock.Top); _root.Children.Add(tabs);
        var footer = new DockPanel { Margin = new(0, 18, 0, 0) };
        var exit = Ui.Button(L["Exit"], () => _ = ExitAsync()); exit.Padding = new(10, 5, 10, 5); exit.Background = Brushes.Transparent; DockPanel.SetDock(exit, Dock.Right); footer.Children.Add(exit);
        footer.Children.Add(Ui.Bound(nameof(MainViewModel.Status), 12, "#52647D")); DockPanel.SetDock(footer, Dock.Bottom); _root.Children.Add(footer);
        _page = new ContentControl(); _root.Children.Add(new ScrollViewer { Content = _page, Padding = new(0, 0, 10, 0) }); Navigate(_current); UpdateMini(); if (_tray is not null) SetupTray();
    }
    private void Navigate(string page)
    {
        _current = page;
        foreach (var tab in _tabs) { tab.Value.Background = Ui.Brush(tab.Key == page ? "#DFEAFE" : "#F7F8FA"); tab.Value.Foreground = Ui.Brush(tab.Key == page ? "#1D4ED8" : "#617087"); }
        _page.Content = page switch { "Translate" => TranslationPage(), "Languages" => new LanguagesView(_vm), _ => new SettingsView(_vm) };
    }
    private UIElement TranslationPage()
    {
        var page = new StackPanel(); var title = Ui.Text(L["Headline"], 30); title.FontWeight = FontWeights.SemiBold; page.Children.Add(title);
        page.Children.Add(Ui.Text(L["Subtitle"], 14, "#617087", new(0, 8, 0, 24)));
        var game = new Expander { Header = L["GameMode"], Margin = new(0, 0, 0, 18) };
        var gameContent = new StackPanel { Margin = new(0, 10, 0, 0) }; gameContent.Children.Add(Ui.Text(L["GameHint"], 12, "#617087"));
        var preset = Ui.Button(L["GamePreset"], _vm.ApplyGamePreset); preset.Margin = new(0, 10, 0, 0); preset.HorizontalAlignment = HorizontalAlignment.Left; Ui.EnableWhenIdle(preset); gameContent.Children.Add(preset); game.Content = gameContent; page.Children.Add(game);
        var languages = new StackPanel(); var choices = Ui.TwoColumns(Ui.Field(L["From"], Ui.Combo(nameof(MainViewModel.SourceLanguage), _vm.TranslationLanguages, true, false)), Ui.Field(L["To"], Ui.Combo(nameof(MainViewModel.TargetLanguage), _vm.TranslationLanguages, true, false)));
        Ui.EnableWhenIdle(choices); languages.Children.Add(choices); languages.Children.Add(Ui.Bound(nameof(MainViewModel.PairStatus), 13, "#52647D"));
        var pivot = Ui.Text(L["ViaEnglish"], 12, "#617087", new(0, 8, 0, 0)); Ui.VisibleWhen(pivot, nameof(MainViewModel.UsesPivot)); languages.Children.Add(pivot);
        var actions = new WrapPanel { Margin = new(0, 14, 0, 0) }; actions.Children.Add(Ui.Command(L["Download"], _vm.DownloadCommand)); var size = Ui.Bound(nameof(MainViewModel.DownloadSize), 12, "#617087"); size.VerticalAlignment = VerticalAlignment.Center; actions.Children.Add(size); languages.Children.Add(actions);
        languages.Children.Add(DownloadProgress()); page.Children.Add(Ui.Card(languages));
        var area = new DockPanel(); var select = Ui.Command(L["SelectRegion"], _vm.SelectCommand); DockPanel.SetDock(select, Dock.Right); area.Children.Add(select);
        var areaText = new StackPanel(); areaText.Children.Add(Ui.Text(L["Region"], 12, "#617087", new(0, 0, 0, 7))); areaText.Children.Add(Ui.Bound(nameof(MainViewModel.RegionLabel))); area.Children.Add(areaText); page.Children.Add(Ui.Card(area));
        var ocr = new StackPanel { Margin = new(0, 0, 0, 16) }; ocr.Children.Add(Ui.Bound(nameof(MainViewModel.OcrLabel), 12, "#617087"));
        var openOcr = Ui.Button(L["OcrSettings"], () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true })); openOcr.HorizontalAlignment = HorizontalAlignment.Left; openOcr.Margin = new(0, 8, 0, 0);
        openOcr.SetBinding(VisibilityProperty, new Binding(nameof(MainViewModel.OcrReady)) { Converter = new InverseVisibilityConverter() }); ocr.Children.Add(openOcr); page.Children.Add(ocr);
        var startStop = new WrapPanel { Margin = new(0, 0, 0, 22) }; startStop.Children.Add(Ui.Command(L["Start"], _vm.StartCommand, true)); startStop.Children.Add(Ui.Command(L["Stop"], _vm.StopCommand)); page.Children.Add(startStop);
        var result = new StackPanel(); result.Children.Add(Ui.Text(L["Translation"], 12, "#617087", new(0, 0, 0, 12))); result.Children.Add(Ui.Bound(nameof(MainViewModel.Translated), 21)); var original = Ui.Bound(nameof(MainViewModel.Original), 12, "#617087"); original.Margin = new(0, 12, 0, 0); result.Children.Add(original); page.Children.Add(Ui.Card(result));
        page.Children.Add(Ui.Text(L["Privacy"], 12, "#718096")); return page;
    }
    public static FrameworkElement Progress(MainViewModel vm)
    {
        var stack = new StackPanel { Margin = new(0, 14, 0, 0), DataContext = vm }; Ui.VisibleWhen(stack, nameof(MainViewModel.IsBusy));
        stack.Children.Add(Ui.Bound(nameof(MainViewModel.DownloadLabel), 12, "#617087")); var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 4, Margin = new(0, 8, 0, 10), Foreground = Ui.Brush("#2563EB") }; bar.SetBinding(ProgressBar.ValueProperty, new Binding(nameof(MainViewModel.DownloadPercent)) { Mode = BindingMode.OneWay }); stack.Children.Add(bar);
        var cancel = Ui.Command(vm.L["Cancel"], vm.CancelCommand); cancel.HorizontalAlignment = HorizontalAlignment.Left; stack.Children.Add(cancel); return stack;
    }
    private FrameworkElement DownloadProgress() => Progress(_vm);
    private void ShowWelcome()
    {
        var welcome = new Window { Owner = this, Title = "TraLive", Width = 510, Height = 390, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, Style = (Style)FindResource(typeof(Window)) };
        var panel = new StackPanel { Margin = new(32) }; var title = Ui.Text(L["Welcome"], 27); title.FontWeight = FontWeights.SemiBold; var hint = Ui.Text(L["WelcomeHint"], 14, "#617087", new(0, 14, 0, 26)); panel.Children.Add(title); panel.Children.Add(hint);
        var choices = new ComboBox { ItemsSource = Localization.Languages, DisplayMemberPath = "Name", SelectedValuePath = "Code", SelectedValue = _vm.Settings.UiLanguage, Margin = new(0, 0, 0, 28) }; panel.Children.Add(choices);
        var next = Ui.Button(L["Continue"], () => { _vm.Settings.WelcomeCompleted = true; if (_vm.Save()) welcome.DialogResult = true; }, true); next.HorizontalAlignment = HorizontalAlignment.Right; panel.Children.Add(next);
        choices.SelectionChanged += (_, _) => { _vm.Settings.UiLanguage = choices.SelectedValue as string ?? "en"; L.Language = _vm.Settings.UiLanguage; title.Text = L["Welcome"]; hint.Text = L["WelcomeHint"]; next.Content = L["Continue"]; panel.FlowDirection = L.Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; };
        welcome.Content = panel; welcome.ShowDialog(); Build();
    }
    private void UpdateMini() { if (_mini is null) return; _mini.Rebuild(); if (_vm.Settings.ShowFloatingMenu && _vm.Settings.WelcomeCompleted) _mini.Show(); else _mini.Hide(); }
    public void OpenMain() { Show(); WindowState = WindowState.Normal; Activate(); }
    private void ApplySystemSettings()
    {
        var previous = new SettingsStore().Load();
        if (previous.ToggleHotkey != _vm.Settings.ToggleHotkey || previous.RegionHotkey != _vm.Settings.RegionHotkey)
        {
            try { _hotkeys?.Configure(_vm.Settings.ToggleHotkey, _vm.Settings.RegionHotkey); }
            catch { try { _hotkeys?.Configure(previous.ToggleHotkey, previous.RegionHotkey); } catch (ServiceException) { } throw; }
        }
        if (previous.StartWithWindows != _vm.Settings.StartWithWindows)
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (_vm.Settings.StartWithWindows) key.SetValue("TraLive", "\"" + Environment.ProcessPath + "\""); else key.DeleteValue("TraLive", false);
        }
    }
    private void SetupTray()
    {
        _tray ??= new System.Windows.Forms.NotifyIcon { Text = "TraLive", Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application, Visible = true };
        _tray.ContextMenuStrip?.Dispose(); var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(L["Open"], null, (_, _) => OpenMain()); menu.Items.Add(L["Start"], null, (_, _) => _ = _vm.StartAsync()); menu.Items.Add(L["Stop"], null, (_, _) => _ = _vm.StopAsync()); menu.Items.Add(L["SelectRegion"], null, (_, _) => _ = _vm.SelectAsync()); menu.Items.Add(new System.Windows.Forms.ToolStripSeparator()); menu.Items.Add(L["Exit"], null, async (_, _) => await ExitAsync());
        _tray.ContextMenuStrip = menu; _tray.DoubleClick -= OpenTray; _tray.DoubleClick += OpenTray;
    }
    private void OpenTray(object? sender, EventArgs e) => OpenMain();
    private async Task ExitAsync()
    {
        if (_exiting) return; _exiting = true; await _vm.ShutdownAsync(); _hotkeys?.Dispose(); _tray?.Dispose(); _mini?.Close(); System.Windows.Application.Current.Shutdown();
    }
}
internal sealed class InverseVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
}
