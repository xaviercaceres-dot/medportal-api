using System;
using System.Collections.Generic;
using System.Text;

namespace Dsw2026Tpi.Application.Interfaces;
    public interface ICurrentUserService
    {
        Guid? DoctorId { get; }
        bool IsDoctor { get; }
    }

