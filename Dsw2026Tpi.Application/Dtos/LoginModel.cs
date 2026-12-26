namespace Dsw2026Tpi.Application.Dtos;

public record LoginAdminModel
{
    public record Request(string Email, string Password);
    public record Response(string? Token, string? Role);
}

public record LoginPatientModel
{
    public record Request(string Email, long Dni);
    public record Response(string? Token, string? Role);
}

public record LoginDoctorModel
{
    public record Request(string Email, string LicenseNumber);
    public record Response(string? Token, string? Role);
}
