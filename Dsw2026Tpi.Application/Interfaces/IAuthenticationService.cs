using Dsw2026Tpi.Application.Dtos;

namespace Dsw2026Tpi.Application.Interfaces;

public interface IAuthenticationService
{
    Task<RegisterModel.Response> Register(RegisterModel.Request request);
    Task<LoginAdminModel.Response> LoginAdmin(LoginAdminModel.Request request);
    Task<LoginPatientModel.Response> LoginPatient(LoginPatientModel.Request request);
    Task<LoginDoctorModel.Response> LoginDoctor(LoginDoctorModel.Request request);
    Task<DoctorUserModel.Response> CreateDoctorUser(DoctorUserModel.Request request);
    Task DeleteUser(string userId);
    Task Logout(string userId);
}
