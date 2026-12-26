using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace EriMixer;

// Compile the actual shared selector implementation in a minimal WPF host.
public partial class MainWindow : Window
{
    private bool popupMode = false, changingMode = false, configuringHotkey = false;
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        ThemeManager.Initialize();
        int passed = 0;
        void Check(bool value, string label) { if (!value) throw new Exception(label); Console.WriteLine("PASS " + label); passed++; }
        var owner = new MainWindow { Width = 320, Height = 200, Opacity = 0, ShowInTaskbar = false };
        var anchor = new Button { Content = "Test" };
        owner.Content = anchor;
        owner.Show();
        foreach (var theme in Enum.GetValues<MixerTheme>())
        {
            Check(ThemeManager.TrySelect(theme, out _), theme + " saves in isolated preview settings");
            var popup = owner.CreateSelectorPopup(anchor, PlacementMode.Bottom, 260, out var options);
            var first = owner.CreateSelectorOption("Default (System)", true, _ => { });
            var second = owner.CreateSelectorOption("Output", false, _ => { SetSelectorOptionState(first, false); SetSelectorOptionState(secondOption!, true); });
            secondOption = second;
            options.Children.Add(first); options.Children.Add(second);
            first.ApplyTemplate(); second.ApplyTemplate();
            Check(first.Background is SolidColorBrush && second.Background is SolidColorBrush, theme + " resolves menu brushes");
            var triggers = first.Template.Triggers.OfType<Trigger>().ToArray();
            Check(triggers.Any(t => t.Property == IsMouseOverProperty && t.Setters.OfType<Setter>().Any(s => s.TargetName == "Surface" && s.Property == Border.BackgroundProperty)), theme + " hover covers full option surface");
            second.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(popup.IsOpen && !popup.StaysOpen, theme + " selection keeps menu open; outside-click capture enabled");
            var firstParts = ((Border, TextBlock))first.Tag;
            var secondParts = ((Border, TextBlock))second.Tag;
            Check(firstParts.Item2.Visibility == Visibility.Collapsed && secondParts.Item2.Visibility == Visibility.Visible, theme + " checkmark follows selection");
            first.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(owner)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Check(!popup.IsOpen, theme + " Escape dismisses selector");
            popup = owner.CreateSelectorPopup(anchor, PlacementMode.Bottom, 260, out options);
            options.Children.Add(owner.CreateSelectorOption("Test", false, _ => { }));
            popup.Child.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent });
            Check(!popup.IsOpen, theme + " right-click dismisses selector");
        }
        owner.Close(); app.Shutdown();
        Console.WriteLine($"{passed} selector tests passed");
    }
    private static Button? secondOption;
}
