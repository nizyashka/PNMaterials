using PNMaterialsClient.Services;
using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class MaterialGroupCardViewModel : ViewModelBase
{
    private readonly ApiClient _api;

    public CancellationTokenSource Cts = new();
    private CancellationToken _cancellationToken => Cts.Token;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    private int _id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private AuditInfoDto? _auditInfo;

    public string Header => Id == 0
        ? "Новая группа материалов"
        : $"{Id} — {Name}";

    public MaterialGroupCardViewModel(ApiClient api, ILogger<MaterialGroupCardViewModel> logger, AuthService authService) : base(logger, authService)
    {
        _api = api;
    }

    public async Task<bool> LoadAsync(int id, CancellationToken cancellationToken = default)
    {
        bool loaded = false;

        if (id == 0)
        {
            Id = 0;
            Name = string.Empty;
            Description = string.Empty;
            IsEditMode = true;
            return true;
        }

        await RunAsync($"Загрузка группы {id}", async () =>
        {
            var group = await _api.GetMaterialGroupAsync(id, cancellationToken);

            if (group is null)
            {
                MessagesService.ShowWarning("Группа не найдена.");
                return;
            }

            Id = group.Id;
            Name = group.Name;
            Description = group.Description ?? string.Empty;
            AuditInfo = group.Audit;
            IsEditMode = false;

            loaded = true;
        }, cancellationToken);

        return loaded;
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
        var dto = new MaterialGroupEditDto
        {
            Name = Name,
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description
        };

        var errors = DtoValidator.Validate(dto);
        if (errors.Count > 0)
        {
            IsEditMode = true;
            MessagesService.ShowWarning(string.Join(Environment.NewLine, errors));
            return;
        }

        await RunAsync("Сохранение группы", async () =>
        {
            if (Id == 0)
            {
                var created = await _api.CreateMaterialGroupAsync(dto, _cancellationToken);
                Id = created.Id;
                AuditInfo = created.Audit;
                MessagesService.ShowSuccess("Группа создана.");
            }
            else
            {
                var edited = await _api.UpdateMaterialGroupAsync(Id, dto, _cancellationToken);
                AuditInfo = edited.Audit;
                MessagesService.ShowSuccess("Изменения сохранены.");
            }

            IsEditMode = false;
        }, _cancellationToken);
    }

    private bool CanRefresh() => Id != 0;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        bool loaded = await LoadAsync(Id, _cancellationToken);

        if (loaded)
            MessagesService.ShowSuccess("Данные обновлены.");
    }
}
