using System.Collections.ObjectModel;
using PNMaterialsClient.Services;
using PNMaterialsContracts;

namespace PNMaterialsClient.ViewModels;

public partial class PurchaseRequestCardViewModel : ViewModelBase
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
    private string _number = string.Empty;

    [ObservableProperty]
    private string _createdAt = "—";

    [ObservableProperty]
    private DateTimeOffset _deliveryDate = DateTime.Today.AddMonths(1);

    [ObservableProperty]
    private string _statusText = "—";

    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private AuditInfoDto? _auditInfo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddItemCommand))]
    private string? _materialCodeTextBoxText;

    public ObservableCollection<RequestItemViewModel> Items { get; } = new();
    public ObservableCollection<StatusActionViewModel> StatusActions { get; } = new();

    public string Header => Id == 0
        ? "Новая заявка"
        : $"{Number} — заявка на закупку";

    public PurchaseRequestCardViewModel(ApiClient api, ILogger<PurchaseRequestCardViewModel> logger, AuthService authService) : base(logger, authService)
    {
        _api = api;
    }

    public async Task<bool> LoadAsync(int id, int? materialId = null, CancellationToken cancellationToken = default)
    {
        bool loaded = false;

        await RunAsync($"Загрузка заявки {id}", async () =>
        {
            var request = id == 0 ? null : await _api.GetPurchaseRequestAsync(id, cancellationToken);
            if (id != 0 && request is null)
            {
                MessagesService.ShowWarning("Заявка не найдена.");
                return;
            }

            if (request is null)
            {
                Id = 0;
                Number = string.Empty;
                CreatedAt = "—";
                StatusText = "—";
                DeliveryDate = DateTime.Today.AddMonths(1);

                Items.Clear();
                StatusActions.Clear();

                if (materialId.HasValue)
                    await PrefillMaterial(materialId.Value, cancellationToken);

                IsEditMode = true;
                loaded = true;

                return;
            }

            Apply(request);
            IsEditMode = false;

            loaded = true;
        }, cancellationToken);

        return loaded;
    }

    private void Apply(PurchaseRequestDto request)
    {
        Id = request.Id;
        Number = request.Number;
        CreatedAt = request.CreatedAt.ToString("dd.MM.yyyy HH:mm");
        DeliveryDate = request.DeliveryDate;
        StatusText = request.Status.Title;
        AuditInfo = request.Audit;

        Items.Clear();
        foreach (var source in request.Items)
        {
            var item = CreateItem(
                source.MaterialId,
                source.MaterialCode,
                source.MaterialName,
                source.UnitName,
                source.UnitAllowsFractions
            );

            item.Quantity = (double)source.Quantity;
            item.PositionText = source.PositionText ?? string.Empty;

            Items.Add(item);
        }

        BuildStatusActions(request);
    }

    private RequestItemViewModel CreateItem(
        int materialId,
        string materialCode,
        string materialName,
        string unitName,
        bool unitAllowsFractions)
    {
        var item = new RequestItemViewModel
        {
            MaterialId = materialId,
            MaterialCode = materialCode,
            MaterialName = materialName,
            UnitName = unitName,
            UnitAllowsFractions = unitAllowsFractions,
            IsEditMode = IsEditMode,
        };

        item.RemoveCommand = new RelayCommand(() => Items.Remove(item));
        return item;
    }

    private async Task PrefillMaterial(int materialId, CancellationToken cancellationToken)
    {
        MaterialDto? material = await _api.GetMaterialAsync(materialId, cancellationToken);

        if (material is null)
        {
            MessagesService.ShowWarning("Материал не найден.");
            return;
        }

        if (material.IsArchived)
        {
            MessagesService.ShowWarning("Материал архивирован.");
            return;
        }

        if (Items.Count == 0)
            Items.Add(CreateItem(
                material.Id,
                material.Code,
                material.Name,
                material.UnitName,
                material.UnitAllowsFractions
            ));
    }

    private void BuildStatusActions(PurchaseRequestDto request)
    {
        StatusActions.Clear();

        foreach (var target in request.AllowedTransitions)
        {
            var targetId = target.Id;

            StatusActions.Add(new StatusActionViewModel(
                ActionText(request.Status.Code, target.Code),
                new AsyncRelayCommand(() => ChangeStatusAsync(targetId), canExecute: () => !IsEditMode)));
        }
    }

    private static string ActionText(string currentCode, string targetCode) => targetCode switch
    {
        "ВРБТ" => currentCode == "ВПЛН" ? "Вернуть в работу" : "Направить в закупку",
        "ВПЛН" => "Закуплено",
        "УДЛН" => "Удалить",
        "СЗДН" => "Восстановить",
        _ => targetCode
    };

    private async Task ChangeStatusAsync(int statusId)
    {
        if (!IsAuthorized(PNRoles.ReadAndWrite))
            return;

        await RunAsync($"Смена статуса заявки {Id}", async () =>
        {
            var updated = await _api.ChangeRequestStatusAsync(Id, statusId, _cancellationToken);
            Apply(updated);
            MessagesService.ShowSuccess($"Статус изменён на {updated.Status.Code}.");
        }, _cancellationToken);
    }

    private bool CanAddItem() => MaterialCodeTextBoxText?.Trim().Length == 8;

    [RelayCommand(CanExecute = nameof(CanAddItem))]
    private async Task AddItemAsync()
    {
        await RunAsync("", async () =>
        {
            MaterialDto? material = await _api.GetMaterialByCodeAsync(MaterialCodeTextBoxText!.Trim(), _cancellationToken);

            if (material == null)
            {
                MessagesService.ShowWarning("Материал не найден.");
                return;
            }

            if (material.IsArchived)
            {
                MessagesService.ShowWarning("Материал архивирован.");
                return;
            }

            Items.Add(CreateItem(
                material.Id,
                material.Code,
                material.Name,
                material.UnitName,
                material.UnitAllowsFractions
            ));
        }, _cancellationToken);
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
        var dto = new PurchaseRequestEditDto
        {
            DeliveryDate = DeliveryDate.Date,
            Items = Items.Select(i => new PurchaseRequestItemEditDto
            {
                MaterialId = i.MaterialId ?? 0,
                Quantity = double.IsNaN(i.Quantity) ? 0 : (decimal)i.Quantity,
                PositionText = string.IsNullOrWhiteSpace(i.PositionText) ? null : i.PositionText
            }).ToList()
        };

        var quantityErrors = Items
            .Zip(dto.Items)
            .Where(pair => pair.Second.Quantity is >= 0.01m and <= 999_999.99m
                && !QuantityRules.IsValid(pair.Second.Quantity, pair.First.UnitAllowsFractions))
            .Select(pair => pair.First.UnitAllowsFractions
                ? $"Количество материала «{pair.First.MaterialName}» ({pair.First.UnitName}) должно быть от 0,01 до 999 999,99, не больше двух знаков после запятой."
                : $"Количество материала «{pair.First.MaterialName}» ({pair.First.UnitName}) должно быть целым числом от 1 до 999 999.");

        var errors = DtoValidator.Validate(dto)
            .Concat(dto.Items.SelectMany(DtoValidator.Validate))
            .Concat(quantityErrors)
            .Distinct()
            .ToList();

        if (errors.Count > 0)
        {
            IsEditMode = true;
            MessagesService.ShowWarning(string.Join(Environment.NewLine, errors));
            return;
        }

        await RunAsync("Сохранение заявки", async () =>
        {
            if (Id == 0)
            {
                var created = await _api.CreatePurchaseRequestAsync(dto, _cancellationToken);
                Apply(created);
                MessagesService.ShowSuccess($"Заявка создана, номер {created.Number}.");
            }
            else
            {
                var edited = await _api.UpdatePurchaseRequestAsync(Id, dto, _cancellationToken);
                Apply(edited);

                MessagesService.ShowSuccess("Изменения сохранены.");
            }

            IsEditMode = false;
        }, _cancellationToken);
    }

    private bool CanRefresh() => Id != 0;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        bool loaded = await LoadAsync(Id, cancellationToken: _cancellationToken);

        if (loaded)
            MessagesService.ShowSuccess("Данные обновлены.");
    }

    partial void OnIsEditModeChanged(bool value)
    {
        foreach (var item in Items)
            item.IsEditMode = value;

        foreach (var action in StatusActions)
            action.Command.NotifyCanExecuteChanged();
    }
}
