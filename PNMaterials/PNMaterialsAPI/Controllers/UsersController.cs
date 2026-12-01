using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PNMaterialsContracts;
using PNMaterialsInfrastructure;
using PNMaterialsInfrastructure.Identity;
using System.Security.Claims;
using PNMaterialsDomain.Entities;

namespace PNMaterialsAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = PNRoles.Admin)]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<PNUser> _userManager;

    public UsersController(AppDbContext db, UserManager<PNUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    private ActionResult? EnsureSuccess(IdentityResult result, string operation)
    {
        if (result.Succeeded)
            return null;

        var errors = result.Errors.ToArray();

        if (errors.Any(e => e.Code is nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            return Problem("Данные пользователя устарели.", statusCode: StatusCodes.Status409Conflict);

        if (errors.Any(e => e.Code is nameof(IdentityErrorDescriber.UserAlreadyInRole)))
            return Problem("У пользователя уже есть такая роль.", statusCode: StatusCodes.Status409Conflict);

        if (errors.Any(e => e.Code is nameof(IdentityErrorDescriber.UserNotInRole)))
            return Problem("У пользователя нет такой роли.", statusCode: StatusCodes.Status409Conflict);

        if (errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateUserName)))
            return Problem("Этот логин уже занят. Введите другой.", statusCode: StatusCodes.Status409Conflict);

        if (errors.Any(e => e.Code is nameof(IdentityErrorDescriber.InvalidUserName)))
            return Problem("Логин пуст или содержит недопустимые символы.", statusCode: StatusCodes.Status400BadRequest);

        if (errors.Any(e => e.Code is nameof(IdentityErrorDescriber.PasswordTooShort)))
            return Problem($"Пароль должен содержать не менее {_userManager.Options.Password.RequiredLength} символов.", statusCode: StatusCodes.Status400BadRequest);

        var details = string.Join("; ", errors.Select(e => $"{e.Code}: {e.Description}"));

        throw new InvalidOperationException($"{operation}: {details}");
    }

    private async Task<UserDto> ToDto(PNUser user, CancellationToken cancellationToken)
        => new UserDto
        {
            Id = user.Id,
            Username = user.UserName!,
            FirstName = user.FirstName,
            LastName = user.LastName,
            MiddleName = user.MiddleName,
            IsBlocked = user.IsBlocked,
            Roles = (await _userManager.GetRolesAsync(user)).ToList(),
            Audit = new AuditInfoDto
            {
                CreatedByDisplayName = user.Audit.CreatedByUserId == null ? "Система" : await _db.Users
                    .Where(u => u.Id == user.Audit.CreatedByUserId)
                    .Select(u => u.LastName + " " + u.FirstName)
                    .FirstOrDefaultAsync(cancellationToken) ?? "Пользователь не найден",

                CreatedAt = user.Audit.CreatedAt,

                EditedByDisplayName = await _db.Users
                    .Where(u => u.Id == user.Audit.EditedByUserId)
                    .Select(u => u.LastName + " " + u.FirstName)
                    .FirstOrDefaultAsync(cancellationToken),

                EditedAt = user.Audit.EditedAt
            }
        };

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UserDto>>> GetAll(CancellationToken cancellationToken)
    {
        var users = await _db.Users
            .Select(user => new
            {
                user.Id,
                user.UserName,
                user.FirstName,
                user.LastName,
                user.MiddleName,
                user.IsBlocked,
                user.Audit.CreatedByUserId,
                user.Audit.CreatedAt,
                user.Audit.EditedByUserId,
                user.Audit.EditedAt
            })
            .ToListAsync(cancellationToken);

        var memberships = await (
            from membership in _db.UserRoles
            join role in _db.Roles on membership.RoleId equals role.Id
            where role.Name != null
            select new { membership.UserId, RoleName = role.Name }
        ).ToListAsync(cancellationToken);

        var rolesByUserId = memberships.ToLookup(
            membership => membership.UserId,
            membership => membership.RoleName!);

        var namesByUserId = users.ToDictionary(
            user => user.Id,
            user => $"{user.LastName} {user.FirstName}");

        var result = users.Select(user => new UserDto
        {
            Id = user.Id,
            Username = user.UserName!,
            FirstName = user.FirstName,
            LastName = user.LastName,
            MiddleName = user.MiddleName,
            IsBlocked = user.IsBlocked,
            Roles = rolesByUserId[user.Id].ToList(),
            Audit = new AuditInfoDto
            {
                CreatedByDisplayName = user.CreatedByUserId is int creatorId
                    ? namesByUserId.GetValueOrDefault(creatorId) ?? "Пользователь не найден"
                    : "Система",
                CreatedAt = user.CreatedAt,
                EditedByDisplayName = user.EditedByUserId is int editorId
                    ? namesByUserId.GetValueOrDefault(editorId)
                    : null,
                EditedAt = user.EditedAt
            }
        }).ToList();

        return Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDto>> GetUserById(int id, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

        if (user is null)
            return Problem(detail: "Пользователь не найден.", statusCode: StatusCodes.Status404NotFound);

        UserDto userDto = await ToDto(user, cancellationToken);

        return Ok(userDto);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateUser(CreateUserDto dto, CancellationToken cancellationToken)
    {
        if (!dto.Roles.All(x => PNRoles.All.Contains(x)))
            return Problem(detail: "Попытка добавить пользователю несуществующую роль.", statusCode: StatusCodes.Status400BadRequest);

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося создать пользователя.", statusCode: StatusCodes.Status500InternalServerError);

        PNUser user = new PNUser
        {
            UserName = dto.Username.Trim(),
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim(),
            MiddleName = dto.MiddleName?.Trim(),
            Audit = new AuditInfo { CreatedByUserId = userId, CreatedAt = DateTime.Now }
        };

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var userResult = EnsureSuccess(await _userManager.CreateAsync(user, dto.Password), "Создание пользователя");

        if (userResult != null)
            return userResult;

        foreach (string role in dto.Roles)
        {
            var roleResult = EnsureSuccess(await _userManager.AddToRoleAsync(user, role), "Добавление роли пользователю");

            if (roleResult != null)
                return roleResult;
        }

        UserDto userDto = await ToDto(user, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Ok(userDto);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDto>> EditUser(int id, UserEditDto dto, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var user = await _userManager.FindByIdAsync(id.ToString());

        if (user is null)
            return Problem(detail: "Пользователь не найден.", statusCode: StatusCodes.Status404NotFound);

        if (!dto.Roles.All(role => PNRoles.All.Contains(role)))
            return Problem(detail: "Попытка добавить пользователю несуществующую роль.",
                statusCode: StatusCodes.Status400BadRequest);

        var userRoles = await _userManager.GetRolesAsync(user);
        var addedRoles = dto.Roles.Except(userRoles).ToArray();
        var removedRoles = userRoles.Except(dto.Roles).ToArray();

        var username = dto.Username.Trim();
        var firstName = dto.FirstName.Trim();
        var lastName = dto.LastName.Trim();
        var middleName = string.IsNullOrWhiteSpace(dto.MiddleName) ? null : dto.MiddleName.Trim();

        var profileChanged = user.UserName != username
            || user.FirstName != firstName
            || user.LastName != lastName
            || (user.MiddleName ?? "") != (middleName ?? "");

        var rolesChanged = addedRoles.Length > 0 || removedRoles.Length > 0;

        if (!profileChanged && !rolesChanged && string.IsNullOrWhiteSpace(dto.Password))
            return Ok(await ToDto(user, cancellationToken));

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося изменить пользователя.", statusCode: StatusCodes.Status500InternalServerError);

        user.UserName = username;
        user.FirstName = firstName;
        user.LastName = lastName;
        user.MiddleName = middleName;

        user.Audit = user.Audit with { EditedByUserId = userId, EditedAt = DateTime.Now };

        var userResult = EnsureSuccess(await _userManager.UpdateAsync(user), "Изменение профиля пользователя");

        if (userResult != null)
            return userResult;

        if (!string.IsNullOrWhiteSpace(dto.Password))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = EnsureSuccess(await _userManager.ResetPasswordAsync(user, token, dto.Password), "Изменение пароля пользователя");

            if (result != null)
                return result;
        }

        if (removedRoles.Contains(PNRoles.Admin))
        {
            if (!(await _userManager.GetUsersInRoleAsync(PNRoles.Admin)).Any(u => u.Id != user.Id && !u.IsBlocked))
                return Problem(detail: $"Нельзя убрать роль {PNRoles.Admin} у последнего администратора.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (addedRoles.Length > 0)
        {
            var addResult = EnsureSuccess(await _userManager.AddToRolesAsync(user, addedRoles), "Добавление новых ролей пользователю");

            if (addResult != null)
                return addResult;
        }

        if (removedRoles.Length > 0)
        {
            var removeResult = EnsureSuccess(await _userManager.RemoveFromRolesAsync(user, removedRoles), "Снятие ролей у пользователя");

            if (removeResult != null)
                return removeResult;
        }

        UserDto userDto = await ToDto(user, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Ok(userDto);
    }

    [HttpPut("{id:int}/block")]
    public async Task<ActionResult<UserDto>> BlockUser(int id, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());

        if (user is null)
            return Problem(detail: "Пользователь не найден.", statusCode: StatusCodes.Status404NotFound);

        if (user.IsBlocked)
        {
            UserDto unchangedUserDto = await ToDto(user, cancellationToken);
            return Ok(unchangedUserDto);
        }

        var userRoles = await _userManager.GetRolesAsync(user);

        if (userRoles.Contains(PNRoles.Admin))
            return Problem(detail: $"Нельзя заблокировать пользователя с ролью {PNRoles.Admin}.", statusCode: StatusCodes.Status400BadRequest);

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося заблокировать пользователя.", statusCode: StatusCodes.Status500InternalServerError);

        user.IsBlocked = true;
        user.Audit = user.Audit with { EditedByUserId = userId, EditedAt = DateTime.Now };

        var result = EnsureSuccess(await _userManager.UpdateAsync(user), "Блокировка пользователя");

        if (result != null)
            return result;

        UserDto userDto = await ToDto(user, cancellationToken);

        return Ok(userDto);
    }

    [HttpPut("{id:int}/unblock")]
    public async Task<ActionResult<UserDto>> UnblockUser(int id, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());

        if (user is null)
            return Problem(detail: "Пользователь не найден.", statusCode: StatusCodes.Status404NotFound);

        if (!user.IsBlocked)
        {
            UserDto unchangedUserDto = await ToDto(user, cancellationToken);
            return Ok(unchangedUserDto);
        }

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Problem(detail: "Ошибка получения Id пользователя, пытавшегося разблокировать пользователя.", statusCode: StatusCodes.Status500InternalServerError);

        user.IsBlocked = false;
        user.Audit = user.Audit with { EditedByUserId = userId, EditedAt = DateTime.Now };

        var result = EnsureSuccess(await _userManager.UpdateAsync(user), "Снятие блокировки у пользователя");

        if (result != null)
            return result;

        UserDto userDto = await ToDto(user, cancellationToken);

        return Ok(userDto);
    }

    [HttpGet("roles")]
    public ActionResult<List<string>> GetAllRoles()
    {
        return PNRoles.All.ToList();
    }
}
