using System.Collections.ObjectModel;
using PNMaterialsClient.Services;
using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class MaterialsViewModel : ViewModelBase
{
    private readonly ApiClient _api;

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

    public async Task LoadAsync()
    {
        if (GroupId is not { } requestedGroupId)
            return;

        await RunAsync("Загрузка списка материалов", async () =>
        {
            var materials = await _api.GetMaterialsAsync(new MaterialFilterDto { GroupId = GroupId, IncludeArchived = IncludeArchived, MaterialName = NameFilter });

            if (GroupId != requestedGroupId)
                return;

            Materials.Clear();
            _cachedArchivedMaterials = IncludeArchived ? new() : null;

            foreach (var m in materials)
            {
                Materials.Add(m);

                if (IncludeArchived && m.IsArchived)
                    _cachedArchivedMaterials?.Add(m);
            }
        });
    }

    public async void HandleArchive()
    {
        if (IncludeArchived)
            if (_cachedArchivedMaterials is { } archived)
            {
                var sorted = Materials
                    .Where(material => !material.IsArchived)
                    .Concat(archived)
                    .OrderBy(material => material.Code)
                    .ToList();

                Materials.Clear();

                foreach (var material in sorted)
                    Materials.Add(material);
            }
            else
            {
                await LoadAsync();
            }
        else
        {
            for (var i = Materials.Count - 1; i >= 0; i--)
            {
                if (Materials[i].IsArchived)
                    Materials.RemoveAt(i);
            }
        }
    }
}
