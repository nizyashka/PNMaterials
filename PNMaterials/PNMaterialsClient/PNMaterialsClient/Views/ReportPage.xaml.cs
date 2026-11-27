using PNMaterialsClient.Services;
using PNMaterialsClient.ViewModels;
using PNMaterialsClient.Views.Dialogs;
using PNMaterialsClient.Views.Interfaces;
using PNMaterialsContracts;

namespace PNMaterialsClient.Views;

public sealed partial class ReportPage : Page, IRefreshablePage
{
    public ReportViewModel ReportViewModel { get; }
    private readonly CardOpeningService _cardOpeningService;

    public CancellationTokenSource Cts { get; set; } = new();
    public CancellationToken CancellationToken => Cts.Token;

    private Visibility ShowBeforeReportSearch(bool hasReportResult)
        => hasReportResult ? Visibility.Collapsed : Visibility.Visible;

    public ReportPage()
    {
        this.InitializeComponent();
        ReportViewModel = App.Services.GetRequiredService<ReportViewModel>();
        _cardOpeningService = App.Services.GetRequiredService<CardOpeningService>();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await ReportViewModel.LoadAsync();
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

    private void OnStatusesFlyoutClosed(object sender, object e)
        => ReportViewModel.RefreshStatusesSummary();

    private async void OnRequestClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PurchaseRequestReportRowDto request)
            await OpenCardAsync(request.Id);
    }

    private async Task OpenCardAsync(int id)
    {
        try
        {
            var dialog = new PurchaseRequestCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, cancellationToken => dialog.ViewModel.LoadAsync(id, cancellationToken: cancellationToken), CancellationToken);
        }
        catch (Exception ex)
        {
            ReportViewModel.ReportError($"Открытие карточки заявки {id}", ex);
        }
    }

    public async Task RefreshAsync()
    {
        if (ReportViewModel.HasReportResult)
            await ReportViewModel.SearchAsync();
    }
}
