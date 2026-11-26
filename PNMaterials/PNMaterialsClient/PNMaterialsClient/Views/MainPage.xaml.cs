using Microsoft.UI;
using PNMaterialsClient.Navigation;
using PNMaterialsClient.Services;
using PNMaterialsClient.ViewModels;
using PNMaterialsClient.Views.Dialogs;
using PNMaterialsClient.Views.Interfaces;
using PNMaterialsContracts;

namespace PNMaterialsClient.Views;

public sealed partial class MainPage : Page
{
    private readonly List<NavItem> _navItems =
    [
        new NavFolder
        {
            Title = "Справочники",
            Children =
            [
                new NavPage { Title = "Группы и материалы", PageType = typeof(MaterialsSplitPage) },
            ]
        },
        new NavFolder
        {
            Title = "Отчеты",
            Children =
            [
                new NavPage { Title = "Отчет по заявкам на закупку", PageType = typeof(ReportPage) },
            ]
        },
        new NavPage { Title = "Пользователи", PageType = typeof(UsersPage), RequiredRole = PNRoles.Admin }
    ];

    private readonly Dictionary<Type, Button> _sectionByPage = [];
    private MainViewModel ViewModel { get; }
    private readonly CardOpeningService _cardOpeningService;
    public CancellationTokenSource Cts { get; set; } = new();
    public CancellationToken CancellationToken => Cts.Token;

    public MainPage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<MainViewModel>();
        _cardOpeningService = App.Services.GetRequiredService<CardOpeningService>();
        BuildMenu();
        ContentFrame.Navigated += OnContentFrameNavigated;
        ContentFrame.Navigate(typeof(MaterialsSplitPage));
    }

    private void BuildMenu()
    {
        foreach (var rootItem in _navItems)
        {
            var menuButton = new Button
            {
                Content = rootItem.Title
            };

            if (rootItem is NavFolder parentItem)
            {
                var menuFlyout = new MenuFlyout();

                foreach (var page in parentItem.Children.OfType<NavPage>())
                {
                    var flyoutItem = new MenuFlyoutItem
                    {
                        Text = page.Title,
                        Tag = page
                    };

                    flyoutItem.Click += OnMenuItemClick;
                    menuFlyout.Items.Add(flyoutItem);
                    _sectionByPage[page.PageType] = menuButton;
                }

                menuButton.Flyout = menuFlyout;
            }

            if (rootItem is NavPage pageItem)
            {
                menuButton.Tag = pageItem;
                menuButton.Click += OnMenuItemClick;
                _sectionByPage[pageItem.PageType] = menuButton;
            }

            MainMenu.Items.Add(menuButton);
        }
    }

    private async void OnMenuItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: NavPage page } && ContentFrame.CurrentSourcePageType != page.PageType)
        {
            if (!ViewModel.IsAuthorized(page.RequiredRole))
                return;

            ContentFrame.Navigate(page.PageType);
        }
    }

    private async void OnRefreshButtonClick(object sender, RoutedEventArgs e)
    {
        await RefreshCurrentPageAsync();
    }

    private async Task RefreshCurrentPageAsync()
    {
        if (ContentFrame.Content is IRefreshablePage page)
            await page.RefreshAsync();
    }

    private void OnContentFrameNavigated(object sender, NavigationEventArgs e)
    {
        Cts.Cancel();
        Cts = new();

        ContentFrame.BackStack.Clear();
        ContentFrame.ForwardStack.Clear();

        if (_sectionByPage.TryGetValue(e.SourcePageType, out var section))
            HighlightSection(section);
    }

    private void HighlightSection(Button active)
    {
        var accent = (Brush)Application.Current.Resources["AccentBrush"];

        foreach (var item in MainMenu.Items.OfType<Button>())
        {
            var isActive = item == active;
            item.BorderBrush = isActive ? accent : new SolidColorBrush(Colors.Transparent);
        }
    }

    private async void OnCreateRequestClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ViewModel.IsAuthorized(PNRoles.ReadAndWrite))
                return;

            var dialog = new PurchaseRequestCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, cancellationToken => dialog.ViewModel.LoadAsync(0, cancellationToken: cancellationToken), CancellationToken);
        }
        catch (Exception ex)
        {
            ViewModel.ReportError("Открытие карточки заявки", ex);
        }
    }

    private async void OnCreateGroupClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ViewModel.IsAuthorized(PNRoles.ReadAndWrite))
                return;

            var dialog = new MaterialGroupCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, cancellationToken => dialog.ViewModel.LoadAsync(0, cancellationToken: cancellationToken), CancellationToken);
        }
        catch (Exception ex)
        {
            ViewModel.ReportError("Открытие карточки группы", ex);
        }
    }

    private async void OnCreateMaterialClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ViewModel.IsAuthorized(PNRoles.ReadAndWrite))
                return;

            var dialog = new MaterialCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, cancellationToken => dialog.ViewModel.LoadAsync(0, cancellationToken: cancellationToken), CancellationToken);

            if (dialog.RequestedMaterialId is { } requestedMaterialId)
            {
                var requestDialog = new PurchaseRequestCardContentDialog()
                {
                    XamlRoot = XamlRoot
                };

                await _cardOpeningService.ShowAsync(requestDialog, 
                    cancellationToken => requestDialog.ViewModel.LoadAsync(0, requestedMaterialId, cancellationToken: cancellationToken), 
                    CancellationToken);
            }
        }
        catch (Exception ex)
        {
            ViewModel.ReportError("Открытие карточки материала", ex);
        }
    }

    private async void OnCreateUserClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ViewModel.IsAuthorized(PNRoles.Admin))
                return;

            var dialog = new UserCardContentDialog()
            {
                XamlRoot = XamlRoot
            };

            await _cardOpeningService.ShowAsync(dialog, cancellationToken => dialog.ViewModel.LoadAsync(0, cancellationToken: cancellationToken), CancellationToken);
        }
        catch (Exception ex)
        {
            ViewModel.ReportError("Открытие карточки пользователя", ex);
        }
    }
}
