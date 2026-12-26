namespace Dsw2026Tpi.Application.Dtos;
public record DoctorUserModel
{
   public record Request(string Email);
   public record Response(string UserId);
}

