using SCICHRPortal.Data.Entities.Metadatas;

namespace SCICHRPortal.Data.Entities;

public sealed class EmployeeDailyAttendanceComputation : BaseEntity
{
    public long ComputationId { get; set; }
    public int ProjectId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public int? TimeLogId { get; set; }
    public int EmployeeId { get; set; }
    public DateTime? TimeIn { get; set; }
    public DateTime? TimeOut { get; set; }
    public DateTime ShiftStart { get; set; }
    public DateTime ShiftEnd { get; set; }
    public bool IsFlexibleShift { get; set; }
    public bool IsNoShift { get; set; }
    public bool IsNoBreak { get; set; }
    public double ShiftHours { get; set; }
    public double RegularHour { get; set; }
    public double TotalLoggedHours { get; set; }
    public double OTHours { get; set; }
    public double NDHours { get; set; }
    public double? ShiftLate { get; set; }
    public double? ShiftUndertime { get; set; }
    public double OfficialBusinessHours { get; set; }
    public double LeaveHours { get; set; }
    public double UncoveredHours { get; set; }
    public int FiledOvertimeRequestCount { get; set; }
    public string? AttendanceRequestData { get; set; }
    public bool ApprovedOT { get; set; }
    public bool ApprovedHoliday { get; set; }
    public bool ApprovedHolidayOT { get; set; }
    public bool ApprovedSPHoliday { get; set; }
    public bool ApprovedSPHolidayOT { get; set; }
    public bool ApprovedRestDay { get; set; }
    public bool ApprovedRestDayOT { get; set; }

    public Project? Project { get; set; }
    public Employee? Employee { get; set; }
    public EmployeeTimeLog? TimeLog { get; set; }
}
