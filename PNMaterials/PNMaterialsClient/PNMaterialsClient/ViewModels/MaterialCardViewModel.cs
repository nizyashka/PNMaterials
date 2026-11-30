using System.Collections.ObjectModel;
using PNMaterialsClient.Services;
using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class MaterialCardViewModel : ViewModelBase
{
    private readonly ApiClient _api;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    [NotifyPropertyChangedFor(nameof(CanCreateRequest))]
    [NotifyCanExecuteChangedFor(nameof(ToggleArchiveCommand))]
    private int _id;

    public bool CanCreateRequest => Id != 0 && !IsEditMode && !IsArchived;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    private string _code = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private UnitDto? _selectedUnit;

    [ObservableProperty]
    private MaterialGroupDto? _selectedGroup;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCreateRequest))]
    [NotifyCanExecuteChangedFor(nameof(ToggleArchiveCommand))]
    private bool _isEditMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    [NotifyPropertyChangedFor(nameof(CanCreateRequest))]
    private bool _isArchived;

    [ObservableProperty]
    private AuditInfoDto? _auditInfo;

    public ObservableCollection<UnitDto> Units { get; } = new();
    public ObservableCollection<MaterialGroupDto> Groups { get; } = new();

    public string Header => Id == 0
        ? "Новый материал"
        : $"{Code} — {Name}{(IsArchived ? " (в архиве)" : string.Empty)}";

    public CancellationTokenSource Cts = new();
    private CancellationToken CancellationToken => Cts.Token;

    public MaterialCardViewModel(ApiClient api, ILogger<MaterialCardViewModel> logger, AuthService authService) : base(logger, authService)
    {
        _api = api;
    }

    public async Task<bool> LoadAsync(int id, CancellationToken cancellationToken = default)
    {
        bool loaded = false;

        await RunAsync($"Загрузка материала {id}", async () =>
        {
            var material = id == 0 ? null : await _api.GetMaterialAsync(id, cancellationToken);
            if (id != 0 && material is null)
            {
                MessagesService.ShowWarning("Материал не найден.");
                return;
            }

            await LoadReferencesAsync(cancellationToken);

            if (material is null)
            {
                Id = 0;
                Code = string.Empty;
                Name = string.Empty;
                Description = string.Empty;
                SelectedUnit = null;
                SelectedGroup = null;
                AuditInfo = null;
                IsEditMode = true;

                loaded = true;

                return;
            }

            Id = material.Id;
            Code = material.Code;
            Name = material.Name;
            Description = material.Description ?? string.Empty;
            IsArchived = material.IsArchived;
            SelectedUnit = Units.FirstOrDefault(u => u.Id == material.UnitId);
            SelectedGroup = Groups.FirstOrDefault(g => g.Id == material.GroupId);
            AuditInfo = material.Audit;
            IsEditMode = false;

            loaded = true;
        }, cancellationToken);

        return loaded;
    }

    private async Task LoadReferencesAsync(CancellationToken cancellationToken = default)
    {
        var units = await _api.GetUnitsAsync(cancellationToken);
        var groups = await _api.GetMaterialGroupsAsync(cancellationToken);

        Units.Clear();
        Groups.Clear();

        foreach (var u in units)
            Units.Add(u);

        foreach (var g in groups)
            Groups.Add(g);
    }

    [RelayCommand]
    private void Edit()
    {
        if (IsAuthorized(PNRoles.ReadAndWrite))
            IsEditMode = true;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var dto = new MaterialEditDto
        {
            Name = Name,
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description,
            UnitId = SelectedUnit?.Id ?? 0,
            GroupId = SelectedGroup?.Id ?? 0
        };

        var errors = DtoValidator.Validate(dto);
        if (errors.Count > 0)
        {
            IsEditMode = true;

            foreach (var error in errors)
            {
                MessagesService.ShowWarning(error);
            }

            return;
        }

        await RunAsync("Сохранение материала", async () =>
        {
            if (Id == 0)
            {
                MaterialDto created = await _api.CreateMaterialAsync(dto, CancellationToken);

                Id = created.Id;
                Code = created.Code;
                AuditInfo = created.Audit;
                MessagesService.ShowSuccess($"Материал создан, код {created.Code}.");
            }
            else
            {
                MaterialDto updated = await _api.UpdateMaterialAsync(Id, dto, CancellationToken);

                AuditInfo = updated.Audit;
                MessagesService.ShowSuccess("Изменения сохранены.");
            }

            IsEditMode = false;
        }, CancellationToken);
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (Id != 0)
        {
            bool loaded = await LoadAsync(Id, CancellationToken);

            if (loaded)
                MessagesService.ShowSuccess("Данные обновлены.");

            return;
        }

        var unitId = SelectedUnit?.Id;
        var groupId = SelectedGroup?.Id;

        await RunAsync("Обновление справочников", async () =>
        {
            await LoadReferencesAsync(CancellationToken);
            SelectedUnit = Units.FirstOrDefault(u => u.Id == unitId);
            SelectedGroup = Groups.FirstOrDefault(g => g.Id == groupId);
            MessagesService.ShowSuccess("Справочники обновлены.");
        }, CancellationToken);
    }

    private bool CanArchive() => Id != 0 && !IsEditMode;
    [RelayCommand(CanExecute = nameof(CanArchive))]
    private async Task ToggleArchiveAsync()
    {
        if (!IsAuthorized(PNRoles.ReadAndWrite))
            return;

        await RunAsync(IsArchived ? "Восстановление материала" : "Архивирование материала", async () =>
        {
            var result = IsArchived ? await _api.RestoreMaterialAsync(Id, CancellationToken) : await _api.ArchiveMaterialAsync(Id, CancellationToken);
            IsArchived = result.IsArchived;
            AuditInfo = result.Audit;
            MessagesService.ShowSuccess(IsArchived ? "Материал перемещен в архив." : "Материал восстановлен из архива.");
        }, CancellationToken);
    }
}
