using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCOpti.Models;
using PCOpti.Services;
using PCOpti.Tweaks;

namespace PCOpti.ViewModels;

/// <summary>One tweak card: name, description, risk and impact badges, live status and its own Apply / Revert.</summary>
public partial class TweakCardViewModel : ObservableObject
{
    private readonly SafetyGate _gate;

    public TweakCardViewModel(ITweak tweak, SafetyGate gate, bool useToggle)
    {
        Tweak = tweak;
        _gate = gate;
        UseToggle = useToggle;
    }

    /// <summary>Raised after a successful apply or revert, so the page can update its counters.</summary>
    public event EventHandler? StateChanged;

    public ITweak Tweak { get; }
    public string Name => Tweak.Name;
    public string Description => Tweak.Description;
    public string Group => Tweak.Group;
    public RiskLevel Risk => Tweak.RiskLevel;
    public string RiskText => Tweak.RiskLevel.ToString();
    public TweakImpact Impact => Tweak.Impact;
    public string ImpactText => TweakImpactText.Of(Tweak.Impact);
    public IReadOnlyList<string> TechnicalDetails => Tweak.TechnicalDetails;
    public bool HasTechnicalDetails => Tweak.TechnicalDetails.Count > 0;
    /// <summary>Services page shows a switch; other pages show Apply / Revert buttons.</summary>
    public bool UseToggle { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private bool _isApplied;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private bool _isLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private bool _hasBackup;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isAvailable = true;
    [ObservableProperty] private string? _unavailableReason;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _successMessage;
    [ObservableProperty] private string? _note;
    [ObservableProperty] private bool _showDetails;
    /// <summary>False when hidden by the page's search or filter.</summary>
    [ObservableProperty] private bool _isShown = true;

    /// <summary>
    /// "Applied by PCOpti" means PCOpti holds a backup and can restore the exact old value.
    /// "Already set" means Windows was already configured this way (default or changed elsewhere).
    /// </summary>
    public string StatusText => !IsLoaded ? "Checking..."
        : !IsApplied ? "Not applied"
        : HasBackup ? "Applied by PCOpti"
        : "Already set";

    [RelayCommand]
    private void ToggleDetails() => ShowDetails = !ShowDetails;

    /// <summary>Reads the real state from the system on a background thread.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            var (reason, applied, backup, note) = await Task.Run(() =>
            {
                var r = Tweak.GetUnavailableReason();
                return (r, r is null && Tweak.IsApplied(), Tweak.HasBackup, Tweak.Note);
            });
            UnavailableReason = reason;
            IsAvailable = reason is null;
            IsApplied = applied;
            HasBackup = backup;
            Note = note;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Couldn't read the current state: {TweakException.From(ex).Message}";
        }
        finally
        {
            IsLoaded = true;
            OnPropertyChanged(nameof(IsApplied)); // re-sync toggle switches even if the value didn't change
        }
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (IsBusy || !IsAvailable) return;
        if (!_gate.ConfirmRisk(Name, Risk, Description, Tweak.Warning)) { OnPropertyChanged(nameof(IsApplied)); return; }
        await RunAsync(apply: true);
    }

    [RelayCommand]
    private async Task RevertAsync()
    {
        if (IsBusy) return;
        await RunAsync(apply: false);
    }

    /// <summary>Used by toggle switches: apply when off, revert when on.</summary>
    [RelayCommand]
    private Task ToggleAsync() => IsApplied ? RevertAsync() : ApplyAsync();

    private async Task RunAsync(bool apply)
    {
        IsBusy = true;
        ErrorMessage = null;
        SuccessMessage = null;
        try
        {
            if (apply) await _gate.OfferRestorePointAsync();
            await Task.Run(apply ? Tweak.Apply : Tweak.Revert);
            var needsRestart = Tweak.Note?.Contains("restart", StringComparison.OrdinalIgnoreCase) == true;
            SuccessMessage = apply
                ? (needsRestart ? "Applied. Restart your PC to finish." : "Applied.")
                : "Reverted to the previous setting.";
            if (apply) ToastService.Success($"Applied: {Name}");
            else ToastService.Info($"Reverted: {Name}");
        }
        catch (Exception ex)
        {
            // Show the problem on this card only; the rest of the app keeps working.
            ErrorMessage = TweakException.From(ex).Message;
            ToastService.Error($"{Name} failed. See the card for details.");
        }
        finally
        {
            await RefreshAsync();
            IsBusy = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
