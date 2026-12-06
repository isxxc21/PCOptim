using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCOpti.Services;

namespace PCOpti.ViewModels;

/// <summary>A toast on screen. Removed automatically after a few seconds.</summary>
public sealed record ToastViewModel(string Text, ToastKind Kind)
{
    public string Icon => Kind switch
    {
        ToastKind.Success => "",
        ToastKind.Error => "",
        _ => "",
    };
}

/// <summary>Owns the sidebar, the page currently shown and the toast stack.</summary>
public partial class MainViewModel : ObservableObject
{
    private const int MaxToasts = 4;
    private static readonly TimeSpan ToastLifetime = TimeSpan.FromSeconds(4);

    public MainViewModel(IEnumerable<PageViewModel> pages)
    {
        Pages = new ObservableCollection<PageViewModel>(pages);
        ToastService.Raised += (_, t) =>
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null) return;
            if (dispatcher.CheckAccess()) ShowToast(t);
            else dispatcher.BeginInvoke(() => ShowToast(t));
        };
    }

    public ObservableCollection<PageViewModel> Pages { get; }
    public ObservableCollection<ToastViewModel> Toasts { get; } = new();
    public string VersionText => AppInfo.VersionText;

    [ObservableProperty] private PageViewModel? _currentPage;

    /// <summary>Shown in the sidebar when the optional startup update check finds a newer release.</summary>
    [ObservableProperty] private string? _updateNotice;

    [RelayCommand]
    private void OpenSettings() => CurrentPage = Pages.LastOrDefault();

    partial void OnCurrentPageChanged(PageViewModel? value)
    {
        if (value is not null) _ = SafeActivate(value);
    }

    private static async Task SafeActivate(PageViewModel page)
    {
        try { await page.ActivateAsync(); }
        catch (Exception ex) { page.StatusMessage = ex.Message; page.StatusIsError = true; }
    }

    [RelayCommand]
    private void Navigate(PageViewModel page) => CurrentPage = page;

    /// <summary>Go to a page by its sidebar title (used by Home's "things worth checking").</summary>
    public void NavigateTo(string title)
    {
        var page = Pages.FirstOrDefault(p => string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase));
        if (page is not null) CurrentPage = page;
    }

    /// <summary>Ctrl+1..9: jump to the nth page.</summary>
    [RelayCommand]
    private void NavigateIndex(string? index)
    {
        if (int.TryParse(index, out var i) && i >= 1 && i <= Pages.Count) CurrentPage = Pages[i - 1];
    }

    [RelayCommand]
    private void DismissToast(ToastViewModel? toast)
    {
        if (toast is not null) Toasts.Remove(toast);
    }

    private void ShowToast(ToastMessage message)
    {
        var toast = new ToastViewModel(message.Text, message.Kind);
        Toasts.Add(toast);
        while (Toasts.Count > MaxToasts) Toasts.RemoveAt(0);

        var timer = new DispatcherTimer { Interval = message.Kind == ToastKind.Error ? ToastLifetime * 2 : ToastLifetime };
        timer.Tick += (_, _) => { timer.Stop(); Toasts.Remove(toast); };
        timer.Start();
    }
}
