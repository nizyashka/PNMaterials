using System.Collections.ObjectModel;
using PNMaterialsClient.Services;
using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class MaterialsViewModel : ViewModelBase
{
    private readonly ApiClient _api;

    private (int? GroupId, string? NameFilter)? _loadedFilter;

    public CancellationTokenSource Cts { get; set; } = new();
    public CancellationToken CancellationToken => Cts.Token;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGroupSelected))]
    private int? _groupId;

    public bool IsGroupSelected => GroupId.HasValue;
    public bool IncludeArchived { get; set; }
    public string? NameFilter { get; set; }

    public ObservableCollection<MaterialDto> Materials { get; } = new();
    private List<MaterialDto>? _cachedArchivedMaterials = null;

    public MaterialsViewModel(ApiClient api, ILogger<MaterialsViewModel> logger, AuthService authService) : base(logger, authService)
    {
        _api = api;
    }

    private void CancelAndResetCst()
    {
        Cts.Cancel();
        Cts = new();
    }

    public async Task<bool> LoadAsync(CancellationToken cancellationToken = default)
    {
        CancelAndResetCst();

        bool loaded = false;
        var token = cancellationToken == default ? CancellationToken : cancellationToken;

        if (GroupId is not { } requestedGroupId)
            return loaded;

        var filter = new MaterialFilterDto
        {
            GroupId = requestedGroupId,
            MaterialName = NameFilter,
            IncludeArchived = IncludeArchived
        };

        await RunAsync("Загрузка списка материалов", async () =>
        {
            var materials = await _api.GetMaterialsAsync(filter, token);

            Materials.Clear();

            foreach (var material in materials)
                Materials.Add(material);

            _cachedArchivedMaterials = filter.IncludeArchived
             ? materials.Where(material => material.IsArchived).ToList()
             : null;

            _loadedFilter = (filter.GroupId, filter.MaterialName);

            loaded = true;
        }, token);

        return loaded;
    }

    public async Task<bool> HandleArchiveAsync()
    {
        CancelAndResetCst();

        if (_loadedFilter != (GroupId, NameFilter))
            return await LoadAsync();

        if (!IncludeArchived)
        {
            for (var i = Materials.Count - 1; i >= 0; i--)
            {
                if (Materials[i].IsArchived)
                    Materials.RemoveAt(i);
            }

            return true;
        }

        if (_cachedArchivedMaterials is not { } archived)
            return await LoadAsync();

        var sorted = Materials
            .Where(material => !material.IsArchived)
            .Concat(archived)
            .OrderBy(material => material.Code)
            .ToList();

        Materials.Clear();

        foreach (var material in sorted)
            Materials.Add(material);

        return true;
    }
}
