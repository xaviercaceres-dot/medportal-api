using Dsw2026Tpi.Api.Services;
using Dsw2026Tpi.Application.Interfaces;
using Dsw2026Tpi.Application.Services;
using Dsw2026Tpi.Data;
using Dsw2026Tpi.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dsw2026Tpi.Api.Configurations;

public static class DependencyInjectionConfigurationExtensions
{
    public static IServiceCollection AddAppDependencies(this IServiceCollection services)
    {
        services.AddScoped<ISpecialityService, SpecialityService>();
        services.AddScoped<IAppointmentService, AppointmentService>();
        services.AddScoped<IPersistence, PersistenceEf>();
        services.AddScoped<IDoctorService, DoctorService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<ISignInService, SignInService>();
        services.AddScoped<IPatientService, PatientService>();
        services.AddScoped<IHolidayProvider, JsonHolidayProvider>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddHttpContextAccessor();
        services.AddSingleton<JwtService>();
        services.TryAddSingleton(TimeProvider.System); // reloj inyectable (RN04, generación de turnos)
        return services;
    }
}
