using PNMaterialsClient.ViewModels;
using PNMaterialsClient.Views.Dialogs;
using PNMaterialsClient.Views.Interfaces;
using PNMaterialsContracts;

namespace PNMaterialsClient.Views;

public sealed partial class ReportPage : Page, IRefreshablePage
{
    public ReportViewModel ReportViewModel { get; }

    private Visibility ShowBeforeReportSearch(bool hasReportResult)
        => hasReportResult ? Visibility.Collapsed : Visibility.Visible;

    public ReportPage()
    {
        this.InitializeComponent();
        ReportViewModel = App.Services.GetRequiredService<ReportViewModel>();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await ReportViewModel.LoadAsync();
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

            if (!await dialog.ViewModel.LoadAsync(id))
                return;

            await dialog.ShowAsync();
            await ReportViewModel.SearchCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ReportViewModel.ReportError($"Открытие карточки заявки {id}", ex);
        }
    }

    public async Task RefreshAsync()
    {
        await ReportViewModel.LoadAsync();
        await ReportViewModel.SearchAsync();
    }
}
