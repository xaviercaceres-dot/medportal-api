using System;
using System.Collections.Generic;
using System.Text;

namespace Dsw2026Tpi.CrossCutting.Identity;

public class Policies
{
    public const string AdminPolicy = "AdminPolicy";
    public const string PatientPolicy = "PatientPolicy";
    public const string DoctorPolicy = "DoctorPolicy";
    public const string AdminOrDoctorPolicy = "AdminOrDoctorPolicy";
    public const string AdminOrPatientPolicy = "AdminOrPatientPolicy";
}
