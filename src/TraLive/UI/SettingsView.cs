using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace TraLive.UI;

internal sealed class SettingsView : StackPanel
{
    public SettingsView(MainViewModel vm)
    {
        DataContext = vm; var l = vm.L;
        Children.Add(Ui.Text(l["Settings"], 28));
        var form = new StackPanel { Margin = new(0, 22, 0, 0) }; Ui.EnableWhenIdle(form);
        form.Children.Add(Ui.Field(l["AppLanguage"], Ui.Combo("UiLanguage", Localization.Languages, true)));
        form.Children.Add(Ui.Toggle(l["ShowMini"], "ShowFloatingMenu"));
        form.Children.Add(Ui.Toggle(l["TrayOption"], "MinimizeToTray"));
        form.Children.Add(Ui.Toggle(l["Startup"], "StartWithWindows"));
        var overlay = new StackPanel();
        overlay.Children.Add(Ui.Field(l["Font"], Ui.Combo("FontFamily", Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(f => f))));
        overlay.Children.Add(Ui.TwoColumns(Ui.Field(l["FontSize"], Ui.Input("FontSize")), Ui.Field(l["MaxWidth"], Ui.Input("MaxWidth"))));
        overlay.Children.Add(Ui.TwoColumns(Ui.Field(l["TextColor"], Ui.Input("TextColor")), Ui.Field(l["Background"], Ui.Input("BackgroundColor"))));
        overlay.Children.Add(Ui.TwoColumns(Ui.Field(l["Padding"], Ui.Input("Padding")), Ui.Field(l["Corners"], Ui.Input("CornerRadius"))));
        var opacity = new Slider { Minimum = .1, Maximum = 1, TickFrequency = .05 }; opacity.SetBinding(Slider.ValueProperty, Ui.Setting("BackgroundOpacity")); overlay.Children.Add(Ui.Field(l["Opacity"], opacity));
        overlay.Children.Add(Ui.Field(l["Alignment"], Ui.Combo("Alignment", new[] { new LanguageChoice("Left", l["Left"]), new LanguageChoice("Center", l["Center"]), new LanguageChoice("Right", l["Right"]) }, true)));
        var position = new ComboBox { ItemsSource = new[] { new { Value = OverlayPosition.SubtitleRelative, Name = l["Relative"] }, new { Value = OverlayPosition.Fixed, Name = l["Fixed"] } }, DisplayMemberPath = "Name", SelectedValuePath = "Value" }; position.SetBinding(ComboBox.SelectedValueProperty, Ui.Setting("Position")); overlay.Children.Add(Ui.Field(l["Position"], position));
        overlay.Children.Add(Ui.Text(l["PositionHint"], 12, "#617087", new(0, 0, 0, 12)));
        overlay.Children.Add(Ui.Button(l["PositionOverlay"], () => { if (!vm.Save(false)) return; var point = OverlayWindow.PositionPreview(vm.Settings, l); if (point is { } p) { vm.Settings.FixedX = p.X; vm.Settings.FixedY = p.Y; vm.Settings.Position = OverlayPosition.Fixed; vm.Save(); } }));
        AddSection(form, l["Overlay"], overlay);
        var performance = new StackPanel(); performance.Children.Add(Ui.Field(l["Interval"], Ui.Input("IntervalMs")));
        performance.Children.Add(Ui.Field(l["SubtitleSettle"], Ui.Input("SubtitleSettleMs")));
        performance.Children.Add(Ui.Field(l["SubtitleHold"], Ui.Input("SubtitleHoldMs")));
        var modes = new ComboBox { ItemsSource = Enum.GetValues<ProcessingMode>().Select(m => new { Value = m, Name = l[m.ToString()] }), DisplayMemberPath = "Name", SelectedValuePath = "Value" }; modes.SetBinding(ComboBox.SelectedValueProperty, Ui.Setting("ProcessingMode")); performance.Children.Add(Ui.Field(l["Mode"], modes));
        performance.Children.Add(Ui.Toggle(l["CacheEnabled"], "CacheEnabled")); performance.Children.Add(Ui.Field(l["Capacity"], Ui.Input("CacheCapacity"))); performance.Children.Add(Ui.Button(l["ClearCache"], () => { vm.Cache.Clear(); vm.SetStatus("Saved"); })); AddSection(form, l["Performance"], performance);
        var general = new StackPanel(); general.Children.Add(Ui.Toggle(l["HistoryEnabled"], "HistoryEnabled")); general.Children.Add(Ui.Button(l["ClearHistory"], vm.ClearHistory)); general.Children.Add(Ui.Toggle(l["Logging"], "LoggingEnabled")); general.Children.Add(Ui.Field(l["ToggleKey"], Ui.Input("ToggleHotkey"))); general.Children.Add(Ui.Field(l["SelectRegion"], Ui.Input("RegionHotkey"))); general.Children.Add(Ui.Text(l["HotkeyHint"], 12, "#617087")); AddSection(form, l["General"], general);
        var test = new StackPanel(); var input = new TextBox { Text = vm.TestText, Margin = new(0, 0, 0, 12) }; input.TextChanged += (_, _) => vm.TestText = input.Text; test.Children.Add(input); test.Children.Add(Ui.Button(l["Test"], async () => await vm.TestAsync())); test.Children.Add(Ui.Bound(nameof(MainViewModel.Translated))); AddSection(form, l["Test"], test);
        var save = Ui.Button(l["Save"], () => vm.Save(), true); save.Margin = new(0, 20, 0, 0); save.HorizontalAlignment = HorizontalAlignment.Right; form.Children.Add(save); Children.Add(form); Children.Add(MainWindow.Progress(vm));
    }
    private static void AddSection(Panel parent, string title, UIElement child) => parent.Children.Add(new Expander { Header = title, Content = new Border { Child = child, Padding = new(0, 18, 0, 10) }, Margin = new(0, 20, 0, 0) });
}
