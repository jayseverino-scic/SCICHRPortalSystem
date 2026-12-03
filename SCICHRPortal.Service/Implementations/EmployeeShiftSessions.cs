using SCICHRPortal.Data.Entities;
using SCICHRPortal.Utility.Helpers;

namespace SCICHRPortal.Service.Implementations
{
    public enum AttendanceSessionPhase
    {
        All,
        Daytime,
        Overnight
    }

    public static class EmployeeShiftSessions
    {
        public static EmployeeShift? At(IEnumerable<EmployeeShift> periods, DateTime timestamp) => periods.SingleOrDefault(row =>
            !row.Deleted && (row.EffectiveStartDate == null || row.EffectiveStartDate <= timestamp) &&
            (row.EffectiveEndDate == null || timestamp < row.EffectiveEndDate));

        public static (DateTime? Start, DateTime? End) Window(EmployeeShift row, DateTime date)
        {
            var (start, end) = date.DayOfWeek switch
            {
                DayOfWeek.Monday => (row.MondayShiftStart, row.MondayShiftEnd),
                DayOfWeek.Tuesday => (row.TuesdayShiftStart, row.TuesdayShiftEnd),
                DayOfWeek.Wednesday => (row.WednesdayShiftStart, row.WednesdayShiftEnd),
                DayOfWeek.Thursday => (row.ThursdayShiftStart, row.ThursdayShiftEnd),
                DayOfWeek.Friday => (row.FridayShiftStart, row.FridayShiftEnd),
                DayOfWeek.Saturday => (row.SaturdayShiftStart, row.SaturdayShiftEnd),
                _ => (row.SundayShiftStart, row.SundayShiftEnd)
            };
            if (start == null || end == null) return (null, null);
            var from = PhilippineTime.SessionStart(date, start);
            var until = PhilippineTime.SessionStart(date, end);
            if (until <= from) until = until.AddDays(1);
            return (from, until);
        }

        public static (List<EmployeeTimeLog> Sessions, List<string> Errors) Build(int employeeId,
            IEnumerable<BiometricsLog> source, List<EmployeeShift> periods, DateTime from, DateTime until,
            AttendanceSessionPhase phase = AttendanceSessionPhase.All)
        {
            var sessions = new List<EmployeeTimeLog>();
            var errors = new List<string>();
            var punches = source.Where(row => row.Date.HasValue && row.Time.HasValue)
                .Select(row => (Timestamp: PhilippineTime.SessionStart(row.Date!.Value, row.Time), Row: row))
                .OrderBy(row => row.Timestamp).ToList();
            var index = 0;
            bool IsInRange(DateTime date) => date.Date >= from.Date && date.Date <= until.Date;
            while (index < punches.Count)
            {
                var first = punches[index];
                EmployeeShift? assignment;
                try { assignment = At(periods, first.Timestamp); }
                catch (InvalidOperationException)
                {
                    if (phase == AttendanceSessionPhase.All || IsInRange(first.Timestamp))
                    {
                        errors.Add($"Employee {employeeId}, {first.Timestamp:yyyy-MM-dd}: overlapping assignment periods.");
                        break;
                    }
                    index++;
                    continue;
                }
                if (assignment == null)
                {
                    if (phase != AttendanceSessionPhase.Overnight && IsInRange(first.Timestamp))
                        errors.Add($"Employee {employeeId}, {first.Timestamp:yyyy-MM-dd HH:mm}: no effective assignment.");
                    index++;
                    continue;
                }
                var window = Window(assignment, first.Timestamp.Date);
                var previous = Window(assignment, first.Timestamp.Date.AddDays(-1));
                if (previous.Start is { } previousStart && previous.End is { } previousEnd
                    && previousEnd >= first.Timestamp && previousEnd.Date > previousStart.Date)
                {
                    // A checkout with no preceding clock-in is not a new overnight session.
                    var reportMissingEntry = phase == AttendanceSessionPhase.All
                        ? IsInRange(first.Timestamp)
                        : phase == AttendanceSessionPhase.Overnight && IsInRange(previousStart);
                    if (IsPunch(first.Row, "OUT") && !assignment.IsNoShift)
                    {
                        while (index + 1 < punches.Count && punches[index + 1].Timestamp <= previousEnd &&
                               IsPunch(punches[index + 1].Row, "OUT"))
                            index++;
                        if (reportMissingEntry)
                            sessions.Add(CreateSession(employeeId, assignment, previous, null, punches[index]));
                    }
                    else if (reportMissingEntry)
                    {
                        errors.Add($"Employee {employeeId}, {first.Timestamp:yyyy-MM-dd HH:mm}: overnight entry is missing; review the punches.");
                    }
                    index++;
                    continue;
                }
                if ((window.Start == null || window.End == null) && !assignment.IsNoShift && !assignment.IsFlexibleShift)
                {
                    if (phase != AttendanceSessionPhase.Overnight && IsInRange(first.Timestamp))
                        errors.Add($"Employee {employeeId}, {first.Timestamp:yyyy-MM-dd}: schedule times are incomplete.");
                    index++;
                    continue;
                }
                var overnight = window.End.HasValue && window.End.Value.Date > first.Timestamp.Date;
                var include = phase == AttendanceSessionPhase.All || (phase == AttendanceSessionPhase.Overnight) == overnight;
                var cutoff = first.Timestamp.Date.AddDays(overnight ? 2 : 1);
                DateTime? ownershipBoundary = null;
                DateTime? nextStart = null;
                // A later scheduled shift starts a separate session, including a
                // restoration after the assignment expires during overnight checkout.
                for (var day = 0; day <= 2; day++)
                {
                    foreach (var period in periods)
                    {
                        var nextWindow = Window(period, first.Timestamp.Date.AddDays(day));
                        if (nextWindow.Start > (window.Start ?? first.Timestamp) && nextWindow.Start > first.Timestamp &&
                            nextWindow.Start < cutoff && At(periods, nextWindow.Start.Value) == period &&
                            (!nextStart.HasValue || nextWindow.Start < nextStart))
                        {
                            nextStart = nextWindow.Start.Value;
                        }
                    }
                }
                if (nextStart.HasValue)
                {
                    var boundary = nextStart.Value;
                    // Partition adjacent session windows at the gap midpoint, also
                    // for recurring shifts. Choose the nearest start before splitting
                    // so database enumeration order cannot affect punch ownership.
                    var splitGap = window.End.HasValue && window.End.Value < boundary;
                    if (splitGap) boundary = window.End!.Value.AddTicks((boundary - window.End.Value).Ticks / 2);
                    if (boundary > first.Timestamp && boundary < cutoff)
                    {
                        cutoff = boundary;
                        ownershipBoundary = splitGap ? boundary : null;
                    }
                }
                var lastIndex = index;
                while (lastIndex + 1 < punches.Count && punches[lastIndex + 1].Timestamp < cutoff) lastIndex++;
                if (include && ownershipBoundary.HasValue && lastIndex + 1 < punches.Count &&
                    punches[lastIndex + 1].Timestamp == ownershipBoundary &&
                    IsInRange(phase == AttendanceSessionPhase.All ? punches[lastIndex + 1].Timestamp : first.Timestamp))
                    errors.Add($"Employee {employeeId}, {ownershipBoundary:yyyy-MM-dd HH:mm}: punch falls between sessions; review the pair.");
                if (include && IsInRange(first.Timestamp))
                {
                    var lastInIndex = -1;
                    var lastOutIndex = -1;
                    for (var punchIndex = index; punchIndex <= lastIndex; punchIndex++)
                    {
                        if (IsPunch(punches[punchIndex].Row, "IN")) lastInIndex = punchIndex;
                        if (IsPunch(punches[punchIndex].Row, "OUT")) lastOutIndex = punchIndex;
                    }

                    if (lastInIndex >= 0 && lastOutIndex >= 0 && punches[lastOutIndex].Timestamp > punches[lastInIndex].Timestamp)
                    {
                        sessions.Add(CreateSession(employeeId, assignment, window, punches[lastInIndex], punches[lastOutIndex]));
                    }
                    else if ((lastInIndex >= 0) != (lastOutIndex >= 0) && !assignment.IsNoShift && window.Start < window.End)
                    {
                        sessions.Add(CreateSession(employeeId, assignment, window,
                            lastInIndex >= 0 ? punches[lastInIndex] : null, lastOutIndex >= 0 ? punches[lastOutIndex] : null));
                    }
                    else if (lastInIndex < 0)
                    {
                        errors.Add($"Employee {employeeId}, {first.Timestamp:yyyy-MM-dd HH:mm}: a matching check-in is missing.");
                    }
                    else
                    {
                        errors.Add($"Employee {employeeId}, {punches[lastInIndex].Timestamp:yyyy-MM-dd HH:mm}: a matching checkout after the last check-in is missing.");
                    }
                }
                index = lastIndex + 1;
            }
            return (sessions, errors);
        }

        private static bool IsPunch(BiometricsLog row, string type) =>
            string.Equals(row.LogType?.Trim(), type, StringComparison.OrdinalIgnoreCase);

        private static EmployeeTimeLog CreateSession(int employeeId, EmployeeShift assignment,
            (DateTime? Start, DateTime? End) window,
            (DateTime Timestamp, BiometricsLog Row)? entry, (DateTime Timestamp, BiometricsLog Row)? exit)
        {
            var dateIn = (entry?.Timestamp ?? window.Start ?? exit?.Timestamp)?.Date;
            return new EmployeeTimeLog
            {
                EmployeeId = employeeId,
                DateIn = dateIn,
                DateOut = exit?.Timestamp.Date ?? dateIn,
                TimeIn = entry?.Timestamp,
                TimeOut = exit?.Timestamp,
                ShiftStart = window.Start ?? entry?.Timestamp,
                ShiftEnd = window.End ?? exit?.Timestamp,
                IsFlexibleShift = assignment.IsFlexibleShift,
                IsNoShift = assignment.IsNoShift,
                IsNoBreak = assignment.IsNoBreak,
                ProjectTimeIn = TimeLogChanges.Optional(entry?.Row.ProjectName),
                ProjectTimeOut = TimeLogChanges.Optional(exit?.Row.ProjectName),
                DeviceTimeIn = TimeLogChanges.Optional(entry?.Row.DeviceName),
                DeviceTimeOut = TimeLogChanges.Optional(exit?.Row.DeviceName),
                SystemRemarks = entry?.Row.ImportSource == "File" || exit?.Row.ImportSource == "File" ? "File" : "Biometrics"
            };
        }
    }
}
