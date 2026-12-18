using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Deckline
{
    // Cores, estilos e pequenas fabricas de controles
    public static class Ui
    {
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        static ResourceDictionary styles, colors;
        public static event Action ThemeChanged = delegate { };

        public static void ApplyTheme()
        {
            ResourceDictionary r = Application.Current.Resources;
            if (styles == null)
            {
                using (var s = typeof(Ui).Assembly.GetManifestResourceStream("Theme.xaml")) styles = (ResourceDictionary)XamlReader.Load(s);
                r.MergedDictionaries.Add(styles);
            }
            ResourceDictionary old = colors;
            r.MergedDictionaries.Add(colors = Themes.Colors(Themes.Current, Themes.Light));
            if (old != null) r.MergedDictionaries.Remove(old);
            ThemeChanged();
        }

        // Barra de titulo do Windows na mesma cor da janela
        public static void PaintTitle(Window w)
        {
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(w).Handle; if (h == IntPtr.Zero) return;
            int dark = Themes.Light ? 0 : 1; Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
            Color c = ((SolidColorBrush)w.FindResource("Bg")).Color; int rgb = c.R | c.G << 8 | c.B << 16;
            Native.DwmSetWindowAttribute(h, 35, ref rgb, 4);        // so no Windows 11; antes disso e ignorado
        }

        public static T Paint<T>(T e, DependencyProperty p, string key) where T : FrameworkElement
        {
            e.SetResourceReference(p, key); return e;
        }

        public static TextBlock Text(string s, double size, string color)
        {
            var t = new TextBlock { Text = s, FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            return Paint(t, TextBlock.ForegroundProperty, color);
        }

        public static TextBlock Icon(string glyph, double size, string color)
        {
            TextBlock t = Text(glyph, size, color); t.FontFamily = Icons; t.TextTrimming = TextTrimming.None; return t;
        }

        // Placa de video com ventoinha: as fontes do Windows nao tem um icone de GPU
        public static FrameworkElement GpuIcon(string color)
        {
            var p = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0.5,1.5 L2.5,1.5 L2.5,14 M2.5,3.5 L15.5,3.5 L15.5,10.5 L2.5,10.5 M5.5,10.5 L5.5,12.5 L10.5,12.5 L10.5,10.5 M7,7 A2.2,2.2 0 1 1 11.4,7 A2.2,2.2 0 1 1 7,7"),
                StrokeThickness = 1, Width = 16, Height = 15, VerticalAlignment = VerticalAlignment.Center
            };
            return Paint(p, System.Windows.Shapes.Shape.StrokeProperty, color);
        }

        // Troca o texto so quando mudou, para nao redesenhar a toa
        public static void Put(TextBlock t, string s) { if (t.Text != s) t.Text = s; }

        public static Button Btn(object content, Action click)
        {
            var b = new Button { Content = content, Style = (Style)Application.Current.Resources["Btn"] };
            b.Click += delegate { click(); };
            return b;
        }

        public static Button IconBtn(string glyph, string tip, Action click)
        {
            Button b = Btn(Icon(glyph, 14, "Fg"), click);
            b.Background = Brushes.Transparent; b.Padding = new Thickness(8, 7, 8, 7); b.ToolTip = tip;
            System.Windows.Automation.AutomationProperties.SetName(b, tip);
            return b;
        }

        public static string BatteryGlyph(BatteryItem b)
        {
            return b.IsHeadset ? "\uE7F6" : b.Kind == BatteryKind.Mouse ? "\uE962" : b.Kind == BatteryKind.Keyboard ? "\uE765" : "\uE83F";
        }

        public static string BatteryColor(BatteryItem b)
        {
            return b.Percent < 0 ? "Dim" : b.Charging ? "Good" : b.Percent <= 15 ? "Bad" : b.Percent <= 30 ? "Warn" : "Fg";
        }

        public static string VolumeGlyph(int v, bool muted)
        {
            return muted ? "" : v == 0 ? "" : v < 34 ? "" : v < 67 ? "" : "";
        }

        // Soma os "degraus" da rodinha; touchpads mandam valores fracionados
        public static void OnWheel(UIElement e, Action<int> step) { OnWheel(e, step, null); }
        public static void OnWheel(UIElement e, Action<int> step, Func<bool> when)
        {
            int acc = 0;
            e.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs a)
            {
                if (when != null && !when()) return;
                a.Handled = true;
                acc += a.Delta;
                int n = acc / 120;
                if (n != 0) { acc -= n * 120; step(n); }
            };
        }
    }
}
