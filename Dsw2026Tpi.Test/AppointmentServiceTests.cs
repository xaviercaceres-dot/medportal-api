using Dsw2026Tpi.Application.Interfaces;
using Dsw2026Tpi.Application.Services;
using Dsw2026Tpi.CrossCutting.Exceptions;
using Dsw2026Tpi.Domain.Entities;
using Dsw2026Tpi.Domain.Enums;
using Dsw2026Tpi.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Moq;
using System.Linq.Expressions;

namespace Dsw2026Tpi.Tests;

public class AppointmentServiceTests
{
    private readonly Mock<IPersistence> _persistence = new();
    private readonly Mock<IPatientService> _patientService = new();
    private readonly Mock<ILogger<AppointmentService>> _logger = new();
    private readonly Mock<ICurrentUserService> _currentUser = new();

    private AppointmentService CreateService() =>
        new(_persistence.Object, _patientService.Object, TimeProvider.System, _logger.Object, _currentUser.Object);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetByDoctor_CuandoUserIdEstaVacio_LanzaAuthorizationException(string userId)
    {
        var service = CreateService();

        await Assert.ThrowsAsync<AuthorizationException>(() =>
            service.GetByDoctor(null, null, 10, 1, userId));

        _persistence.Verify(p => p.First(It.IsAny<Expression<Func<Doctor, bool>>>(), It.IsAny<string[]>()), Times.Never);
        _persistence.Verify(p => p.Paginate(
            It.IsAny<int>(),
            It.IsAny<int>(),
            It.IsAny<Expression<Func<Appointment, bool>>>(),
            It.IsAny<Expression<Func<Appointment, DateTime>>>(),
            It.IsAny<string[]>()), Times.Never);
    }

    [Fact]
    public async Task GetByDoctor_CuandoNoExisteMedicoActivoParaUserId_LanzaAuthorizationException()
    {
        _persistence.Setup(p => p.First(It.IsAny<Expression<Func<Doctor, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync((Doctor?)null);

        var service = CreateService();

        await Assert.ThrowsAsync<AuthorizationException>(() =>
            service.GetByDoctor(null, null, 10, 1, "user-sin-medico"));

        _persistence.Verify(p => p.Paginate(
            It.IsAny<int>(),
            It.IsAny<int>(),
            It.IsAny<Expression<Func<Appointment, bool>>>(),
            It.IsAny<Expression<Func<Appointment, DateTime>>>(),
            It.IsAny<string[]>()), Times.Never);
    }

    [Fact]
    public async Task GetByDoctor_CuandoElDoctorEstaInactivo_NoCoincideConElPredicadoYLanzaAuthorizationException()
    {
        var inactiveDoctor = new Doctor("Dr. Inactivo", "LIC100", new Speciality("Clínica", "Desc"), userId: "user-1");
        inactiveDoctor.Deactivate();

        _persistence.Setup(p => p.First(It.IsAny<Expression<Func<Doctor, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync((Expression<Func<Doctor, bool>> predicate, string[] _) =>
                predicate.Compile()(inactiveDoctor) ? inactiveDoctor : null);

        var service = CreateService();

        await Assert.ThrowsAsync<AuthorizationException>(() =>
            service.GetByDoctor(null, null, 10, 1, "user-1"));
    }

    [Fact]
    public async Task GetByDoctor_CuandoStatusEsInvalido_LanzaValidationException()
    {
        var doctor = new Doctor("Dr. Uno", "LIC001", new Speciality("Cardiología", "Desc"), userId: "user-1");

        _persistence.Setup(p => p.First(It.IsAny<Expression<Func<Doctor, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync(doctor);

        var service = CreateService();

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetByDoctor(null, "ESTADO_INVALIDO", 10, 1, "user-1"));
    }

    [Fact]
    public async Task GetByDoctor_CuandoEsValido_FiltraPorDoctorFechaYStatusYMapeaResultado()
    {
        var speciality = new Speciality("Cardiología", "Desc");
        var doctor = new Doctor("Dr. Uno", "LIC001", speciality, userId: "user-1");
        var otherDoctor = new Doctor("Dr. Dos", "LIC002", speciality, userId: "user-2");
        var patient = new Patient(30111222, "Ana Perez", "user-paciente");
        var targetDate = new DateOnly(2026, 12, 20);
        var otherDate = new DateOnly(2026, 12, 21);

        var matching = CreateAppointment(doctor, patient, targetDate, AppointmentStatus.BOOKED);
        var wrongDoctor = CreateAppointment(otherDoctor, patient, targetDate, AppointmentStatus.BOOKED);
        var wrongDate = CreateAppointment(doctor, patient, otherDate, AppointmentStatus.BOOKED);
        var wrongStatus = CreateAppointment(doctor, patient, targetDate, AppointmentStatus.ATTENDED);

        _persistence.Setup(p => p.First(It.IsAny<Expression<Func<Doctor, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync((Expression<Func<Doctor, bool>> predicate, string[] _) =>
                predicate.Compile()(doctor) ? doctor : null);

        Expression<Func<Appointment, bool>>? capturedPredicate = null;
        _persistence.Setup(p => p.Paginate(
                10,
                1,
                It.IsAny<Expression<Func<Appointment, bool>>>(),
                It.IsAny<Expression<Func<Appointment, DateTime>>>(),
                It.IsAny<string[]>()))
            .Callback<int, int, Expression<Func<Appointment, bool>>, Expression<Func<Appointment, DateTime>>, string[]>(
                (_, _, predicate, _, _) => capturedPredicate = predicate)
            .ReturnsAsync(new Pagination<Appointment>(10, 1, 1, [matching]));

        var service = CreateService();

        var result = await service.GetByDoctor(targetDate, "booked", 10, 1, "user-1");

        Assert.NotNull(capturedPredicate);
        var filter = capturedPredicate!.Compile();
        Assert.True(filter(matching));
        Assert.False(filter(wrongDoctor));
        Assert.False(filter(wrongDate));
        Assert.False(filter(wrongStatus));

        var item = Assert.Single(result.Data);
        Assert.Equal(matching.Id, item.AppointmentsId);
        Assert.Equal(nameof(AppointmentStatus.BOOKED), item.AppointmentsStatus);
        Assert.Equal(doctor.Id, item.Doctor.DoctorId);
        Assert.Equal(patient.Dni, item.Patient.Dni);
    }

    private static Appointment CreateAppointment(Doctor doctor, Patient patient, DateOnly date, AppointmentStatus status)
    {
        var rule = new AvailabilityRule(doctor.Id, date.Month, date.Year, "LUNES", new TimeSpan(9, 0, 0), new TimeSpan(12, 0, 0))
        {
            Doctor = doctor
        };
        var slot = new AvailabilitySlot(rule.Id, date.ToDateTime(TimeOnly.MinValue), new TimeSpan(9, 0, 0), new TimeSpan(9, 30, 0));
        typeof(AvailabilitySlot).GetProperty(nameof(AvailabilitySlot.AvailabilityRule))!.SetValue(slot, rule);

        var appointment = new Appointment(slot.Id, patient.Id, "Consulta de control")
        {
            AvailabilitySlot = slot,
            Patient = patient
        };

        if (status == AppointmentStatus.ATTENDED)
            appointment.Attend();
        else if (status == AppointmentStatus.CANCELLED)
            appointment.Cancel();

        return appointment;
    }
}
