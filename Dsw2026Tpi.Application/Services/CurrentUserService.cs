using Dsw2026Tpi.Application.Interfaces;
using Dsw2026Tpi.CrossCutting.Identity;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text;

namespace Dsw2026Tpi.Application.Services;
 public class CurrentUserService : ICurrentUserService
 {
    private readonly IHttpContextAccessor _httpContextAccessor;
    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsDoctor => User?.IsInRole(Roles.Doctor) ?? false;

    public Guid? DoctorId
    {
        get
        {
            var doctorIdClaim = User?.FindFirstValue("doctorId");
            return Guid.TryParse(doctorIdClaim, out var doctorId) ? doctorId : null;
        }
    }
}
