using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Xml.Linq;
using LibVLCSharp.Shared;
using PNMaterialsClient.Services;
using PNMaterialsContracts;
using Windows.System;

namespace PNMaterialsClient.ViewModels;

public partial class UserCardViewModel : ViewModelBase
{
    private readonly UsersApiClient _usersApiClient;
    private readonly LoginInfoProvider _loginInfoProvider;

    public CancellationTokenSource Cts = new();
    private CancellationToken _cancellationToken => Cts.Token;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    [NotifyPropertyChangedFor(nameof(PasswordBoxHeader))]
    [NotifyCanExecuteChangedFor(nameof(ArchiveCommand))]
    public int _id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public string _username;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public string _firstName;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public string _lastName;

    [ObservableProperty]
    public string _middleName;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public string _password;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Header))]
    public bool _isBlocked;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ArchiveCommand))]
    public bool _isEditMode;

    [ObservableProperty]
    private AuditInfoDto? _auditInfo;

    public string Header => Id == 0
        ? "Новый пользователь"
        : $"Пользователь {Username}{(IsBlocked ? " (в архиве)" : string.Empty)}";

    public string PasswordBoxHeader => $"Пароль{(Id == 0 ? " *" : string.Empty)}";

    public ObservableCollection<RoleSelectionViewModel> Roles { get; set; } = new();

    public UserCardViewModel(ILogger<UserCardViewModel> logger, UsersApiClient usersApiClient, LoginInfoProvider loginInfoProvider, AuthService authService) : base(logger, authService)
    {
        _usersApiClient = usersApiClient;
        _loginInfoProvider = loginInfoProvider;
    }

    public async Task<bool> LoadAsync(int id, CancellationToken cancellationToken = default)
    {
        bool loaded = false;
        Id = id;

        await RunAsync($"Загрузка пользователя {id}", async () =>
        {
            List<string> allRoles = await _usersApiClient.GetAllRoles(cancellationToken);

            if (id == 0)
            {
                IsEditMode = true;
                
                Roles.Clear();

                foreach (string role in allRoles)
                {
                    Roles.Add(new RoleSelectionViewModel { Name = role, IsSelected = false });
                }

                loaded = true;

                return;
            }

            IsEditMode = false;

            UserDto user = await _usersApiClient.GetUserByIdAsync(id, cancellationToken);

            Username = user.Username;
            FirstName = user.FirstName;
            LastName = user.LastName;
            MiddleName = user.MiddleName ?? "";
            IsBlocked = user.IsBlocked;
            AuditInfo = user.Audit;

            Password = string.Empty;
            Roles.Clear();

            foreach (var role in allRoles)
            {
                Roles.Add(new RoleSelectionViewModel { Name = role, IsSelected = user.Roles.Contains(role) });
            }

            loaded = true;
        }, cancellationToken);

        return loaded;
    }

    private bool CanSave() =>
        (!string.IsNullOrWhiteSpace(Username)
        && !string.IsNullOrWhiteSpace(FirstName)
        && !string.IsNullOrWhiteSpace(LastName)
        && (Id == 0 ? !string.IsNullOrWhiteSpace(Password) : true));

    [RelayCommand]
    private void Edit()
    {
        if (IsAuthorized(PNRoles.Admin))
            IsEditMode = true;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (Id == 0)
        {
            CreateUserDto newUser = new CreateUserDto
            {
                Username = Username,
                FirstName = FirstName,
                LastName = LastName,
                MiddleName = MiddleName,
                Password = Password,
                Roles = Roles.Where(r => r.IsSelected).Select(r => r.Name).ToList()
            };

            var errors = DtoValidator.Validate(newUser);
            if (errors.Count > 0)
            {
                foreach (var error in errors)
                {
                    MessagesService.ShowWarning(error);
                }
                return;
            }

            await RunAsync("Создание нового пользователя.", async () => 
            { 
                UserDto createdUser = await _usersApiClient.CreateUserAsync(newUser, _cancellationToken);

                MessagesService.ShowSuccess("Пользователь успешно создан.");

                IsEditMode = false;
                Password = string.Empty;

                Id = createdUser.Id;
                Username = createdUser.Username;
                FirstName = createdUser.FirstName;
                LastName = createdUser.LastName;
                MiddleName = createdUser.MiddleName ?? "";
                IsBlocked = createdUser.IsBlocked;
                AuditInfo = createdUser.Audit;

                foreach (var role in Roles)
                {
                    role.IsSelected = createdUser.Roles.Contains(role.Name);
                }
            }, _cancellationToken);
        }
        else
        {
            UserEditDto editedUser = new UserEditDto
            {
                Username = Username,
                FirstName = FirstName,
                LastName = LastName,
                MiddleName = MiddleName,
                Password = Password,
                Roles = Roles.Where(r => r.IsSelected).Select(r => r.Name).ToList()
            };

            var errors = DtoValidator.Validate(editedUser);
            if (errors.Count > 0)
            {
                foreach (var error in errors)
                {
                    MessagesService.ShowWarning(error);
                }
                return;
            }

            await RunAsync("Изменение пользователя.", async () =>
            {
                UserDto updatedUser = await _usersApiClient.EditUserAsync(Id, editedUser, _cancellationToken);

                MessagesService.ShowSuccess("Пользователь успешно изменен.");

                if (Id == _loginInfoProvider.Id)
                {
                    if (!string.IsNullOrWhiteSpace(editedUser.Password))
                        _loginInfoProvider.SetPassword(editedUser.Password);

                    _loginInfoProvider.SetUsername(updatedUser.Username);
                    _loginInfoProvider.SetRoles(updatedUser.Roles);
                }

                IsEditMode = false;
                Password = string.Empty;

                Id = updatedUser.Id;
                Username = updatedUser.Username;
                FirstName = updatedUser.FirstName;
                LastName = updatedUser.LastName;
                MiddleName = updatedUser.MiddleName ?? "";
                IsBlocked= updatedUser.IsBlocked;
                AuditInfo = updatedUser.Audit;

                foreach (var role in Roles)
                {
                    role.IsSelected = updatedUser.Roles.Contains(role.Name);
                }
            }, _cancellationToken);
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (Id != 0)
        {
            bool loaded = await LoadAsync(Id, _cancellationToken);

            if (loaded)
                MessagesService.ShowSuccess("Данные обновлены.");

            return;
        }

        var selectedRoles = Roles.Where(r => r.IsSelected).Select(r => r.Name).ToList();

        await RunAsync("Обновление ролей.", async () =>
        {
            List<string> allRoles = await _usersApiClient.GetAllRoles(_cancellationToken);

            Roles.Clear();

            foreach (string role in allRoles)
            {
                Roles.Add(new RoleSelectionViewModel { Name = role, IsSelected = selectedRoles.Contains(role) });
            }

            MessagesService.ShowSuccess("Список ролей успешно обновлен.");
        });
    }

    private bool CanArchive() => Id != 0 && !IsEditMode;

    [RelayCommand(CanExecute = nameof(CanArchive))]
    public async Task ArchiveAsync()
    {
        await RunAsync(IsBlocked ? "Снятие блокировки пользователя." : "Блокировка пользователя", async () =>
        {
            UserDto user;

            if (IsBlocked)
                user = await _usersApiClient.UnblockUserAsync(Id, _cancellationToken);
            else
                user = await _usersApiClient.BlockUserAsync(Id, _cancellationToken);

            IsBlocked = user.IsBlocked;
            AuditInfo = user.Audit;

            MessagesService.ShowSuccess(IsBlocked ? "Пользователь успешно заблокирован." : "Пользователь успешно разблокирован.");
        }, _cancellationToken);
    }
}
