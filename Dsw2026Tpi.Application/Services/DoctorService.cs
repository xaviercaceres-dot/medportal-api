using Dsw2026Tpi.Application.Dtos;
using Dsw2026Tpi.Application.Interfaces;
using Dsw2026Tpi.CrossCutting.Exceptions;
using Dsw2026Tpi.CrossCutting.Helpers;
using Dsw2026Tpi.CrossCutting.Resources;
using Dsw2026Tpi.Domain.Entities;
using Dsw2026Tpi.Domain.Interfaces;
using System.Linq.Expressions;

namespace Dsw2026Tpi.Application.Services;

public class DoctorService : IDoctorService
{
    private static readonly string[] DaysOrder =
        ["LUNES", "MARTES", "MIERCOLES", "JUEVES", "VIERNES", "SÁBADO", "DOMINGO"];

    private readonly IPersistence _persistence;
    private readonly IAuthenticationService _authenticationService;

    public DoctorService(IPersistence persistence, IAuthenticationService authenticationService)
    {
        _persistence = persistence;
        _authenticationService = authenticationService;
    }

    public async Task<DoctorModel.Response> CreateAsync(DoctorModel.CreateRequest request)
    {
        ValidateRequest(request.Name, request.LicenseNumber, request.SpecialityId, request.Email, isCreate: true);

        var speciality = await _persistence.GetById<Speciality>(request.SpecialityId);
        if (speciality == null || !speciality.IsActive)
        {
            throw new ValidationException(ErrorCodes.SPECIALITY_NOT_FOUND, nameof(ErrorCodes.SPECIALITY_NOT_FOUND))
                .WithDetail("specialtyId", "La especialidad indicada no existe.");
        }

        var existingDoctors = await _persistence.GetFiltered<Doctor>(
            d => d.LicenseNumber == request.LicenseNumber && d.IsActive);

        if (existingDoctors is not null && existingDoctors.Any())
        {
            throw new ConflictException("DOCTOR_LICENSE_CONFLICT", "Ya existe un médico registrado con esa matrícula.");
        }

        var userResponse = await _authenticationService.CreateDoctorUser(new DoctorUserModel.Request(request.Email));

        try
        {
            var doctor = new Doctor(request.Name, request.LicenseNumber, speciality, userResponse.UserId);
            await _persistence.Add(doctor);
            return ToResponse(doctor);
        }
        catch
        {
            await _authenticationService.DeleteUser(userResponse.UserId);
            throw;
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        var existingDoctor = await _persistence.GetById<Doctor>(id);
        if (existingDoctor == null || !existingDoctor.IsActive)
        {
            throw new EntityNotFoundException("Doctor");
        }

        existingDoctor.Deactivate();
        await _persistence.Update(existingDoctor);
    }

    public async Task<Pagination<DoctorModel.Response>> GetAll(int pageSize, int pageIndex, string? name = null)
    {
        if (pageSize <= 0) pageSize = 10;
        if (pageIndex <= 0) pageIndex = 1;

        if (!string.IsNullOrWhiteSpace(name) && (name.Length < 3 || name.Length > 100))
            throw new ValidationException().WithDetail("name", "El filtro por nombre debe tener entre 3 y 100 caracteres.");

        Expression<Func<Doctor, bool>> filterPredicate = d =>
            d.IsActive &&
            (string.IsNullOrWhiteSpace(name) || d.Name.Contains(name));

        var doctors = await _persistence.Paginate<Doctor, string>(
            pageSize, pageIndex,
            filterPredicate,
            x => x.Name,
            nameof(Doctor.Speciality));

        return doctors.Map(d => ToResponse(d));
    }

    public async Task<IEnumerable<DoctorModel.AvailabilityDto>> GetAvailabilitiesAsync(Guid doctorId)
    {
        var doctor = await _persistence.GetById<Doctor>(doctorId);
        if (doctor == null || !doctor.IsActive)
            throw new EntityNotFoundException("Doctor");

        var today = DateTime.Today;
        var rules = await _persistence.GetFiltered<AvailabilityRule>(
            r => r.DoctorId == doctorId && r.Month == today.Month && r.Year == today.Year && !r.Deleted);

        if (rules is null || !rules.Any()) return [];

        return rules
            .OrderBy(r => Array.IndexOf(DaysOrder, r.DayOfWeek))
            .Select(r => new DoctorModel.AvailabilityDto(
                r.Id,
                r.DayOfWeek!,
                Format(r.StartTime),
                Format(r.EndTime)
            ));
    }

    public async Task<DoctorModel.Response> UpdateAsync(Guid id, DoctorModel.UpdateRequest request)
    {
        ValidateRequest(request.Name, request.LicenseNumber, request.SpecialityId);

        var existingDoctor = await _persistence.GetById<Doctor>(id, nameof(Doctor.Speciality));
        if (existingDoctor == null || !existingDoctor.IsActive)
        {
            throw new EntityNotFoundException("Doctor");
        }

        Speciality? speciality = null;
        if (request.SpecialityId != Guid.Empty)
        {
            speciality = await _persistence.GetById<Speciality>(request.SpecialityId);
            if (speciality == null || !speciality.IsActive)
            {
                throw new EntityNotFoundException("Speciality");
            }
        }

        existingDoctor.Update(request.Name, request.LicenseNumber, speciality!);
        await _persistence.Update(existingDoctor);

        return ToResponse(existingDoctor);
    }

    private static string Format(TimeSpan time) => time.ToString(@"hh\:mm");

    private static DoctorModel.Response ToResponse(Doctor d) =>
        new(d.Id, d.Name, d.LicenseNumber, new DoctorModel.SpecialtyDto(d.Speciality?.Id, d.Speciality?.Name));

    private static void ValidateRequest(
        string name, string licenseNumber, Guid specialityId, string? email = null, bool isCreate = false)
    {
        var ex = new ValidationException();

        if (string.IsNullOrWhiteSpace(name) || name.Length < 3 || name.Length > 100)
            ex.WithDetail("name", ErrorCodes.DOCTOR_NAME_LENGTH_INVALID);

        if (string.IsNullOrWhiteSpace(licenseNumber))
            ex.WithDetail("licenseNumber", ErrorCodes.DOCTOR_LICENSE_NUMBER_REQUIRED);
        else if (licenseNumber.Length > 50)
            ex.WithDetail("licenseNumber", ErrorCodes.DOCTOR_LICENSE_NUMBER_LENGTH_INVALID);

        if (specialityId == Guid.Empty)
            ex.WithDetail("specialtyId", ErrorCodes.DOCTOR_SPECIALITY_ID_REQUIRED);

        if (isCreate && !email.IsEmailValid())
            ex.WithDetail("email", ErrorCodes.DOCTOR_EMAIL_INVALID);

        if (ex.Error.Details.Count > 0) throw ex;
    }
}
