using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;
using YomuPlayer.Core;

namespace YomuPlayer.Avalonia;

public sealed class ShelvesPage : UserControl
{
    private PageRequest? _request;
    private bool _regionChanging;

    private readonly TextBlock _pageTitle;
    private readonly StackPanel _regionPanel;
    private readonly ComboBox _regionBox;
    private readonly StackPanel _shelvesHost = new();
    private readonly TextBlock _emptyText;
    private readonly ProgressBar _busy;

    private sealed record RegionChoice(string Code, string Label)
    {
        public override string ToString() => Label;
    }

    public ShelvesPage()
    {
        var rootGrid = new Grid();
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var pageStack = new StackPanel { Margin = new Thickness(28, 8, 28, 24), Spacing = 10 };
        scroll.Content = pageStack;
        SmoothScroll.Attach(scroll);

        _pageTitle = Ui.Text("", size: 28, weight: FontWeight.SemiBold);
        pageStack.Children.Add(_pageTitle);

        _regionPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        _regionPanel.Children.Add(Ui.Text("Region"));
        _regionBox = new ComboBox { MinWidth = 280 };
        _regionBox.SelectionChanged += (_, _) => Ui.Fire(RegionChangedAsync);
        _regionPanel.Children.Add(_regionBox);
        pageStack.Children.Add(_regionPanel);

        _emptyText = Ui.Secondary("Nothing here yet.");
        _emptyText.IsVisible = false;
        pageStack.Children.Add(_emptyText);
        pageStack.Children.Add(_shelvesHost);

        _busy = new ProgressBar
        {
            IsIndeterminate = true, Width = 40, Height = 40, IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        rootGrid.Children.Add(scroll);
        rootGrid.Children.Add(_busy);
        Content = rootGrid;
    }

    public async Task LoadAsync(PageRequest request)
    {
        _request = request;
        _pageTitle.Text = request.Title;
        if (request.Kind == PageKind.Browse && request.BrowseId == "FEmusic_explore")
            SetupRegion();
        else
            _regionPanel.IsVisible = false;

        await LoadInternalAsync();
    }

    private async Task LoadInternalAsync()
    {
        if (_request is not { } request) return;
        _busy.IsVisible = true;
        _shelvesHost.Children.Clear();
        try
        {
            BrowsePage page;
            if (request.BrowseId == "yomu_library_playlists")
            {
                var items = await AppServices.GetLibraryPlaylistsAsync();
                page = new BrowsePage("Your playlists",
                    new[] { new Shelf("Your playlists", ShelfStyle.List, items) });
            }
            else
            {
                page = await AppServices.GetBrowseAsync(request.BrowseId ?? "FEmusic_home", request.BrowseParams);
            }

            if (request.Kind == PageKind.Browse && !string.IsNullOrWhiteSpace(page.Title))
                _pageTitle.Text = page.Title;

            foreach (var shelf in page.Shelves) _shelvesHost.Children.Add(Ui.ShelfView(shelf));
            _emptyText.IsVisible = _shelvesHost.Children.Count == 0;
        }
        catch (Exception ex)
        {
            AppServices.ReportError(ex.Message);
        }
        finally
        {
            _busy.IsVisible = false;
        }
    }

    private void SetupRegion()
    {
        var choices = new List<RegionChoice>
        {
            new("auto", AppServices.CurrentRegionLabel),
            new("worldwide", "Worldwide — no country filter")
        };

        try
        {
            var regions = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
                .Select(culture => new RegionInfo(culture.Name))
                .Where(region => region.TwoLetterISORegionName.Length == 2)
                .GroupBy(region => region.TwoLetterISORegionName)
                .Select(group => group.First())
                .OrderBy(region => region.EnglishName)
                .Select(region => new RegionChoice(region.TwoLetterISORegionName,
                    region.EnglishName + " (" + region.TwoLetterISORegionName + ")"));
            choices.AddRange(regions);
        }
        catch
        {
            // A partial region list still lets the user pick Auto/Worldwide.
        }

        _regionChanging = true;
        _regionBox.Items.Clear();
        foreach (var c in choices) _regionBox.Items.Add(c);
        _regionBox.SelectedItem = choices.FirstOrDefault(c => c.Code == AppSettings.Current.Region) ?? choices[0];
        _regionChanging = false;
        _regionPanel.IsVisible = true;
    }

    private async Task RegionChangedAsync()
    {
        if (_regionChanging || _regionBox.SelectedItem is not RegionChoice choice) return;
        _regionChanging = true;
        try
        {
            AppServices.SetRegion(choice.Code);
            await LoadInternalAsync();
        }
        finally
        {
            _regionChanging = false;
        }
    }
}
