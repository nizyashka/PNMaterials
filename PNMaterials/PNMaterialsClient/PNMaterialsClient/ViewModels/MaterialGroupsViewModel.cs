using System.Collections.ObjectModel;
using PNMaterialsClient.Services;
using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class MaterialGroupsViewModel : ViewModelBase
{
    private readonly ApiClient _api;

    private CancellationTokenSource _cts = new();
    private CancellationToken _cancellationToken => _cts.Token;

    public ObservableCollection<MaterialGroupDto> Groups { get; } = new();

    public MaterialGroupsViewModel(ApiClient api, ILogger<MaterialGroupsViewModel> logger, AuthService authService) : base(logger, authService)
    {
        _api = api;
    }

    public async Task LoadAsync()
    {
        _cts.Cancel();
        _cts = new();

        await RunAsync("Загрузка списка групп", async () =>
        {
            var groups = await _api.GetMaterialGroupsAsync(_cancellationToken);

            Groups.Clear();
            foreach (var g in groups)
                Groups.Add(g);
        }, _cancellationToken);
    }
}
