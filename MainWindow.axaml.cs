using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using Widgets;

namespace NettoyageWidget;

public partial class MainWindow : Window
{
    private static readonly IBrush Red = new ImmutableSolidColorBrush(Color.Parse("#E3242B"));
    private static readonly IBrush Amber = new ImmutableSolidColorBrush(Color.Parse("#FFB347"));
    private static readonly IBrush Pink = new ImmutableSolidColorBrush(Color.Parse("#FF7A7F"));
    private static readonly IBrush Track = new ImmutableSolidColorBrush(Color.Parse("#33E3242B"));
    private static readonly IBrush Muted = new ImmutableSolidColorBrush(Color.Parse("#9A8E90"));
    private static readonly IBrush Label = new ImmutableSolidColorBrush(Color.Parse("#D9CFD0"));
    private static readonly IBrush Text = new ImmutableSolidColorBrush(Color.Parse("#F3EDED"));

    private readonly WidgetChrome _chrome;
    private readonly DispatcherTimer _rescan = new() { Interval = TimeSpan.FromMinutes(15) };
    private readonly Dictionary<string, (CheckBox Check, TextBlock Size)> _rows = new();
    private Dictionary<string, CategorySize> _scan = new();
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        _chrome = new WidgetChrome(this, Root, Zoom, "NettoyageWidget", "nettoyage-widget",
            "Widget Nettoyage", "Espace disque et nettoyage", defaultTop: 388)
        {
            PinButton = PinBtn, TopmostItem = MenuTopmost, StartupItem = MenuStartup,
            ShowError = msg => Info.Text = msg,
        };
        _chrome.Attach();
        BuildRows();

        _rescan.Tick += async (_, _) => await Scan();
        Opened += async (_, _) =>
        {
            await Scan();
            _rescan.Start();
            if (WidgetChrome.CapturePath is { } png) _ = _chrome.CaptureAndQuit(png, 500);
        };
        Closing += (_, _) => _rescan.Stop();
    }

    // ---------- Lignes des catégories ----------

    private void BuildRows()
    {
        var unchecked_ = _chrome.Get("decoches", "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        foreach (var c in Cleaner.Categories)
        {
            var check = new CheckBox { Content = new TextBlock { Text = c.Label, TextTrimming = TextTrimming.CharacterEllipsis }, IsChecked = !unchecked_.Contains(c.Id), VerticalAlignment = VerticalAlignment.Center };
            check.IsCheckedChanged += (_, _) => { SaveChecks(); UpdateTotal(); };
            var left = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), HorizontalAlignment = HorizontalAlignment.Left };
            left.Children.Add(check);
            if (c.Admin)
            {
                var shield = new Avalonia.Controls.Shapes.Path
                {
                    Data = Geometry.Parse("M5,0.5 L9.5,2 L9.5,5.5 C9.5,8.5 7.5,10.3 5,11.5 C2.5,10.3 0.5,8.5 0.5,5.5 L0.5,2 Z"),
                    Stroke = Muted, StrokeThickness = 1.1, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                    Fill = Brushes.Transparent,
                };
                ToolTip.SetTip(shield, "Demande le mot de passe administrateur au moment du nettoyage");
                Grid.SetColumn(shield, 1);
                left.Children.Add(shield);
            }
            var size = new TextBlock { Text = "…", Foreground = Text, FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 3, 0, 0) };
            row.Children.Add(left);
            Grid.SetColumn(size, 1);
            row.Children.Add(size);
            ToolTip.SetTip(row, c.Tip);
            CatsPanel.Children.Add(row);
            _rows[c.Id] = (check, size);
        }
    }

    private void SaveChecks() =>
        _chrome.Set("decoches", string.Join(",", _rows.Where(r => r.Value.Check.IsChecked != true).Select(r => r.Key)));

    private List<Category> Selected() =>
        Cleaner.Categories.Where(c => _rows[c.Id].Check.IsChecked == true &&
                                      _scan.TryGetValue(c.Id, out var s) && s.Available && s.Bytes > 0).ToList();

    private void UpdateTotal()
    {
        long total = Selected().Sum(c => _scan[c.Id].Bytes);
        Total.Text = _scan.Count == 0 ? "—" : Cleaner.FormatSize(total);
        CleanBtn.IsEnabled = !_busy && total > 0;
    }

    // ---------- Analyse ----------

    private async Task Scan()
    {
        if (_busy) return;
        _busy = true;
        CleanBtn.IsEnabled = false;
        ScanBtn.IsEnabled = false;
        try
        {
            var (disks, scan) = await Task.Run(() => (Cleaner.Disks(), Cleaner.Scan()));
            ShowDisks(disks);
            _scan = scan;
            foreach (var c in Cleaner.Categories)
            {
                var (check, size) = _rows[c.Id];
                var s = scan[c.Id];
                size.Text = s.Available ? Cleaner.FormatSize(s.Bytes) : "absent";
                size.Foreground = s.Available ? Text : Muted;
                check.IsEnabled = s.Available;
            }
            ShowLastClean();
        }
        catch (Exception ex) { Info.Text = "Analyse impossible : " + ex.Message; }
        finally
        {
            _busy = false;
            ScanBtn.IsEnabled = true;
            UpdateTotal();
        }
    }

    private void ShowDisks(List<Cleaner.Disk> disks)
    {
        DisksPanel.Children.Clear();
        foreach (var d in disks)
        {
            double used = 1 - d.Free / (double)d.Total;
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            head.Children.Add(new TextBlock { Text = d.Name, Foreground = Label, FontSize = 11, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var free = new TextBlock { Text = $"{Cleaner.FormatSize(d.Free)} libres sur {Cleaner.FormatSize(d.Total)}", Foreground = Muted, FontSize = 11, Margin = new Thickness(8, 0, 0, 0) };
            Grid.SetColumn(free, 1);
            head.Children.Add(free);

            var bar = new Grid { Height = 4, Margin = new Thickness(0, 3, 0, 0) };
            bar.Children.Add(new Border { Background = Track, CornerRadius = new CornerRadius(2) });
            bar.Children.Add(new Border
            {
                Background = used > 0.9 ? Pink : used > 0.75 ? Amber : Red, CornerRadius = new CornerRadius(2),
                RenderTransformOrigin = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                RenderTransform = new ScaleTransform(Math.Clamp(used, 0.01, 1), 1),
            });
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            sp.Children.Add(head);
            sp.Children.Add(bar);
            DisksPanel.Children.Add(sp);
        }
    }

    private void ShowLastClean()
    {
        var when = _chrome.Get("dernier", "");
        Info.Text = when == ""
            ? "Aucun nettoyage pour l'instant."
            : $"Dernier nettoyage : {when} · {Cleaner.FormatSize(double.Parse(_chrome.Get("libere", "0"), CultureInfo.InvariantCulture))} libérés";
    }

    // ---------- Nettoyage ----------

    private async void OnClean(object? sender, RoutedEventArgs e)
    {
        var sel = Selected();
        if (sel.Count == 0 || _busy) return;
        var needAdmin = sel.Any(c => c.Admin);
        var msg = "Supprimer définitivement :\n\n" +
                  string.Join("\n", sel.Select(c => $"  •  {c.Label} : {Cleaner.FormatSize(_scan[c.Id].Bytes)}")) +
                  "\n\nCes fichiers ne pourront pas être récupérés." +
                  (needAdmin ? "\n\nLe système va demander le mot de passe administrateur." : "");
        if (!await ConfirmDialog.Ask(this, msg)) return;

        var before = sel.ToDictionary(c => c.Id, c => _scan[c.Id].Bytes);
        _busy = true;
        CleanBtn.IsEnabled = false;
        CleanText.Text = "Nettoyage en cours…";
        Info.Text = "Suppression des fichiers…";
        int failed = 0;
        string? adminError = null;
        try
        {
            var user = sel.Where(c => !c.Admin).Select(c => c.Id).ToList();
            failed = await Task.Run(() => Cleaner.CleanUser(user));
            adminError = await Cleaner.CleanAdminAsync(sel.Where(c => c.Admin).Select(c => c.Id).ToList());
        }
        catch (Exception ex) { adminError = "Le nettoyage n'a pas pu se terminer : " + ex.Message; }
        finally
        {
            CleanText.Text = "Nettoyer";
            _busy = false;
        }

        await Scan();
        long freed = before.Sum(kv => Math.Max(0, kv.Value - (_scan.TryGetValue(kv.Key, out var s) ? s.Bytes : 0)));
        if (freed > 0)
        {
            _chrome.Set("dernier", DateTime.Now.ToString("dd/MM HH:mm"));
            _chrome.Set("libere", freed.ToString(CultureInfo.InvariantCulture));
        }
        var parts = new List<string> { "Libéré : " + Cleaner.FormatSize(freed) };
        if (failed > 0) parts.Add($"{failed} élément{(failed > 1 ? "s" : "")} impossible{(failed > 1 ? "s" : "")} à supprimer");
        Info.Text = string.Join(" · ", parts) + (adminError != null ? "\n" + adminError : "");
    }

    // ---------- Menu ----------

    private async void OnScan(object? sender, RoutedEventArgs e) => await Scan();
    private void OnToggleTopmost(object? sender, RoutedEventArgs e) => _chrome.ToggleTopmost();
    private void OnOpacity(object? sender, RoutedEventArgs e) => _chrome.SetOpacity(sender);
    private void OnToggleStartup(object? sender, RoutedEventArgs e) => _chrome.ToggleStartup();
    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnQuit(object? sender, RoutedEventArgs e) => Close();
}
