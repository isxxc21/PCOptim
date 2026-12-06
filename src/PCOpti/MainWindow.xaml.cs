using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PCOpti.Services;
using PCOpti.ViewModels;

namespace PCOpti;

/// <summary>Shell window. Only window chrome, placement and page-transition behaviour lives here.</summary>
public partial class MainWindow : Window
{
    private SettingsService? _settings;

    public MainWindow() => InitializeComponent();

    /// <summary>Restores the saved window position and enables page transitions.</summary>
    public void Attach(SettingsService settings, MainViewModel vm)
    {
        _settings = settings;
        RestorePlacement(settings.Current);
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.CurrentPage)) AnimatePageIn();
        };
    }

    private void AnimatePageIn()
    {
        var reduce = _settings?.Current.ReduceAnimations == true || !SystemParameters.ClientAreaAnimation;
        if (reduce) return;

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        if (PageHost.RenderTransform is TranslateTransform t)
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, duration) { EasingFunction = ease });
    }

    private void RestorePlacement(AppSettings s)
    {
        if (s.WindowWidth is not { } w || s.WindowHeight is not { } h || s.WindowLeft is not { } l || s.WindowTop is not { } t) return;

        // Only restore if the title bar would land on the current virtual desktop (a monitor may have been unplugged).
        var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var titleBar = new Rect(l + 40, t, Math.Max(100, w - 80), 30);
        if (!desktop.IntersectsWith(titleBar)) return;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = l; Top = t;
        Width = Math.Max(MinWidth, w);
        Height = Math.Max(MinHeight, h);
        if (s.WindowMaximized) WindowState = WindowState.Maximized;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_settings is null) return;
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (!bounds.IsEmpty && bounds.Width > 0)
        {
            _settings.Current.WindowLeft = bounds.Left;
            _settings.Current.WindowTop = bounds.Top;
            _settings.Current.WindowWidth = bounds.Width;
            _settings.Current.WindowHeight = bounds.Height;
        }
        _settings.Current.WindowMaximized = WindowState == WindowState.Maximized;
        _settings.Save();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);
}
