using Microsoft.UI.Xaml.Controls.Primitives;
using PNMaterialsClient.Services;
using PNMaterialsClient.ViewModels;
using PNMaterialsClient.Views.Dialogs;
using PNMaterialsClient.Views.Interfaces;
using PNMaterialsContracts;
using WinUI.TableView;

namespace PNMaterialsClient.Views;

public sealed partial class MaterialsSplitPage : Page, IRefreshablePage
{
    public CancellationTokenSource Cts { get; set; } = new();
    public CancellationToken CancellationToken => Cts.Token;

    private MaterialGroupsViewModel MaterialGroupsViewModel { get; }
    private MaterialsViewModel MaterialsViewModel { get; }
    private readonly CardOpeningService _cardOpeningService;

    private Predicate<TableViewConditionalCellStyleContext> IsArchivedMaterial { get; } =
        context => context.DataItem is MaterialDto { IsArchived: true };

    private Visibility ShowWhenNoGroupSelected(bool isGroupSelected)
        => isGroupSelected ? Visibility.Collapsed : Visibility.Visible;

    public MaterialsSplitPage()
    {
        this.InitializeComponent();
        MaterialGroupsViewModel = App.Services.GetRequiredService<MaterialGroupsViewModel>();
        MaterialsViewModel = App.Services.GetRequiredService<MaterialsViewModel>();
        _cardOpeningService = App.Services.GetRequiredService<CardOpeningService>();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await MaterialGroupsViewModel.LoadAsync();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Cts = new();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Cts.Cancel();
    }

    //Методы для групп
    private async void OnGroupClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is MaterialGroupDto group)
        {
            if (MaterialsViewModel.GroupId == group.Id)
                return;

            MaterialsViewModel.CancelAndResetCst();
            MaterialsViewModel.GroupId = group.Id;
            MaterialsViewModel.NameFilter = null;
            await MaterialsViewModel.LoadAsync();
        }
    }

    private async void OnEditGroupClick(object sender, RoutedEventArgs e)
    {
        if (!MaterialGroupsViewModel.IsAuthorized(PNRoles.ReadAndWrite))
            return;

        if (sender is Button button && button.DataContext is MaterialGroupDto group)
            await OpenGroupCardAsync(group.Id);
    }

    private async void OnIncludeArchivedClick(object sender, RoutedEventArgs e)
    {
        var includeArchived = ((ToggleButton)sender).IsChecked == true;

        ArchiveToggleIcon.Glyph = includeArchived ? "\uED1A" : "\uE890";

        MaterialsViewModel.IncludeArchived = includeArchived;
        MaterialsViewModel.CancelAndResetCst();
        var token = MaterialsViewModel.CancellationToken;

        if (!await MaterialsViewModel.HandleArchiveAsync() && !token.IsCancellationRequested)
        {
            ((ToggleButton)sender).IsChecked = !includeArchived;
            ArchiveToggleIcon.Glyph = !includeArchived ? "\uED1A" : "\uE890";
            MaterialsViewModel.IncludeArchived = !includeArchived;
        }
    }

    private async Task OpenGroupCardAsync(int id)
    {
        try
        {
            var dialog = new MaterialGroupCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, сancellationToken => dialog.ViewModel.LoadAsync(id, сancellationToken), CancellationToken);

            GroupsList.SelectedItem = MaterialGroupsViewModel.Groups.FirstOrDefault(g => g.Id == MaterialsViewModel.GroupId);
        }
        catch (Exception ex)
        {
            MaterialGroupsViewModel.ReportError($"Открытие карточки группы {id}", ex);
        }
    }

    //Методы для материалов
    private async void OnMaterialClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is MaterialDto material)
            await OpenMaterialCardAsync(material.Id);
    }

    private async Task OpenMaterialCardAsync(int id)
    {
        try
        {
            var dialog = new MaterialCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, CancellationToken => dialog.ViewModel.LoadAsync(id, CancellationToken), CancellationToken);

            if (dialog.RequestedMaterialId is { } requestedMaterialId)
            {
                var requestDialog = new PurchaseRequestCardContentDialog()
                {
                    XamlRoot = XamlRoot
                };

                await _cardOpeningService.ShowAsync(requestDialog, CancellationToken => requestDialog.ViewModel.LoadAsync(0, requestedMaterialId, CancellationToken), CancellationToken);
            }
        }
        catch (Exception ex)
        {
            MaterialsViewModel.ReportError($"Открытие карточки материала {id}", ex);
        }
    }

    public async Task RefreshAsync()
    {
        MaterialsViewModel.CancelAndResetCst();
        var token = MaterialsViewModel.CancellationToken;

        await MaterialGroupsViewModel.LoadAsync();

        GroupsList.SelectedItem = MaterialGroupsViewModel.Groups
            .FirstOrDefault(g => g.Id == MaterialsViewModel.GroupId);

        if (token.IsCancellationRequested)
            return;

        await MaterialsViewModel.LoadAsync(token);
    }

    private async void FindMaterials(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        MaterialsViewModel.NameFilter = string.IsNullOrWhiteSpace(args.QueryText) ? null : args.QueryText.Trim();
        MaterialsViewModel.CancelAndResetCst();

        await MaterialsViewModel.LoadAsync();
    }

    private async void OnMaterialSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || !string.IsNullOrEmpty(sender.Text) || MaterialsViewModel.NameFilter is null)
            return;

        MaterialsViewModel.NameFilter = null;
        MaterialsViewModel.CancelAndResetCst();
        await MaterialsViewModel.LoadAsync();
    }
}
