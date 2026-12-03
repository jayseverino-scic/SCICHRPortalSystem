namespace SCICHRPortal.Service.Implementations;

public sealed record EmployeeDailyAttendanceMetrics(
    double ShiftHours, double RegularHour, double TotalLoggedHours, double OTHours,
    double NDHours, double ShiftLate, double ShiftUndertime);

public static class EmployeeDailyAttendanceCalculator
{
    public static EmployeeDailyAttendanceMetrics Calculate(DateTime timeIn, DateTime timeOut,
        DateTime shiftStart, DateTime shiftEnd, double shiftLateGracePeriodMinutes, bool approvedOvertime)
    {
        var shiftHours = HoursBetween(shiftStart, shiftEnd);
        var loggedHours = HoursBetween(timeIn, timeOut);
        var lateHours = HoursBetween(shiftStart, timeIn);
        var lateMinutes = timeIn > shiftStart && lateHours > shiftLateGracePeriodMinutes / 60
            ? lateHours * 60
            : 0;
        var undertimeMinutes = timeOut < shiftEnd ? HoursBetween(timeOut, shiftEnd) * 60 : 0;

        return new EmployeeDailyAttendanceMetrics(shiftHours, Math.Min(shiftHours, loggedHours), loggedHours,
            approvedOvertime ? loggedHours - shiftHours : 0, CalculateNightHours(timeIn, timeOut, timeIn),
            lateMinutes, undertimeMinutes);
    }

    internal static double CalculateNightHours(DateTime workStart, DateTime workEnd, DateTime checkIn)
    {
        // The night window is anchored to the actual check-in date, including when work is split.
        var nightStart = checkIn.Date.AddHours(22);
        var nightEnd = checkIn.Date.AddHours(30);
        return new AttendanceInterval(workStart, workEnd)
            .Intersect(new AttendanceInterval(nightStart, nightEnd))?.Duration.TotalHours ?? 0;
    }

    private static double HoursBetween(DateTime start, DateTime end) => (end - start).TotalMinutes / 60;
}
