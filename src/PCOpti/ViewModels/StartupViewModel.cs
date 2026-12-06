using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCOpti.Models;
using PCOpti.Services;

namespace PCOpti.ViewModels;

public partial class StartupItemViewModel : ObservableObject
{
    private readonly StartupService _service;
    private readonly SafetyGate _gate;

    public StartupItemViewModel(StartupEntry entry, StartupService service, SafetyGate gate)
    {
        Entry = entry;
        _service = service;
        _gate = gate;
        _isEnabled = entry.Enabled;
    }

    public StartupEntry Entry { get; }
    public string Name => Entry.Name;
    public string Publisher => string.IsNullOrWhiteSpace(Entry.Publisher) ? "Unknown publisher" : Entry.Publisher;
    public string Command => Entry.Command;
    public string SourceText => Entry.SourceText;
    public string ImpactText => Entry.Impact == StartupImpact.Unknown ? "Unknown" : Entry.Impact.ToString();
    public StartupImpact Impact => Entry.Impact;

    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    /// <summary>False when hidden by the page's search or filter.</summary>
    [ObservableProperty] private bool _isShown = true;

    /// <summary>Raised after a successful switch, so the page can update its counts.</summary>
    public event EventHandler? StateChanged;

    public bool CanOpenLocation => !string.IsNullOrEmpty(Entry.ExecutablePath) && File.Exists(Entry.ExecutablePath);

    /// <summary>Shows the program's file in Explorer, to help work out what an unfamiliar entry is.</summary>
    [RelayCommand]
    private void OpenLocation()
    {
        if (!CanOpenLocation) return;
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{Entry.ExecutablePath}\"") { UseShellExecute = true }); }
        catch (Exception ex) { ErrorMessage = $"Couldn't open the folder: {ex.Message}"; }
    }

    [RelayCommand]
    private async Task ToggleAsync()
    {
        if (IsBusy) return;
        var target = !Entry.Enabled;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            if (!target) await _gate.OfferRestorePointAsync();
            await Task.Run(() => _service.SetEnabled(Entry, target));
            ToastService.Success(target ? $"{Name} will start with Windows again." : $"{Name} won't start with Windows.");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex is UnauthorizedAccessException
                ? "Access denied. This entry may be protected by policy or security software."
                : ex.Message;
        }
        finally
        {
            IsEnabled = Entry.Enabled;
            OnPropertyChanged(nameof(IsEnabled)); // re-sync the switch if the change failed
            IsBusy = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

public partial class StartupViewModel : PageViewModel
{
    private readonly StartupService _service;
    private readonly SafetyGate _gate;

    public StartupViewModel(StartupService service, SafetyGate gate)
    {
        _service = service;
        _gate = gate;
    }

    public override string Title => "Startup Apps";
    public override string Icon => "";

    public ObservableCollection<StartupItemViewModel> Items { get; } = new();

    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private string _searchText = "";
    /// <summary>"All", "Enabled" or "Disabled".</summary>
    [ObservableProperty] private string _filter = "All";
    [ObservableProperty] private bool _nothingMatches;

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnFilterChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void SetFilter(string filter) => Filter = filter;

    protected override Task LoadAsync() => RefreshAsync();

    private void ApplyFilter()
    {
        var q = SearchText.Trim();
        foreach (var i in Items)
        {
            var text = q.Length == 0
                || i.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                || i.Publisher.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                || i.Command.Contains(q, StringComparison.CurrentCultureIgnoreCase);
            var state = Filter switch { "Enabled" => i.IsEnabled, "Disabled" => !i.IsEnabled, _ => true };
            i.IsShown = text && state;
        }
        NothingMatches = Items.Count > 0 && Items.All(i => !i.IsShown);
    }

    private void UpdateSummary()
    {
        var enabled = Items.Count(i => i.IsEnabled);
        Summary = $"{Items.Count} startup items, {enabled} enabled.";
        Badge = Items.Count == 0 ? null : enabled.ToString();
        ApplyFilter();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        SetStatus(null);
        try
        {
            var entries = await Task.Run(_service.GetEntries);
            Items.Clear();
            foreach (var e in entries)
            {
                var vm = new StartupItemViewModel(e, _service, _gate);
                vm.StateChanged += (_, _) => UpdateSummary();
                Items.Add(vm);
            }
            UpdateSummary();
        }
        catch (Exception ex)
        {
            SetStatus($"Couldn't read startup items: {ex.Message}", true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
