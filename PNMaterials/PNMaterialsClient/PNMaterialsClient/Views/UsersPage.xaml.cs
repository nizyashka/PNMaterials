using PNMaterialsClient.Services;
using PNMaterialsClient.ViewModels;
using PNMaterialsClient.Views.Dialogs;
using PNMaterialsClient.Views.Interfaces;
using PNMaterialsContracts;
using WinUI.TableView;

namespace PNMaterialsClient.Views;

public sealed partial class UsersPage : Page, IRefreshablePage
{
    public UsersViewModel ViewModel { get; }
    private readonly CardOpeningService _cardOpeningService;

    public CancellationTokenSource Cts { get; set; } = new();
    public CancellationToken CancellationToken => Cts.Token;

    public Predicate<TableViewConditionalCellStyleContext> IsBlockedUser { get; } =
        context => context.DataItem is UserDto { IsBlocked: true };

    public UsersPage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<UsersViewModel>();
        _cardOpeningService = App.Services.GetRequiredService<CardOpeningService>();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await ViewModel.LoadAsync();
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

    public async Task RefreshAsync()
    {
        await ViewModel.LoadAsync();
    }

    private async void OnUserClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is UserDto user)
            await OpenUserCardAsync(user.Id);
    }

    private async Task OpenUserCardAsync(int id)
    {
        try
        {
            var dialog = new UserCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, cancellationToken => dialog.ViewModel.LoadAsync(id, cancellationToken), CancellationToken);
        }
        catch (Exception ex)
        {
            ViewModel.ReportError($"Открытие карточки пользователя {id}", ex);
        }
    }
}
