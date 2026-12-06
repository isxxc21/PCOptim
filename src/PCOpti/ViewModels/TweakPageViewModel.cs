using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace PCOpti.ViewModels;

/// <summary>A titled section of cards on a tweak page, e.g. "Power" or "Input".</summary>
public partial class TweakGroupViewModel : ObservableObject
{
    public TweakGroupViewModel(string name, IEnumerable<TweakCardViewModel> cards)
    {
        Name = name;
        Cards = new ObservableCollection<TweakCardViewModel>(cards);
    }

    public string Name { get; }
    public ObservableCollection<TweakCardViewModel> Cards { get; }

    [ObservableProperty] private bool _isVisible = true;
}

/// <summary>A page generated from the tweak catalog (Gaming Tweaks, Windows, Services), grouped and filterable.</summary>
public partial class TweakPageViewModel : PageViewModel
{
    public TweakPageViewModel(string title, string icon, string subtitle, string? footnote, IEnumerable<TweakCardViewModel> cards)
    {
        Title = title;
        Icon = icon;
        Subtitle = subtitle;
        Footnote = footnote;

        var list = cards.ToList();
        AllCards = list;
        // Keep catalog order for both the groups and the cards inside them.
        Groups = new ObservableCollection<TweakGroupViewModel>(
            list.GroupBy(c => c.Group).Select(g => new TweakGroupViewModel(g.Key, g)));
        foreach (var c in list) c.StateChanged += (_, _) => UpdateSummary();
    }

    public override string Title { get; }
    public override string Icon { get; }
    public string Subtitle { get; }
    public string? Footnote { get; }
    public IReadOnlyList<TweakCardViewModel> AllCards { get; }
    public ObservableCollection<TweakGroupViewModel> Groups { get; }

    [ObservableProperty] private string _searchText = "";
    /// <summary>"All", "NotApplied" or "Applied".</summary>
    [ObservableProperty] private string _filter = "All";
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private bool _nothingMatches;

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnFilterChanged(string value) => ApplyFilter();

    protected override Task LoadAsync() => RefreshAsync();
    protected override Task OnReactivatedAsync() => RefreshAsync();

    /// <summary>Re-reads every card's state (each on a background thread, in parallel).</summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        await Task.WhenAll(AllCards.Select(c => c.RefreshAsync()));
        UpdateSummary();
    }

    [RelayCommand]
    private void SetFilter(string filter) => Filter = filter;

    private void ApplyFilter()
    {
        var q = SearchText.Trim();
        foreach (var c in AllCards)
        {
            var matchesText = q.Length == 0
                || c.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                || c.Description.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                || c.Group.Contains(q, StringComparison.CurrentCultureIgnoreCase);
            var matchesState = Filter switch
            {
                "Applied" => c.IsApplied,
                "NotApplied" => !c.IsApplied,
                _ => true,
            };
            c.IsShown = matchesText && matchesState;
        }
        foreach (var g in Groups) g.IsVisible = g.Cards.Any(c => c.IsShown);
        NothingMatches = Groups.All(g => !g.IsVisible);
    }

    private void UpdateSummary()
    {
        var available = AllCards.Where(c => c.IsAvailable).ToList();
        var applied = available.Count(c => c.IsApplied);
        var byUs = available.Count(c => c.IsApplied && c.HasBackup);
        Summary = $"{applied} of {available.Count} applied" + (byUs > 0 ? $" · {byUs} by PCOpti (revertible)" : "");
        Badge = $"{applied}/{available.Count}";
        ApplyFilter();
    }
}
