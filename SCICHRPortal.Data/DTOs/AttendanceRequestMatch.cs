using System.Text.Json.Serialization;

namespace SCICHRPortal.Data.DTOs;

[JsonConverter(typeof(JsonStringEnumConverter<AttendanceRequestKind>))]
public enum AttendanceRequestKind
{
    OfficialBusiness,
    Leave,
    Overtime
}

public sealed record AttendanceRequestMatch(AttendanceRequestKind Kind, string Source, string Reference,
    DateTime From, DateTime To, decimal? FiledHours = null, decimal? ApprovedHours = null,
    DateTime? ApprovedFrom = null, DateTime? ApprovedTo = null);

public sealed record AttendanceRequestEmployee(int EmployeeId, string? EmployeeNo);
