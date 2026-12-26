using Dsw2026Tpi.Application.Dtos;
using Dsw2026Tpi.Application.Interfaces;
using Dsw2026Tpi.CrossCutting.Exceptions;
using Dsw2026Tpi.CrossCutting.Helpers;
using Dsw2026Tpi.CrossCutting.Identity;
using Dsw2026Tpi.CrossCutting.Resources;
using Dsw2026Tpi.Data.Identity;
using Dsw2026Tpi.Domain.Entities;
using Dsw2026Tpi.Domain.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Dsw2026Tpi.Application.Services;

public class AuthenticationService : IAuthenticationService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISignInService _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly JwtService _jwtService;
    private readonly ILogger<AuthenticationService> _logger;
    private readonly IPatientService _patientService;
    private readonly IPersistence _persistence;

    public AuthenticationService(UserManager<ApplicationUser> userManager,
        ISignInService signInManager,
        RoleManager<IdentityRole> roleManager,
        JwtService jwtService,
        ILogger<AuthenticationService> logger,
        IPatientService patientService,
        IPersistence persistence)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
        _jwtService = jwtService;
        _logger = logger;
        _patientService = patientService;
        _persistence = persistence;
    }

    public async Task<LoginAdminModel.Response> LoginAdmin(LoginAdminModel.Request request)
    {
        var ex = new ValidationException();
        if (!request.Email.IsEmailValid())
            ex.WithDetail("email", "El email es obligatorio y debe tener un formato válido.");
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            ex.WithDetail("password", "La contraseña es obligatoria y debe tener un mínimo de 8 caracteres.");
        if (ex.Error.Details.Count > 0) throw ex;

        var user = await _userManager.FindByEmailAsync(request.Email) ?? throw new AuthenticationException();
        var isPaswordValid = await _userManager.CheckPasswordAsync(user, request.Password);

        if (!isPaswordValid)
        {
            _logger.LogWarning("Intento de login con contraseña incorrecta para: {Email}", SanitizeForLog(request.Email));
            throw new AuthenticationException();
        }

        var roles = (await _userManager.GetRolesAsync(user));

        if (!roles.Contains(Roles.Administrator))
        {
            _logger.LogWarning("Intento de acceso denegado. Usuario sin rol Admin intentó loguearse en portal administrativo: {Email}", SanitizeForLog(request.Email));
            throw new AuthenticationException();
        }

        var role = Roles.Administrator;
        var token = _jwtService.GenerateToken(user, role);
        _logger.LogInformation("Inicio de sesión de administrador {UserId}", user.Id);

        return new LoginAdminModel.Response(
            token,
            role
        );
    }

    public async Task<LoginPatientModel.Response> LoginPatient(LoginPatientModel.Request request)
    {
        var ex = new ValidationException();
        if (!request.Email.IsEmailValid())
            ex.WithDetail("email", "El email es obligatorio y debe tener un formato válido.");
        if (!request.Dni.IsDniValid())
            ex.WithDetail("dni", "El DNI es obligatorio y debe tener 7 u 8 dígitos.");
        if (ex.Error.Details.Count > 0) throw ex;

        var paciente = await _patientService.GetByDniAsync(request.Dni);
        ApplicationUser? user = null;

        if (paciente == null)
        {
            user = await _userManager.FindByEmailAsync(request.Email);

            if (user == null)
            {
                string tempPassword = GenerateRandomPassword();
                user = new ApplicationUser
                {
                    UserName = request.Email,
                    Email = request.Email,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                var result = await _userManager.CreateAsync(user, tempPassword);
                if (!result.Succeeded)
                {
                    _logger.LogError("Error al crear usuario para paciente: {Errors}", result.Errors);
                    throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_CONFLICT), ErrorCodes.REGISTER_USER_CONFLICT);
                }

                var roleResult = await _userManager.AddToRoleAsync(user, Roles.Patient);
                if (!roleResult.Succeeded)
                {
                    _logger.LogError("Error al asignar rol a usuario para paciente: {Errors}", roleResult.Errors);
                    throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_CONFLICT), ErrorCodes.REGISTER_USER_CONFLICT);
                }
            }
            else
            {
                var rolesUser = await _userManager.GetRolesAsync(user);
                if (!rolesUser.Contains(Roles.Patient))
                {
                    _logger.LogWarning("Intento de login de paciente con email existente pero sin rol PACIENTE: {Email}", SanitizeForLog(request.Email));
                    throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_INVALID), ErrorCodes.REGISTER_USER_INVALID);
                }

                // El email ya pertenece a un paciente registrado con otro DNI: las credenciales no coinciden.
                if (await _patientService.GetByUserIdAsync(user.Id) is not null)
                {
                    _logger.LogWarning("Login de paciente rechazado: el DNI no corresponde al email {Email}", SanitizeForLog(request.Email));
                    throw new AuthenticationException();
                }
            }

            var name = ExtractNameFromEmail(request.Email);
            paciente = new Patient(request.Dni, name, user.Id);
            await _patientService.AddAsync(paciente);
            _logger.LogInformation("Paciente {PatientId} registrado automáticamente en su primer inicio de sesión", paciente.Id);
        }
        else
        {
            if (string.IsNullOrEmpty(paciente.UserId)) throw new AuthenticationException();

            user = await _userManager.FindByIdAsync(paciente.UserId) ?? throw new AuthenticationException();
            if (user == null || !user.Email!.Equals(request.Email, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Login de paciente rechazado: el email {Email} no corresponde al DNI informado", SanitizeForLog(request.Email));
                throw new AuthenticationException()
                    .WithDetail("Credentials", "Las credenciales proporcionadas no son válidas.");
            }

            var roles = (await _userManager.GetRolesAsync(user));
            if (!roles.Contains(Roles.Patient))
            {
                _logger.LogWarning("Intento de login de paciente con email existente pero sin rol PACIENTE: {Email}", SanitizeForLog(request.Email));
                throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_INVALID), ErrorCodes.REGISTER_USER_INVALID);
            }
        }

        var role = Roles.Patient;
        var token = _jwtService.GenerateToken(user, role, paciente.Dni);
        _logger.LogInformation("Inicio de sesión de paciente {PatientId}", paciente.Id);

        return new LoginPatientModel.Response(
            token,
            role
        );
    }

    public async Task<LoginDoctorModel.Response> LoginDoctor(LoginDoctorModel.Request request)
    {
        var ex = new ValidationException();

        if (!request.Email.IsEmailValid())
            ex.WithDetail("email", "El email es obligatorio y debe tener un formato válido.");
        if (string.IsNullOrWhiteSpace(request.LicenseNumber))
            ex.WithDetail("licenseNumber", "La matrícula es obligatoria.");
        if (ex.Error.Details.Count > 0) throw ex;

        var user = await _userManager.FindByEmailAsync(request.Email) ?? throw new AuthenticationException();
        var roles = (await _userManager.GetRolesAsync(user));

        if (!roles.Contains(Roles.Doctor))
        {
            _logger.LogWarning("Intento de acceso denegado. Usuario sin rol Doctor intentó loguearse en portal médico: {Email}", SanitizeForLog(request.Email));
            throw new AuthenticationException();
        }

        var doctor = await _persistence.GetFiltered<Doctor>(d => d.UserId == user.Id && d.IsActive);

        if (doctor is null || !doctor.Any())
        {
            _logger.LogWarning("Login de doctor rechazado: no existe un médico activo asociado al email {Email}", SanitizeForLog(request.Email));
            throw new AuthenticationException();
        }

        var activeDoctor = doctor.First();
        if (!activeDoctor.LicenseNumber.Equals(request.LicenseNumber, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Login de doctor rechazado: la matrícula {LicenseNumber} no corresponde al email {Email}", SanitizeForLog(request.LicenseNumber), SanitizeForLog(request.Email));
            throw new AuthenticationException()
                .WithDetail("Credentials", "Las credenciales proporcionadas no son válidas.");
        }

        var role = Roles.Doctor;
        var token = _jwtService.GenerateToken(user, role, doctorId: activeDoctor.Id);
        _logger.LogInformation("Inicio de sesión de doctor {DoctorId}", activeDoctor.Id);
        
        return new LoginDoctorModel.Response(
            token,
            role
        );
    }

    public async Task<RegisterModel.Response> Register(RegisterModel.Request request)
    {
        var ex = new ValidationException();
        if (!request.Email.IsEmailValid())
            ex.WithDetail("email", "El email es obligatorio y debe tener un formato válido.");
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            ex.WithDetail("password", "La contraseña es obligatoria y debe tener un mínimo de 8 caracteres.");
        if (ex.Error.Details.Count > 0) throw ex;

        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
            throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_CONFLICT), "El correo electrónico ya se encuentra registrado.");

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded) throw new ValidationException(
            "Los datos proporcionados no cumplen con las políticas de seguridad.", nameof(ErrorCodes.REGISTER_USER_INVALID))
                .WithDetail(result.Errors.Select(e => (e.Code, e.Description)));

        var roleResult = await _userManager.AddToRoleAsync(user, Roles.Administrator);
        if (!roleResult.Succeeded)
        {
            _logger.LogError("Error crítico al asignar el rol {Role} al usuario {Email}. Errores: {Errors}", Roles.Administrator, SanitizeForLog(request.Email), roleResult.Errors);
            throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_CONFLICT), "Ocurrió un problema al configurar los permisos del administrador.");
        }

        _logger.LogInformation("Usuario registrado: {Email}", SanitizeForLog(request.Email));

        return new RegisterModel.Response(request.Email);
    }

    /// <summary>
    /// Cierra la sesión revocando todos los tokens emitidos al usuario: se renueva su sello de seguridad,
    /// que se valida en cada solicitud autenticada.
    /// </summary>
    public async Task Logout(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId) ?? throw new AuthenticationException();
        await _userManager.UpdateSecurityStampAsync(user);
        _logger.LogInformation("Cierre de sesión del usuario {UserId}: tokens revocados", user.Id);
    }

    public async Task<DoctorUserModel.Response> CreateDoctorUser(DoctorUserModel.Request request)
    {
        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
            throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_CONFLICT), "El correo electrónico ya se encuentra registrado.");

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, GenerateRandomPassword());
        if (!result.Succeeded)
            throw new ValidationException("Los datos proporcionados no cumplen con las políticas de seguridad.", nameof(ErrorCodes.REGISTER_USER_INVALID))
                .WithDetail(result.Errors.Select(e => (e.Code, e.Description)));

        try
        {
            var roleResult = await _userManager.AddToRoleAsync(user, Roles.Doctor);
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                throw new ConflictException(nameof(ErrorCodes.REGISTER_USER_CONFLICT), "Ocurrió un problema al asignar el rol al médico.");
            }
        }
        catch
        {
            await _userManager.DeleteAsync(user);
            throw;
        }

        return new DoctorUserModel.Response(user.Id);
    }

    public async Task DeleteUser(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId) ?? throw new AuthenticationException();
        await _userManager.DeleteAsync(user);
    }

    // Contraseña interna (el paciente se autentica con email y DNI). Siempre cumple la política de Identity:
    // mayúscula ("T"), minúsculas, dígito ("1") y más de 8 caracteres.
    private string GenerateRandomPassword()
    {
        return $"Tmp1_{Guid.NewGuid():N}";
    }

    private string ExtractNameFromEmail(string email)
    {
        var atIndex = email.IndexOf('@');
        if (atIndex > 0)
        {
            var namePart = email.Substring(0, atIndex);
            var firstName = namePart.Split('.')[0];
            if (firstName.Length > 0)
            {
                return char.ToUpper(firstName[0]) + firstName.Substring(1).ToLower();
            }
        }
        return "Paciente";
    }

    private static string SanitizeForLog(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Replace("\r", string.Empty)
                    .Replace("\n", string.Empty);
    }
}
