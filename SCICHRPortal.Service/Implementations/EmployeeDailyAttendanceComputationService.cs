using System.Text.Json;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Data.Entities.Metadatas;
using SCICHRPortal.Repository.Interfaces;
using SCICHRPortal.Service.Interfaces;

namespace SCICHRPortal.Service.Implementations;

public sealed class EmployeeDailyAttendanceComputationService(IEmployeeDailyAttendanceComputationRepository repository,
    IAttendanceRequestService requests) : IEmployeeDailyAttendanceComputationService
{
    public Task<EmployeeDailyAttendanceComputationPage> GetPageAsync(DateOnly attendanceDate, int projectId, int draw,
        int start, int length, CancellationToken cancellationToken) =>
        repository.GetPageAsync(attendanceDate, projectId, draw, start, length, cancellationToken);

    public async Task<IReadOnlyList<EmployeeAttendanceDailyRow>> GetComputeRowsAsync(int projectId,
        DateOnly attendanceDate, CancellationToken cancellationToken)
    {
        var refresh = await requests.GetRefreshAsync(projectId, attendanceDate, cancellationToken);
        if (refresh is null)
            return [];

        var sources = new Dictionary<DateOnly, DailyAttendanceComputationSource>();
        for (var date = refresh.FirstDate; date <= refresh.LastDate; date = date.AddDays(1))
            sources.Add(date, await repository.GetComputeSourceAsync(projectId, date, cancellationToken));

        var batch = Compute(sources, refresh.Requests, updateLinks: false, cancellationToken)[attendanceDate];
        var source = sources[attendanceDate];
        var approvals = GetLatestApprovals(source.Approvals);
        var employees = source.Employees.ToDictionary(employee => employee.EmployeeId);
        return batch.Rows.Select(row => ToDailyRow(row, employees[row.EmployeeId],
            row.TimeLogId is { } id ? approvals.GetValueOrDefault(id)?.EmployeeAttendanceId ?? 0 : 0)).ToArray();
    }

    private static EmployeeAttendanceDailyRow ToDailyRow(EmployeeDailyAttendanceComputation row,
        Employee employee, int employeeAttendanceId) => new()
    {
        EmployeeAttendanceId = employeeAttendanceId,
        TimeLogId = row.TimeLogId,
        EmployeeId = row.EmployeeId,
        EmployeeName = $"{employee.LastName}, {employee.FirstName}",
        ProjectName = employee.Project?.Name,
        TimeIn = row.TimeIn,
        TimeOut = row.TimeOut,
        ShiftStart = row.ShiftStart,
        ShiftEnd = row.ShiftEnd,
        IsFlexibleShift = row.IsFlexibleShift,
        IsNoShift = row.IsNoShift,
        IsNoBreak = row.IsNoBreak,
        ShiftHours = row.ShiftHours,
        RegularHour = row.RegularHour,
        TotalLoggedHours = row.TotalLoggedHours,
        ApprovedOT = row.ApprovedOT,
        OTHours = row.OTHours,
        NDHours = row.NDHours,
        ShiftUndertime = row.ShiftUndertime,
        ShiftLate = row.ShiftLate,
        OfficialBusinessHours = row.OfficialBusinessHours,
        LeaveHours = row.LeaveHours,
        UncoveredHours = row.UncoveredHours,
        FiledOvertimeRequestCount = row.FiledOvertimeRequestCount,
        ApprovedHoliday = row.ApprovedHoliday,
        ApprovedHolidayOT = row.ApprovedHolidayOT,
        ApprovedSPHoliday = row.ApprovedSPHoliday,
        ApprovedSPHolidayOT = row.ApprovedSPHolidayOT,
        ApprovedRestDay = row.ApprovedRestDay,
        ApprovedRestDayOT = row.ApprovedRestDayOT,
        Department = employee.Department is { Deleted: false } department ? department.DepartmentName : null
    };

    public Task<bool> SaveApprovalEditsAsync(DateOnly attendanceDate, IReadOnlyList<AttendanceApprovalEdit> edits,
        ImportAudit audit, CancellationToken cancellationToken) =>
        repository.SaveApprovalEditsAsync(attendanceDate, edits, audit, ApplyApprovalEdits, cancellationToken);

    private static DailyAttendanceApprovalBatch ApplyApprovalEdits(
        IReadOnlyDictionary<int, EmployeeDailyAttendanceComputation> saved, IReadOnlyList<EmployeeAttendance> reviews,
        IReadOnlyList<AttendanceApprovalEdit> edits)
    {
        var current = GetLatestApprovals(reviews);
        var approvals = new List<EmployeeAttendance>(edits.Count);
        var rows = new List<EmployeeDailyAttendanceComputation>(edits.Count);
        foreach (var edit in edits)
        {
            var row = saved[edit.TimeLogId];
            var review = current.GetValueOrDefault(edit.TimeLogId);
            row.ApprovedHoliday = edit.ApprovedHoliday ?? row.ApprovedHoliday;
            row.ApprovedHolidayOT = edit.ApprovedHolidayOT ?? row.ApprovedHolidayOT;
            row.ApprovedSPHoliday = edit.ApprovedSPHoliday ?? row.ApprovedSPHoliday;
            row.ApprovedSPHolidayOT = edit.ApprovedSPHolidayOT ?? row.ApprovedSPHolidayOT;
            row.ApprovedRestDay = edit.ApprovedRestDay ?? row.ApprovedRestDay;
            row.ApprovedRestDayOT = edit.ApprovedRestDayOT ?? row.ApprovedRestDayOT;
            rows.Add(row);
            approvals.Add(new EmployeeAttendance
            {
                EmployeeAttendanceId = review?.EmployeeAttendanceId ?? 0,
                TimeLogId = edit.TimeLogId,
                EmployeeId = row.EmployeeId,
                CreatedAt = review?.CreatedAt ?? default,
                TimeIn = row.TimeIn ?? review?.TimeIn ?? default,
                TimeOut = row.TimeOut ?? review?.TimeOut ?? default,
                ShiftStart = row.ShiftStart,
                ShiftEnd = row.ShiftEnd,
                IsFlexibleShift = row.IsFlexibleShift,
                IsNoShift = row.IsNoShift,
                IsNoBreak = row.IsNoBreak,
                ShiftHours = row.ShiftHours,
                RegularHour = row.RegularHour,
                TotalLoggedHours = row.TotalLoggedHours,
                OTHours = row.OTHours,
                NDHours = row.NDHours,
                ShiftLate = row.ShiftLate.GetValueOrDefault(),
                ShiftUndertime = row.ShiftUndertime.GetValueOrDefault(),
                ApprovedOT = row.ApprovedOT,
                ApprovedHoliday = row.ApprovedHoliday,
                ApprovedHolidayOT = row.ApprovedHolidayOT,
                ApprovedSPHoliday = row.ApprovedSPHoliday,
                ApprovedSPHolidayOT = row.ApprovedSPHolidayOT,
                ApprovedRestDay = row.ApprovedRestDay,
                ApprovedRestDayOT = row.ApprovedRestDayOT
            });
        }
        return new DailyAttendanceApprovalBatch(approvals, rows);
    }

    public Task<DailyAttendanceReimportResult?> ReimportAsync(int projectId, DateOnly attendanceDate, ImportAudit audit,
        CancellationToken cancellationToken) => repository.WithRefreshLockAsync(projectId, async () =>
        {
            var refresh = await requests.GetRefreshAsync(projectId, attendanceDate, cancellationToken);
            if (refresh is null)
                return null;

            return await repository.SaveAsync(projectId, attendanceDate, refresh.FirstDate, refresh.LastDate, audit,
                sources => Compute(sources, refresh.Requests, updateLinks: true, cancellationToken), cancellationToken);
        }, cancellationToken);

    public async Task<DailyAttendanceReimportResult?> CompleteImportPhaseAsync(int projectId, DateOnly attendanceDate,
        AttendanceSessionPhase phase, ImportAudit audit, CancellationToken cancellationToken)
    {
        if (phase is not (AttendanceSessionPhase.Daytime or AttendanceSessionPhase.Overnight))
            throw new ArgumentOutOfRangeException(nameof(phase));

        var ready = await repository.RecordImportPhaseAsync(projectId, attendanceDate,
            phase == AttendanceSessionPhase.Overnight, audit, cancellationToken);
        return ready ? await ReimportAsync(projectId, attendanceDate, audit, cancellationToken) : null;
    }

    private static IReadOnlyDictionary<DateOnly, DailyAttendanceComputationBatch> Compute(
        IReadOnlyDictionary<DateOnly, DailyAttendanceComputationSource> sources,
        IReadOnlyDictionary<int, IReadOnlyList<AttendanceRequestMatch>> matches, bool updateLinks,
        CancellationToken cancellationToken)
    {
        var days = new Dictionary<DateOnly, (DailyAttendanceComputationSource Source, List<EmployeeTimeLog> Logs,
            Dictionary<int, EmployeeAttendance> Approvals, List<DailyAttendanceSkippedLog> Skipped)>();
        foreach (var (date, source) in sources)
        {
            var approvals = GetLatestApprovals(source.Approvals);
            var skipped = new List<DailyAttendanceSkippedLog>();
            if (updateLinks)
            {
                foreach (var log in source.TimeLogs)
                {
                    var current = AttendanceRequestService.ForLog(log, matches);
                    if (log.AttendanceRequestsPending != false || !log.AttendanceRequests.SequenceEqual(current))
                        AttendanceRequestService.SetMatches(log, current, false);
                }
            }

            var logs = source.TimeLogs.Where(log => AttendanceRequestHours.Punches(log) == null).ToList();
            foreach (var group in source.TimeLogs.Where(log => AttendanceRequestHours.Punches(log) != null)
                         .GroupBy(log => (log.EmployeeId, log.TimeIn, log.TimeOut)))
            {
                var retained = group.OrderByDescending(log => GetSavedLogPriority(source.SavedLogDeletionStates, log.TimeLogId))
                    .ThenByDescending(log => approvals.TryGetValue(log.TimeLogId, out var approval)
                        ? approval.UpdatedAt ?? approval.CreatedAt : DateTime.MinValue)
                    .ThenBy(log => log.TimeLogId).First();
                logs.Add(retained);
                foreach (var duplicate in group.Where(log => log.TimeLogId != retained.TimeLogId))
                    skipped.Add(new DailyAttendanceSkippedLog(duplicate.TimeLogId,
                        $"Identical punches are already covered by time log {retained.TimeLogId}."));
            }
            days.Add(date, (source, logs, approvals, skipped));
        }

        var batches = days.ToDictionary(day => day.Key, day =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (source, logs, approvals, skipped) = day.Value;
            return ComputeDay(day.Key, source, logs, approvals, matches, skipped, cancellationToken);
        });
        var eligible = batches.Values.SelectMany(batch => batch.Rows).Where(row => row.TimeLogId.HasValue)
            .ToDictionary(row => row.TimeLogId.GetValueOrDefault());
        var overtime = AttendanceRequestHours.AllocateOvertime(days.Values.SelectMany(day => day.Logs)
            .Where(log => eligible.ContainsKey(log.TimeLogId)), matches);

        foreach (var (logId, hours) in overtime)
        {
            var row = eligible[logId];
            row.OTHours = hours;
            row.ApprovedOT = true;
            if (row.IsNoShift)
                row.RegularHour = Math.Max(0, row.TotalLoggedHours - hours);
        }

        return batches;
    }

    private static DailyAttendanceComputationBatch ComputeDay(DateOnly date, DailyAttendanceComputationSource source,
        IReadOnlyList<EmployeeTimeLog> logs, IReadOnlyDictionary<int, EmployeeAttendance> approvals,
        IReadOnlyDictionary<int, IReadOnlyList<AttendanceRequestMatch>> matches, List<DailyAttendanceSkippedLog> skipped,
        CancellationToken cancellationToken)
    {
        var rows = new List<EmployeeDailyAttendanceComputation>();
        var logsByEmployee = logs.ToLookup(log => log.EmployeeId);
        var periodsByEmployee = source.ShiftPeriods.ToLookup(row => row.EmployeeId);
        foreach (var employee in source.Employees)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var employeeMatches = matches.GetValueOrDefault(employee.EmployeeId) ?? [];
            var periods = periodsByEmployee[employee.EmployeeId];
            var employeeLogs = logsByEmployee[employee.EmployeeId];
            var windows = new HashSet<AttendanceInterval>();
            foreach (var group in employeeLogs.Where(log => AttendanceRequestHours.Shift(log) != null)
                         .GroupBy(log => AttendanceRequestHours.Shift(log).GetValueOrDefault()))
            {
                var window = group.Key;
                var windowMatches = CoverageMatches(employeeMatches, window);
                var sessions = group.Where(log => AttendanceRequestHours.Punches(log) != null || windowMatches.Length > 0)
                    .OrderByDescending(log => AttendanceRequestHours.Punches(log) != null)
                    .ThenBy(log => log.TimeIn ?? log.TimeOut).ThenBy(log => log.TimeLogId).ToArray();
                foreach (var log in group.Except(sessions))
                    skipped.Add(new DailyAttendanceSkippedLog(log.TimeLogId, "A valid check-in and checkout are missing."));
                if (sessions.Length == 0)
                    continue;

                windows.Add(window);
                var first = sessions[0];
                var timeIn = sessions.Min(log => ObservedTime(log, log.TimeIn));
                var timeOut = sessions.Max(log => ObservedTime(log, log.TimeOut));
                int grace;
                try
                {
                    grace = GraceMinutes(source, periods, timeIn ?? window.Start);
                }
                catch (InvalidOperationException)
                {
                    skipped.AddRange(sessions.Select(log => new DailyAttendanceSkippedLog(log.TimeLogId,
                        "The employee has overlapping shift assignments.")));
                    continue;
                }

                var coverage = MeasureCoverage(window, sessions.Select(AttendanceRequestHours.Punches)
                    .OfType<AttendanceInterval>(), windowMatches, timeIn, timeOut, grace);
                var worked = new List<AttendanceInterval>();
                for (var index = 0; index < sessions.Length; index++)
                {
                    var log = sessions[index];
                    var row = CreateRow(employee, date, window, log, AttendanceRequestService.ForLog(log, matches),
                        approvals.GetValueOrDefault(log.TimeLogId));
                    var work = AttendanceRequestHours.Punches(log);
                    if (work is { } punch)
                        ApplyWork(row, punch, worked, window);
                    if (log == first)
                        ApplyCoverage(row, window, coverage);
                    rows.Add(row);
                }
            }

            var noShiftWork = new List<AttendanceInterval>();
            foreach (var log in employeeLogs.Where(log => AttendanceRequestHours.Shift(log) == null)
                         .OrderBy(log => log.TimeIn).ThenBy(log => log.TimeLogId))
            {
                if (!log.IsNoShift || AttendanceRequestHours.Punches(log) is not { } punches)
                {
                    skipped.Add(new DailyAttendanceSkippedLog(log.TimeLogId, "A valid punch pair or scheduled shift is missing."));
                    continue;
                }

                var row = CreateRow(employee, date, punches, log, AttendanceRequestService.ForLog(log, matches),
                    approvals.GetValueOrDefault(log.TimeLogId));
                ApplyWork(row, punches, noShiftWork, null);
                row.ShiftHours = row.TotalLoggedHours;
                row.ShiftLate = 0;
                row.ShiftUndertime = 0;
                rows.Add(row);
            }

            var workDate = date.ToDateTime(TimeOnly.MinValue);
            if (!employeeMatches.Any(match => match.Kind != AttendanceRequestKind.Overtime &&
                    match.From < workDate.AddDays(2) && workDate < match.To))
                continue;

            var scheduled = periods.Where(period => !period.IsNoShift)
                .Select(period => (Period: period, Window: EmployeeShiftSessions.Window(period, workDate)))
                .Where(item => item.Window.Start < item.Window.End &&
                    (item.Period.EffectiveStartDate == null || item.Period.EffectiveStartDate <= item.Window.Start) &&
                    (item.Period.EffectiveEndDate == null || item.Window.Start < item.Period.EffectiveEndDate))
                .ToArray();
            foreach (var (period, dates) in scheduled)
            {
                var window = new AttendanceInterval(dates.Start!.Value, dates.End!.Value);
                var windowMatches = CoverageMatches(employeeMatches, window);
                if (windowMatches.Length == 0 || windows.Any(recorded => recorded.Intersect(window) != null))
                    continue;
                if (periods.Count(candidate => (candidate.EffectiveStartDate == null || candidate.EffectiveStartDate <= window.Start) &&
                        (candidate.EffectiveEndDate == null || window.Start < candidate.EffectiveEndDate)) > 1)
                {
                    skipped.Add(new DailyAttendanceSkippedLog(null, "The employee has overlapping shift assignments.", employee.EmployeeId));
                    break;
                }

                var row = CreateRow(employee, date, window, null, windowMatches, null);
                row.IsFlexibleShift = period.IsFlexibleShift;
                row.IsNoBreak = period.IsNoBreak;
                var coverage = MeasureCoverage(window, [], windowMatches, null, null, 0);
                ApplyCoverage(row, window, coverage);
                rows.Add(row);
            }
        }

        return new DailyAttendanceComputationBatch(rows, skipped);
    }

    private static DateTime? ObservedTime(EmployeeTimeLog log, DateTime? time) =>
        log.TimeIn >= log.TimeOut ? null : time;

    private static AttendanceRequestMatch[] CoverageMatches(IEnumerable<AttendanceRequestMatch> matches,
        AttendanceInterval window) => matches.Where(match => match.Kind != AttendanceRequestKind.Overtime &&
            match.From < window.End && window.Start < match.To).ToArray();

    private static int GraceMinutes(DailyAttendanceComputationSource source, IEnumerable<EmployeeShift> periods, DateTime at)
    {
        var shift = EmployeeShiftSessions.At(periods, at);
        return shift is null ? 0 : source.GracePeriodMinutesByShiftId.GetValueOrDefault(shift.ShiftId);
    }

    private static AttendanceCoverage MeasureCoverage(AttendanceInterval window, IEnumerable<AttendanceInterval> work,
        AttendanceRequestMatch[] matches, DateTime? timeIn, DateTime? timeOut, int grace) =>
        AttendanceRequestHours.Calculate(window, work,
            matches.Where(row => row.Kind == AttendanceRequestKind.Leave).Select(row => new AttendanceInterval(row.From, row.To)),
            matches.Where(row => row.Kind == AttendanceRequestKind.OfficialBusiness).Select(row => new AttendanceInterval(row.From, row.To)),
            timeIn, timeOut, grace);

    private static void ApplyWork(EmployeeDailyAttendanceComputation row, AttendanceInterval punches,
        List<AttendanceInterval> covered, AttendanceInterval? shift)
    {
        var work = AttendanceRequestHours.Subtract([punches], AttendanceRequestHours.Union(covered)).ToArray();
        covered.Add(punches);
        row.TotalLoggedHours = work.Sum(interval => interval.Duration.TotalHours);
        row.NDHours = work.Sum(interval => EmployeeDailyAttendanceCalculator.CalculateNightHours(
            interval.Start, interval.End, punches.Start));
        row.RegularHour = shift is { } window
            ? AttendanceRequestHours.WorkedHours(window, work)
            : row.TotalLoggedHours;
    }

    private static void ApplyCoverage(EmployeeDailyAttendanceComputation row, AttendanceInterval shift, AttendanceCoverage coverage)
    {
        row.ShiftHours = shift.Duration.TotalHours;
        row.RegularHour += coverage.OBHours;
        row.OfficialBusinessHours = coverage.OBHours;
        row.LeaveHours = coverage.LeaveHours;
        row.UncoveredHours = coverage.UncoveredHours;
        row.ShiftLate = coverage.LateMinutes;
        row.ShiftUndertime = coverage.UndertimeMinutes;
    }

    private static EmployeeDailyAttendanceComputation CreateRow(Employee employee, DateOnly date, AttendanceInterval shift,
        EmployeeTimeLog? log, IReadOnlyList<AttendanceRequestMatch> matches, EmployeeAttendance? approval)
    {
        return new EmployeeDailyAttendanceComputation
        {
            ProjectId = employee.ProjectId.GetValueOrDefault(),
            AttendanceDate = date,
            TimeLogId = log?.TimeLogId,
            EmployeeId = employee.EmployeeId,
            TimeIn = log == null ? null : ObservedTime(log, log.TimeIn),
            TimeOut = log == null ? null : ObservedTime(log, log.TimeOut),
            ShiftStart = shift.Start,
            ShiftEnd = shift.End,
            IsFlexibleShift = log?.IsFlexibleShift == true,
            IsNoShift = log?.IsNoShift == true,
            IsNoBreak = log?.IsNoBreak == true,
            AttendanceRequestData = JsonSerializer.Serialize(matches),
            FiledOvertimeRequestCount = matches.Count(row => row.Kind == AttendanceRequestKind.Overtime),
            ApprovedOT = matches.Any(AttendanceRequestService.IsApprovedOvertime),
            ApprovedHoliday = approval?.ApprovedHoliday == true,
            ApprovedHolidayOT = approval?.ApprovedHolidayOT == true,
            ApprovedSPHoliday = approval?.ApprovedSPHoliday == true,
            ApprovedSPHolidayOT = approval?.ApprovedSPHolidayOT == true,
            ApprovedRestDay = approval?.ApprovedRestDay == true,
            ApprovedRestDayOT = approval?.ApprovedRestDayOT == true
        };
    }

    private static Dictionary<int, EmployeeAttendance> GetLatestApprovals(IEnumerable<EmployeeAttendance> approvals) =>
        approvals.GroupBy(row => row.TimeLogId).ToDictionary(group => group.Key,
            group => group.OrderByDescending(row => row.UpdatedAt ?? row.CreatedAt)
                .ThenByDescending(row => row.EmployeeAttendanceId).First());

    private static int GetSavedLogPriority(IReadOnlyDictionary<int, bool> savedLogDeletionStates, int timeLogId) =>
        savedLogDeletionStates.TryGetValue(timeLogId, out var deleted) ? deleted ? 1 : 2 : 0;
}
