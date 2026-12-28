using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Island.Core;

namespace Island.App.Ui;

sealed record MenuEntry(string Text, bool? IsOn, Action Do);

sealed class MenuWindow : Window
{
    readonly Live fade; readonly Box screen; readonly double scale; readonly Px at; readonly bool fromRight; bool leaving;
    const double Edge = 22, Room = 236;

    public MenuWindow(IReadOnlyList<MenuEntry> items, Tint tint, Box screen, double scale, Px at, bool fromRight)
    {
        (this.screen, this.scale, this.at, this.fromRight) = (screen, scale, at, fromRight); var theme = new Theme(); theme.Set(tint.IsLight);
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; SizeToContent = SizeToContent.Height; Width = Room + 2 * Edge; TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        var list = new StackPanel { Margin = new(6) };
        foreach (var i in items)
        {
            var row = new Grid { Width = Room - 36, Height = 36, Children = { Look.Text(i.Text, 14, theme.Text).Middle() } }; if (i.IsOn == true) row.Children.Add(new Glyph("ok", 17, theme.Text) { HorizontalAlignment = HorizontalAlignment.Right });
            ((TextBlock)row.Children[0]).MaxWidth = Room - 62; row.Children[0].SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
            list.Children.Add(new Tap(row, double.NaN, 36, 10, null, theme.Fill2, i.Text, () => { Leave(); i.Do(); }, true) { Deep = 1 });
        }
        var c = Color.FromArgb(247, (byte)tint.Color.R, (byte)tint.Color.G, (byte)tint.Color.B);
        var card = new Grid { Margin = new(Edge, 12, Edge, 30), Children = { new Border { Background = Brushes.Black, Opacity = .34, CornerRadius = new(16), Margin = new(1), Effect = new BlurEffect { Radius = 20 }, RenderTransform = new TranslateTransform(0, 5) }, new Border { Background = new SolidColorBrush(c), CornerRadius = new(16), BorderBrush = theme.Rim2, BorderThickness = new(1), Child = list } } };
        var size = new ScaleTransform(1, 1); card.RenderTransform = size; card.RenderTransformOrigin = new(fromRight ? 1 : 0, 0); Content = card;
        fade = new(0, v => { card.Opacity = Math.Clamp(v, 0, 1); size.ScaleX = size.ScaleY = .92 + .08 * v; if (leaving && v <= .01) Close(); }, .004);
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; Native.SetWindowLong(h, Native.ExStyle, Native.GetWindowLong(h, Native.ExStyle) | Native.ToolWindow); };
        Deactivated += (_, _) => Leave(); KeyDown += (_, e) => { if (e.Key == Key.Escape) Leave(); };
        PreviewKeyDown += (_, e) => { if (e.Key is Key.Down or Key.Up) { (Keyboard.FocusedElement as UIElement ?? list.Children[0]).MoveFocus(new(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous)); e.Handled = true; } };
    }

    public void Open()
    {
        Left = -4000; Show(); double w = ActualWidth * scale, h = ActualHeight * scale, x = at.X - (fromRight ? w - Edge * scale : Edge * scale), y = at.Y - 12 * scale; if (y + h > screen.Bottom) y = at.Y - h + 30 * scale;
        var handle = new WindowInteropHelper(this).Handle; Native.SetWindowPos(handle, -1, (int)Math.Clamp(x, screen.Left - Edge * scale, screen.Right - w + Edge * scale), (int)Math.Max(screen.Top - 12 * scale, y), 0, 0, 0x11); Native.SetForegroundWindow(handle); Activate(); fade.To(1, new(.2, .9), true);
    }
    void Leave() { if (leaving) return; leaving = true; fade.To(0, new(.13, 1), true); }
}
