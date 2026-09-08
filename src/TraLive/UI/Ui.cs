using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace TraLive.UI;

internal static class Ui
{
    public static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    public static TextBlock Text(string value, double size = 14, string color = "#17202E", Thickness? margin = null) => new() { Text = value, FontSize = size, Foreground = Brush(color), Margin = margin ?? new(), TextWrapping = TextWrapping.Wrap };
    public static TextBlock Bound(string property, double size = 14, string color = "#17202E") { var t = Text("", size, color); t.SetBinding(TextBlock.TextProperty, new Binding(property)); return t; }
    public static Border Card(UIElement child) => new() { Background = Brushes.White, BorderBrush = Brush("#E2E7EF"), BorderThickness = new(1), CornerRadius = new(10), Padding = new(22), Margin = new(0, 0, 0, 18), Child = child };
    public static Button Button(string label, Action action, bool primary = false)
    {
        var b = new Button { Content = label, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 8, 0) };
        if (primary) { b.Background = Brush("#2563EB"); b.Foreground = Brushes.White; }
        AutomationProperties.SetName(b, label); b.Click += (_, _) => action(); return b;
    }
    public static Button Command(string label, ICommand command, bool primary = false) { var b = Button(label, () => { }, primary); b.Command = command; return b; }
    public static Binding Setting(string property) => new("Settings." + property) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, ValidatesOnExceptions = true };
    public static StackPanel Field(string label, UIElement control)
    { var stack = new StackPanel { Margin = new(0, 0, 0, 14) }; stack.Children.Add(Text(label, 12, "#617087", new(0, 0, 0, 7))); stack.Children.Add(control); if (control is DependencyObject d) AutomationProperties.SetName(d, label); return stack; }
    public static ComboBox Combo(string property, System.Collections.IEnumerable items, bool choices = false, bool setting = true)
    {
        var combo = new ComboBox { ItemsSource = items };
        var binding = setting ? Setting(property) : new Binding(property) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged };
        if (choices) { combo.DisplayMemberPath = "Name"; combo.SelectedValuePath = "Code"; combo.SetBinding(ComboBox.SelectedValueProperty, binding); } else combo.SetBinding(ComboBox.SelectedItemProperty, binding);
        return combo;
    }
    public static TextBox Input(string property) { var input = new TextBox(); input.SetBinding(TextBox.TextProperty, Setting(property)); return input; }
    public static CheckBox Toggle(string label, string property) { var t = new CheckBox { Content = new TextBlock { Text = label } }; t.SetBinding(CheckBox.IsCheckedProperty, Setting(property)); return t; }
    public static void EnableWhenIdle(UIElement element) => BindingOperations.SetBinding(element, UIElement.IsEnabledProperty, new Binding(nameof(MainViewModel.CanConfigure)));
    public static void VisibleWhen(UIElement element, string property) => BindingOperations.SetBinding(element, UIElement.VisibilityProperty, new Binding(property) { Converter = new BooleanToVisibilityConverter() });
    public static Grid TwoColumns(UIElement first, UIElement second)
    {
        var grid = new Grid(); grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new() { Width = new(16) }); grid.ColumnDefinitions.Add(new());
        grid.Children.Add(first); Grid.SetColumn(second, 2); grid.Children.Add(second); return grid;
    }
}
