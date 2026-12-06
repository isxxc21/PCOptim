using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCOpti.Models;
using PCOpti.Services;

namespace PCOpti.ViewModels;

public partial class CleanItemViewModel : ObservableObject
{
    private readonly IDialogService _dialogs;
    private readonly IChangeLog _log;

    public CleanItemViewModel(CleanTarget target, IDialogService dialogs, IChangeLog log)
    {
        Target = target;
        _dialogs = dialogs;
        _log = log;
    }

    public CleanTarget Target { get; }
    public string Name => Target.Name;
    public string Description => Target.Description;

    [ObservableProperty] private bool _isBusy;
    /// <summary>Ticked for "Clean selected".</summary>
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isScanned;
    [ObservableProperty] private long _bytes;
    [ObservableProperty] private string _sizeText = "Not scanned";
    [ObservableProperty] private string? _resultMessage;
    [ObservableProperty] private bool _resultIsError;

    [RelayCommand]
    public async Task ScanAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ResultMessage = null;
        try
        {
            var r = await Task.Run(Target.Scan);
            Bytes = r.Bytes;
            SizeText = r.Files == 0 ? "Nothing to clean" : $"{Format.Bytes(r.Bytes)} in {r.Files:N0} file(s)";
            IsScanned = true;
        }
        catch (Exception ex)
        {
            SizeText = "Scan failed";
            ResultMessage = ex.Message; ResultIsError = true;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task CleanAsync()
    {
        if (IsBusy) return;
        // Always show the real size before deleting anything.
        if (!IsScanned) await ScanAsync();
        if (Bytes == 0 && Target is not RecycleBinTarget)
        {
            ResultMessage = "Nothing to clean."; ResultIsError = false;
            return;
        }

        if (!_dialogs.Confirm($"Clean {Name}?",
                $"This will permanently delete about {Format.Bytes(Bytes)}.\n\n{Description}\n\nDeleted files can't be restored by PCOpti.",
                confirmText: "Delete", danger: true))
            return;

        var freed = await CleanConfirmedAsync();
        if (freed > 0) ToastService.Success($"{Name}: freed {Format.Bytes(freed)}");
    }

    /// <summary>Deletes without asking. Callers must have shown the size and confirmed first. Returns bytes freed.</summary>
    internal async Task<long> CleanConfirmedAsync()
    {
        long freed = 0;
        IsBusy = true;
        try
        {
            var r = await Task.Run(Target.Clean);
            freed = r.BytesFreed;
            ResultIsError = r.Message is not null && r.FilesDeleted == 0;
            ResultMessage = r.Message ?? $"Freed {Format.Bytes(r.BytesFreed)} ({r.FilesDeleted:N0} files)." +
                            (r.FilesSkipped > 0 ? $" {r.FilesSkipped:N0} file(s) were in use and were skipped." : "");
            _log.Add("cleaner", $"Cleaned {Name}", ChangeAction.Cleaned, new[] { ResultMessage });
        }
        catch (Exception ex)
        {
            ResultMessage = ex.Message; ResultIsError = true;
        }
        finally
        {
            IsBusy = false;
            IsScanned = false;
        }

        // Re-scan so the size shown is what's really left, but keep the result message visible.
        var (message, isError) = (ResultMessage, ResultIsError);
        await ScanAsync();
        (ResultMessage, ResultIsError) = (message, isError);
        return freed;
    }
}

public partial class CleanerViewModel : PageViewModel
{
    private readonly IDialogService _dialogs;

    public CleanerViewModel(IEnumerable<CleanTarget> targets, IDialogService dialogs, IChangeLog log)
    {
        _dialogs = dialogs;
        Items = new ObservableCollection<CleanItemViewModel>(targets.Select(t => new CleanItemViewModel(t, dialogs, log)));
        foreach (var i in Items)
            i.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(CleanItemViewModel.IsSelected) or nameof(CleanItemViewModel.Bytes)) UpdateTotals();
            };
    }

    public override string Title => "Cleaner";
    public override string Icon => "";
    public ObservableCollection<CleanItemViewModel> Items { get; }

    [ObservableProperty] private string _totalText = "";
    [ObservableProperty] private string _selectedText = "Nothing selected";
    [ObservableProperty] private bool _hasSelection;

    protected override Task LoadAsync() => ScanAllAsync();

    private void UpdateTotals()
    {
        var total = Items.Sum(i => i.Bytes);
        TotalText = $"Total that could be freed: {Format.Bytes(total)}";
        Badge = total >= 100L * 1024 * 1024 ? Format.Bytes(total) : null;
        var selected = Items.Where(i => i.IsSelected).ToList();
        HasSelection = selected.Count > 0;
        SelectedText = selected.Count == 0 ? "Nothing selected"
            : $"{selected.Count} selected · {Format.Bytes(selected.Sum(i => i.Bytes))}";
    }

    [RelayCommand]
    private async Task ScanAllAsync()
    {
        IsBusy = true;
        await Task.WhenAll(Items.Select(i => i.ScanAsync()));
        UpdateTotals();
        IsBusy = false;
    }

    [RelayCommand]
    private void SelectAll()
    {
        var select = Items.Any(i => !i.IsSelected);
        foreach (var i in Items) i.IsSelected = select;
    }

    /// <summary>Cleans every ticked category after one confirmation that lists each category and its size.</summary>
    [RelayCommand]
    private async Task CleanSelectedAsync()
    {
        var selected = Items.Where(i => i.IsSelected && !i.IsBusy).ToList();
        if (selected.Count == 0) return;

        IsBusy = true;
        try
        {
            // Always show real, fresh sizes before deleting anything.
            await Task.WhenAll(selected.Where(i => !i.IsScanned).Select(i => i.ScanAsync()));
            var toClean = selected.Where(i => i.Bytes > 0 || i.Target is RecycleBinTarget).ToList();
            if (toClean.Count == 0) { SetStatus("The selected categories have nothing to clean."); return; }

            var lines = string.Join("\n", toClean.Select(i => $"•  {i.Name}: {Format.Bytes(i.Bytes)}"));
            if (!_dialogs.Confirm($"Clean {toClean.Count} categor{(toClean.Count == 1 ? "y" : "ies")}?",
                    $"This will permanently delete about {Format.Bytes(toClean.Sum(i => i.Bytes))}:\n\n{lines}\n\nDeleted files can't be restored by PCOpti.",
                    confirmText: "Delete", danger: true))
                return;

            long freed = 0;
            foreach (var i in toClean) freed += await i.CleanConfirmedAsync();
            SetStatus($"Freed {Format.Bytes(freed)} in total.");
            ToastService.Success($"Cleaner freed {Format.Bytes(freed)}");
        }
        finally
        {
            IsBusy = false;
            UpdateTotals();
        }
    }
}
