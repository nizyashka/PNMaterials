using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PNMaterialsContracts;
using PNMaterialsDomain;
using PNMaterialsDomain.Entities;
using PNMaterialsInfrastructure;
using PNMaterialsInfrastructure.Services;
using System.Security.Claims;

namespace PNMaterialsAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PurchaseRequestsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IRequestNumberGenerator _numberGenerator;

    public PurchaseRequestsController(AppDbContext db, IRequestNumberGenerator numberGenerator)
    {
        _db = db;
        _numberGenerator = numberGenerator;
    }

    // Список заявок
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PurchaseRequestDto>>> GetAll(CancellationToken cancellationToken = default)
    {
        var requests = await QueryWithIncludes()
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(requests.Select(ToDto).ToList());
    }

    [HttpPost("by-ids")]
    public async Task<ActionResult<IEnumerable<PurchaseRequestDto>>> GetListById(IEnumerable<int> ids, CancellationToken cancellationToken)
    {
        var requestedIds = ids.Distinct().ToArray();

        var requests = await QueryWithIncludes().Where(request => requestedIds.Contains(request.Id)).OrderBy(r => r.Number).ToListAsync(cancellationToken);

        if (requests.Count != requestedIds.Length)
            return NotFound();

        return Ok(requests.Select(ToDto).ToList());
    }

    // Одна заявка
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PurchaseRequestDto>> GetById(int id, CancellationToken cancellationToken = default)
    {
        var request = await QueryWithIncludes().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (request is null)
            return NotFound();

        return Ok(ToDto(request));
    }

    // Создать заявку
    [HttpPost]
    [Authorize(Roles = PNRoles.ReadAndWrite)]
    public async Task<ActionResult<PurchaseRequestDto>> Create(PurchaseRequestEditDto dto, CancellationToken cancellationToken)
    {
        var deliveryDate = dto.DeliveryDate?.Date ?? DateTime.Today.AddMonths(1);

        if (deliveryDate < DateTime.Today)
            return Problem(detail: "Дата поставки не может быть в прошлом.", statusCode: StatusCodes.Status400BadRequest);

        var error = await ValidateItemsAsync(dto.Items, cancellationToken);
        if (error is not null)
            return Problem(detail: error, statusCode: StatusCodes.Status400BadRequest);

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int id))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося создать заявку.", statusCode: StatusCodes.Status500InternalServerError);

        var request = new PurchaseRequest
        {
            Number = await _numberGenerator.NextAsync(cancellationToken),
            CreatedAt = DateTime.Now,
            DeliveryDate = deliveryDate,
            Status = RequestStatus.Created,
            Items = dto.Items.Select(i => new PurchaseRequestItem
            {
                MaterialId = i.MaterialId,
                Quantity = i.Quantity,
                PositionText = i.PositionText
            }).ToList(),
            Audit = new AuditInfo
            {
                CreatedByUserId = id,
                CreatedAt = DateTime.Now
            }
        };

        _db.PurchaseRequests.Add(request);
        await _db.SaveChangesAsync(cancellationToken);

        var created = await QueryWithIncludes().FirstAsync(r => r.Id == request.Id, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = request.Id }, ToDto(created));
    }

    // Изменить заявку (дата поставки и состав позиций)
    [HttpPut("{id:int}")]
    [Authorize(Roles = PNRoles.ReadAndWrite)]
    public async Task<ActionResult<PurchaseRequestDto>> Update(int id, PurchaseRequestEditDto dto, CancellationToken cancellationToken)
    {
        var request = await _db.PurchaseRequests
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request is null)
            return NotFound();

        var deliveryDate = dto.DeliveryDate?.Date ?? request.DeliveryDate.Date;

        var currentItems = request.Items
            .Select(i => (i.MaterialId, i.Quantity, i.PositionText))
            .OrderBy(i => i.MaterialId)
            .ThenBy(i => i.Quantity)
            .ThenBy(i => i.PositionText, StringComparer.Ordinal);

        var incomingItems = dto.Items
            .Select(i => (i.MaterialId, i.Quantity, i.PositionText))
            .OrderBy(i => i.MaterialId)
            .ThenBy(i => i.Quantity)
            .ThenBy(i => i.PositionText, StringComparer.Ordinal);

        var itemsChanged = !currentItems.SequenceEqual(incomingItems);

        if (deliveryDate == request.DeliveryDate.Date && !itemsChanged)
            return await GetById(id, cancellationToken);

        if (deliveryDate < DateTime.Today)
            return Problem(detail: "Дата поставки не может быть в прошлом.", statusCode: StatusCodes.Status400BadRequest);

        var error = await ValidateItemsAsync(dto.Items, cancellationToken);
        if (error is not null)
            return Problem(detail: error, statusCode: StatusCodes.Status400BadRequest);

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося создать заявку.", statusCode: StatusCodes.Status500InternalServerError);

        request.DeliveryDate = deliveryDate;

        if (itemsChanged)
        {
            request.Items.Clear();
            foreach (var i in dto.Items)
            {
                request.Items.Add(new PurchaseRequestItem
                {
                    MaterialId = i.MaterialId,
                    Quantity = i.Quantity,
                    PositionText = i.PositionText
                });
            }
        }

        request.Audit = request.Audit with { EditedByUserId = userId, EditedAt = DateTime.Now };

        await _db.SaveChangesAsync(cancellationToken);

        var updated = await QueryWithIncludes().FirstAsync(r => r.Id == id, cancellationToken);
        return Ok(ToDto(updated));
    }

    // Сменить статус
    [HttpPost("{id:int}/status")]
    [Authorize(Roles = PNRoles.ReadAndWrite)]
    public async Task<ActionResult<PurchaseRequestDto>> ChangeStatus(int id, RequestStatusChangeDto dto, CancellationToken cancellationToken)
    {
        var request = await _db.PurchaseRequests.FindAsync(id, cancellationToken);
        if (request is null)
            return NotFound();

        var target = (RequestStatus)dto.StatusId;
        if (!Enum.IsDefined(target))
            return Problem(detail: "Некорректный статус.", statusCode: StatusCodes.Status400BadRequest);

        if (!RequestStatusRules.CanTransition(request.Status, target))
            return Problem(
                detail: $"Переход {RequestStatusInfo.GetCode(request.Status)} → " +
                        $"{RequestStatusInfo.GetCode(target)} не разрешён.",
                statusCode: StatusCodes.Status409Conflict);

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося создать заявку.", statusCode: StatusCodes.Status500InternalServerError);

        request.Status = target;
        request.Audit = request.Audit with { EditedByUserId = userId, EditedAt = DateTime.Now };

        await _db.SaveChangesAsync(cancellationToken);

        var updated = await QueryWithIncludes().FirstAsync(r => r.Id == id, cancellationToken);
        return Ok(ToDto(updated));
    }

    [HttpGet("statuses")]
    public ActionResult<IEnumerable<RequestStatusDto>> GetStatuses()
        => Ok(Enum.GetValues<RequestStatus>().Select(ToStatusDto).ToList());

    // Вспомогательные методы

    private IQueryable<PurchaseRequest> QueryWithIncludes()
        => _db.PurchaseRequests
            .AsNoTracking()
            .Include(r => r.Items)
                .ThenInclude(i => i.Material)
                    .ThenInclude(m => m.Unit);

    private async Task<string?> ValidateItemsAsync(List<PurchaseRequestItemEditDto> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
            return "Заявка должна содержать хотя бы одну позицию.";

        var ids = items.Select(i => i.MaterialId).Distinct().ToList();

        var materials = await _db.Materials
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.Id, m.Name, UnitName = m.Unit.Name, m.Unit.AllowsFractions, m.IsArchived })
            .ToDictionaryAsync(m => m.Id, cancellationToken);

        var missing = ids.Where(id => !materials.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            return $"Материалы не найдены: {string.Join(", ", missing)}.";

        if (materials.Values.Count(m => m.IsArchived) > 0)
            return "Заявка не должна содержать архивированные материалы.";

        foreach (var item in items)
        {
            var material = materials[item.MaterialId];

            if (!QuantityRules.IsValid(item.Quantity, material.AllowsFractions))
                return material.AllowsFractions
                    ? $"Количество материала «{material.Name}» ({material.UnitName}) должно быть от 0,01 до 999 999,99, не больше двух знаков после запятой."
                    : $"Количество материала «{material.Name}» ({material.UnitName}) должно быть целым числом от 1 до 999 999.";
        }

        return null;
    }

    private PurchaseRequestDto ToDto(PurchaseRequest r) => new()
    {
        Id = r.Id,
        Number = r.Number,
        CreatedAt = r.CreatedAt,
        DeliveryDate = r.DeliveryDate,
        Status = ToStatusDto(r.Status),
        AllowedTransitions = RequestStatusRules.AllowedTargets(r.Status)
            .Select(ToStatusDto)
            .ToList(),
        Items = r.Items.Select(i => new PurchaseRequestItemDto
        {
            Id = i.Id,
            MaterialId = i.MaterialId,
            MaterialCode = i.Material.Code,
            MaterialName = i.Material.Name,
            UnitName = i.Material.Unit.Name,
            UnitAllowsFractions = i.Material.Unit.AllowsFractions,
            Quantity = i.Quantity,
            PositionText = i.PositionText
        }).ToList(),
        Audit = new AuditInfoDto
        {

            CreatedByDisplayName = r.Audit.CreatedByUserId == null ? "Система" : _db.Users
                    .Where(u => u.Id == r.Audit.CreatedByUserId)
                    .Select(u => u.LastName + " " + u.FirstName)
                    .FirstOrDefault() ?? "Пользователь не найден",

            CreatedAt = r.Audit.CreatedAt,

            EditedByDisplayName = _db.Users
                    .Where(u => u.Id == r.Audit.EditedByUserId)
                    .Select(u => u.LastName + " " + u.FirstName)
                    .FirstOrDefault(),

            EditedAt = r.Audit.EditedAt
        }
    };

    private static RequestStatusDto ToStatusDto(RequestStatus status) => new()
    {
        Id = (int)status,
        Code = RequestStatusInfo.GetCode(status),
        Name = RequestStatusInfo.GetName(status)
    };
}