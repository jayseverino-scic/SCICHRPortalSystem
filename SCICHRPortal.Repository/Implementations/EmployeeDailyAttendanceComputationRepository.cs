using Microsoft.EntityFrameworkCore;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Repository.Interfaces;

namespace SCICHRPortal.Repository.Implementations;

public sealed class EmployeeDailyAttendanceComputationRepository(ApplicationContext context)
    : IEmployeeDailyAttendanceComputationRepository
{
    public async Task<EmployeeDailyAttendanceComputationPage> GetPageAsync(DateOnly attendanceDate, int projectId,
        int draw, int start, int length, CancellationToken cancellationToken)
    {
        var query = context.EmployeeDailyAttendanceComputation.AsNoTracking()
            .Where(row => row.AttendanceDate == attendanceDate && !row.Deleted);
        if (projectId != 0)
            query = query.Where(row => row.ProjectId == projectId);

        var count = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(row => row.Employee!.LastName)
            .ThenBy(row => row.Employee!.FirstName)
            .ThenBy(row => row.TimeIn)
            .ThenBy(row => row.TimeLogId)
            .ThenBy(row => row.ProjectId)
            .ThenBy(row => row.ComputationId)
            .Skip(start)
            .Take(length)
            .Select(row => new EmployeeDailyAttendanceComputationRow
            {
                AttendanceDate = row.AttendanceDate,
                ProjectId = row.ProjectId,
                ProjectName = row.Project!.Name,
                EmployeeAttendanceId = context.EmployeeAttendance
                    .Where(review => !review.Deleted && review.TimeLogId == row.TimeLogId)
                    .OrderByDescending(review => review.UpdatedAt ?? review.CreatedAt)
                    .ThenByDescending(review => review.EmployeeAttendanceId)
                    .Select(review => review.EmployeeAttendanceId)
                    .FirstOrDefault(),
                TimeLogId = row.TimeLogId,
                EmployeeId = row.EmployeeId,
                EmployeeNo = row.Employee!.EmployeeNo,
                EmployeeName = (row.Employee.LastName ?? "") + ", " + (row.Employee.FirstName ?? ""),
                Department = row.Employee.Department != null && !row.Employee.Department.Deleted
                    ? row.Employee.Department.DepartmentName : null,
                OfficialBusinessHours = row.OfficialBusinessHours,
                LeaveHours = row.LeaveHours,
                UncoveredHours = row.UncoveredHours,
                FiledOvertimeRequestCount = row.FiledOvertimeRequestCount,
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
                OTHours = row.OTHours,
                NDHours = row.NDHours,
                ShiftLate = row.ShiftLate,
                ShiftUndertime = row.ShiftUndertime,
                ApprovedOT = row.ApprovedOT,
                ApprovedHoliday = row.ApprovedHoliday,
                ApprovedHolidayOT = row.ApprovedHolidayOT,
                ApprovedSPHoliday = row.ApprovedSPHoliday,
                ApprovedSPHolidayOT = row.ApprovedSPHolidayOT,
                ApprovedRestDay = row.ApprovedRestDay,
                ApprovedRestDayOT = row.ApprovedRestDayOT
            }).ToListAsync(cancellationToken);

        return new EmployeeDailyAttendanceComputationPage(draw, count, count, rows);
    }

    public async Task<IReadOnlyList<EmployeeDailyAttendanceComputation>> GetForCutOffAsync(int projectId,
        DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default)
    {
        var query = context.EmployeeDailyAttendanceComputation.AsNoTracking()
            .Include(row => row.Employee)
            .Where(row => !row.Deleted && row.AttendanceDate >= fromDate && row.AttendanceDate <= toDate);
        if (projectId != 0)
            query = query.Where(row => row.ProjectId == projectId);

        return await query.OrderBy(row => row.AttendanceDate)
            .ThenBy(row => row.TimeLogId)
            .ThenBy(row => row.ProjectId)
            .ToListAsync(cancellationToken);
    }


    public async Task<DailyAttendanceReimportResult?> WithRefreshLockAsync(int projectId,
        Func<Task<DailyAttendanceReimportResult?>> refresh, CancellationToken cancellationToken)
    {
        if (!await context.Project.AnyAsync(project => project.Id == projectId && !project.Deleted, cancellationToken))
            return null;

        // Use a session lock so discovery and external reads can run before the write transaction starts.
        await context.Database.OpenConnectionAsync(cancellationToken);
        var locked = false;
        try
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_lock({ApplicationContext.AttendanceRefreshLockKey}, {projectId})", cancellationToken);
            locked = true;
            return await refresh();
        }
        finally
        {
            try
            {
                if (locked)
                    await context.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT pg_advisory_unlock({ApplicationContext.AttendanceRefreshLockKey}, {projectId})", CancellationToken.None);
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }

    public async Task<bool> RecordImportPhaseAsync(int projectId, DateOnly attendanceDate, bool overnight,
        ImportAudit audit, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.LockAttendanceDateAsync(projectId, attendanceDate, cancellationToken);
        if (!await context.Project.AnyAsync(project => project.Id == projectId && !project.Deleted, cancellationToken))
            throw new InvalidOperationException($"Project {projectId} is no longer active.");

        var checkpoint = await context.EmployeeDailyAttendanceImportCheckpoint
            .SingleOrDefaultAsync(row => row.ProjectId == projectId && row.AttendanceDate == attendanceDate,
                cancellationToken);
        if (checkpoint == null)
        {
            checkpoint = new EmployeeDailyAttendanceImportCheckpoint { ProjectId = projectId, AttendanceDate = attendanceDate };
            context.EmployeeDailyAttendanceImportCheckpoint.Add(checkpoint);
        }

        if (overnight)
            checkpoint.OvernightCompleted = true;
        else
            checkpoint.DaytimeCompleted = true;

        await context.SaveChangesAsync(audit);
        await transaction.CommitAsync(cancellationToken);
        return checkpoint.DaytimeCompleted && checkpoint.OvernightCompleted;
    }

    public async Task<DailyAttendanceReimportResult?> SaveAsync(int projectId, DateOnly attendanceDate,
        DateOnly firstDate, DateOnly lastDate, ImportAudit audit,
        Func<IReadOnlyDictionary<DateOnly, DailyAttendanceComputationSource>,
            IReadOnlyDictionary<DateOnly, DailyAttendanceComputationBatch>> compute,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var dates = Enumerable.Range(firstDate.DayNumber, lastDate.DayNumber - firstDate.DayNumber + 1)
            .Select(DateOnly.FromDayNumber).ToArray();
        foreach (var date in dates)
            await context.LockAttendanceDateAsync(projectId, date, cancellationToken);

        if (!await context.Project.AnyAsync(project => project.Id == projectId && !project.Deleted, cancellationToken))
            return null;

        var existing = await context.EmployeeDailyAttendanceComputation
            .Where(row => row.ProjectId == projectId && row.AttendanceDate >= firstDate && row.AttendanceDate <= lastDate)
            .ToListAsync(cancellationToken);
        var existingByDate = existing.ToLookup(row => row.AttendanceDate);
        var completedDates = await context.EmployeeDailyAttendanceImportCheckpoint.AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.AttendanceDate >= firstDate && row.AttendanceDate <= lastDate &&
                row.DaytimeCompleted && row.OvernightCompleted)
            .Select(row => row.AttendanceDate).ToListAsync(cancellationToken);
        var sources = new Dictionary<DateOnly, DailyAttendanceComputationSource>();
        var refreshDates = completedDates.Concat(existing.Select(row => row.AttendanceDate))
            .Append(attendanceDate).ToHashSet();
        foreach (var date in dates)
        {
            var logStates = GetSavedLogStates(existingByDate[date]);

            // Neighboring logs participate in the shared OT cap even if their date is awaiting nightly computation.
            sources.Add(date, await ReadSourceAsync(projectId, date, logStates, cancellationToken,
                trackLogs: refreshDates.Contains(date)));
        }

        var batches = compute(sources);
        var now = DateTime.UtcNow;
        foreach (var date in refreshDates.Order())
            StageSavedRows(existingByDate[date].ToDictionary(SavedRowKey.From), batches[date].Rows, audit.Actor, now);

        cancellationToken.ThrowIfCancellationRequested();
        await context.SaveChangesAsync(audit);
        await transaction.CommitAsync(cancellationToken);
        var requested = batches[attendanceDate];
        return new DailyAttendanceReimportResult(requested.Rows.Count, requested.SkippedLogs.Count, requested.SkippedLogs);
    }

    public async Task<bool> SaveApprovalEditsAsync(DateOnly attendanceDate, IReadOnlyList<AttendanceApprovalEdit> edits,
        ImportAudit audit, Func<IReadOnlyDictionary<int, EmployeeDailyAttendanceComputation>, IReadOnlyList<EmployeeAttendance>, IReadOnlyList<AttendanceApprovalEdit>,
            DailyAttendanceApprovalBatch?> compute, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var projectGroups = edits.GroupBy(edit => edit.ProjectId).OrderBy(group => group.Key).ToArray();
        var projectIds = projectGroups.Select(group => group.Key).ToArray();
        var activeProjectCount = await context.Project.CountAsync(project => projectIds.Contains(project.Id) &&
            !project.Deleted, cancellationToken);
        if (activeProjectCount != projectIds.Length)
            return false;

        var batches = new List<(Dictionary<int, EmployeeDailyAttendanceComputation> Existing, DailyAttendanceApprovalBatch Batch)>();
        foreach (var group in projectGroups)
        {
            var projectId = group.Key;
            await context.LockAttendanceDateAsync(projectId, attendanceDate, cancellationToken);

            var existing = await context.EmployeeDailyAttendanceComputation
                .Where(row => row.ProjectId == projectId && row.AttendanceDate == attendanceDate && row.TimeLogId.HasValue)
                .ToDictionaryAsync(row => row.TimeLogId.GetValueOrDefault(), cancellationToken);
            var projectEdits = group.ToArray();
            var editedRows = new Dictionary<int, EmployeeDailyAttendanceComputation>(projectEdits.Length);
            foreach (var edit in projectEdits)
            {
                if (!existing.TryGetValue(edit.TimeLogId, out var row) || row.Deleted)
                    return false;

                editedRows.Add(edit.TimeLogId, row);
            }

            if (!await LockApprovalSourcesAsync(projectId, editedRows.Keys.ToArray(), cancellationToken))
                return false;

            var ids = editedRows.Keys.ToArray();
            var logs = await context.EmployeeTimeLog.AsNoTracking().Where(row => ids.Contains(row.TimeLogId))
                .Select(row => new { row.TimeLogId, row.EmployeeId, row.DateIn }).ToListAsync(cancellationToken);
            if (logs.Count != ids.Length || logs.Any(log => log.EmployeeId != editedRows[log.TimeLogId].EmployeeId ||
                log.DateIn == null || DateOnly.FromDateTime(log.DateIn.Value) != attendanceDate))
                return false;

            var reviews = await context.EmployeeAttendance.AsNoTracking()
                .Where(row => !row.Deleted && ids.Contains(row.TimeLogId)).ToListAsync(cancellationToken);
            var batch = compute(editedRows, reviews, projectEdits);
            if (batch is null)
                return false;

            batches.Add((editedRows, batch));
        }

        var approvals = batches.SelectMany(item => item.Batch.Approvals).ToArray();
        var updatedApprovalIds = approvals.Where(approval => approval.EmployeeAttendanceId != 0)
            .Select(approval => approval.EmployeeAttendanceId).ToArray();
        var existingApprovals = await context.EmployeeAttendance
            .Where(approval => !approval.Deleted && updatedApprovalIds.Contains(approval.EmployeeAttendanceId))
            .ToDictionaryAsync(approval => approval.EmployeeAttendanceId, cancellationToken);
        if (existingApprovals.Count != updatedApprovalIds.Length)
            return false;

        var now = DateTime.UtcNow;
        foreach (var approval in approvals)
        {
            if (approval.EmployeeAttendanceId == 0)
            {
                approval.CreatedAt = now;
                approval.CreatedBy = audit.Actor;
                context.EmployeeAttendance.Add(approval);
            }
            else
            {
                var existing = existingApprovals[approval.EmployeeAttendanceId];
                approval.CreatedAt = existing.CreatedAt;
                approval.CreatedBy = existing.CreatedBy;
                approval.UpdatedAt = now;
                approval.UpdatedBy = audit.Actor;
                context.Entry(existing).CurrentValues.SetValues(approval);
            }
        }

        foreach (var (existing, batch) in batches)
            StageSavedRows(existing.Values.ToDictionary(SavedRowKey.From), batch.Rows, audit.Actor, now);

        cancellationToken.ThrowIfCancellationRequested();
        await context.SaveChangesAsync(audit);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task<bool> LockApprovalSourcesAsync(int projectId, int[] timeLogIds, CancellationToken cancellationToken)
    {
        // These IDs come from scoped saved rows. Keep ordinary time-log edits, employee transfers,
        // and project deactivation from changing the source during this save.
        var locked = await context.Database.SqlQuery<int>($"""
            SELECT log."TimeLogId" AS "Value"
            FROM "EmployeeTimeLog" AS log
            JOIN "Employee" AS employee ON employee."EmployeeId" = log."id"
            JOIN "Project" AS project ON project."Id" = employee."ProjectId"
            WHERE log."TimeLogId" = ANY({timeLogIds}) AND project."Id" = {projectId}
                AND NOT log."Deleted" AND NOT employee."Deleted" AND NOT project."Deleted"
            ORDER BY log."TimeLogId"
            FOR SHARE OF log, employee, project
            """).ToListAsync(cancellationToken);
        return locked.Count == timeLogIds.Length;
    }

    public async Task<DailyAttendanceComputationSource> GetComputeSourceAsync(int projectId, DateOnly attendanceDate,
        CancellationToken cancellationToken)
    {
        var savedRows = context.EmployeeDailyAttendanceComputation.AsNoTracking()
            .Where(row => row.AttendanceDate == attendanceDate && row.Employee!.ProjectId == row.ProjectId);
        if (projectId != 0)
            savedRows = savedRows.Where(row => row.ProjectId == projectId);

        var savedLogDeletionStates = await savedRows.Where(row => row.TimeLogId.HasValue)
            .ToDictionaryAsync(row => row.TimeLogId.GetValueOrDefault(), row => row.Deleted, cancellationToken);
        return await ReadSourceAsync(projectId, attendanceDate, savedLogDeletionStates, cancellationToken);
    }


    private async Task<DailyAttendanceComputationSource> ReadSourceAsync(int projectId, DateOnly attendanceDate,
        IReadOnlyDictionary<int, bool> savedLogDeletionStates, CancellationToken cancellationToken, bool trackLogs = false)
    {
        var start = attendanceDate.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        var through = end < DateTime.MaxValue.Date ? end.AddDays(1) : DateTime.MaxValue;
        var projectEmployees = context.Employee.AsNoTracking()
            .Where(employee => !employee.Deleted && employee.Project != null && !employee.Project.Deleted);
        if (projectId != 0)
            projectEmployees = projectEmployees.Where(employee => employee.ProjectId == projectId);
        var employees = await projectEmployees.Include(employee => employee.Project).Include(employee => employee.Department)
            .ToListAsync(cancellationToken);
        var employeeIds = employees.Select(employee => employee.EmployeeId).ToArray();
        var logs = context.EmployeeTimeLog.Where(log => !log.Deleted && employeeIds.Contains(log.EmployeeId) &&
            log.DateIn >= start && log.DateIn < end);
        if (!trackLogs)
            logs = logs.AsNoTracking();
        var timeLogs = await logs.OrderBy(log => log.TimeLogId).ToListAsync(cancellationToken);

        var timeLogIds = timeLogs.Select(log => log.TimeLogId).ToArray();
        var approvals = await context.EmployeeAttendance.AsNoTracking()
            .Where(row => !row.Deleted && timeLogIds.Contains(row.TimeLogId)).ToListAsync(cancellationToken);

        // Historical logs can store an actual check-in outside their recorded date.
        var firstPunch = timeLogs.Min(log => log.TimeIn) ?? start;
        var lastPunch = timeLogs.Max(log => log.TimeIn) ?? start;
        var firstAssignment = firstPunch < start ? firstPunch : start;
        var lastAssignment = lastPunch > through ? lastPunch : through;
        var periods = await context.EmployeeShift.AsNoTracking()
            .Where(row => !row.Deleted && employeeIds.Contains(row.EmployeeId) &&
                (row.EffectiveStartDate == null || row.EffectiveStartDate <= lastAssignment) &&
                (row.EffectiveEndDate == null || row.EffectiveEndDate > firstAssignment))
            .ToListAsync(cancellationToken);

        var shiftIds = periods.Select(period => period.ShiftId).Distinct().ToArray();
        var graceByShift = await context.Shift.AsNoTracking()
            .Where(shift => !shift.Deleted && shiftIds.Contains(shift.ShiftId))
            .ToDictionaryAsync(shift => shift.ShiftId, shift => shift.ShiftLateMinuteGracePeriod, cancellationToken);

        return new DailyAttendanceComputationSource(timeLogs, approvals, periods, graceByShift,
            savedLogDeletionStates, employees);
    }

    private static Dictionary<int, bool> GetSavedLogStates(IEnumerable<EmployeeDailyAttendanceComputation> rows) =>
        rows.Where(row => row.TimeLogId.HasValue).ToDictionary(row => row.TimeLogId.GetValueOrDefault(), row => row.Deleted);

    private readonly record struct SavedRowKey(int? TimeLogId, int EmployeeId, DateTime ShiftStart, DateTime ShiftEnd)
    {
        public static SavedRowKey From(EmployeeDailyAttendanceComputation row) => row.TimeLogId is { } id
            ? new(id, 0, default, default)
            : new(null, row.EmployeeId, row.ShiftStart, row.ShiftEnd);
    }

    private void StageSavedRows(Dictionary<SavedRowKey, EmployeeDailyAttendanceComputation> existing,
        IReadOnlyList<EmployeeDailyAttendanceComputation> rows, string actor, DateTime now)
    {
        foreach (var row in rows)
        {
            if (existing.Remove(SavedRowKey.From(row), out var saved))
            {
                row.ComputationId = saved.ComputationId;
                row.CreatedAt = saved.CreatedAt;
                row.CreatedBy = saved.CreatedBy;
                row.UpdatedAt = now;
                row.UpdatedBy = actor;
                context.Entry(saved).CurrentValues.SetValues(row);
            }
            else
            {
                row.CreatedAt = now;
                row.CreatedBy = actor;
                context.EmployeeDailyAttendanceComputation.Add(row);
            }
        }

        foreach (var stale in existing.Values.Where(row => !row.Deleted))
        {
            stale.Deleted = true;
            stale.UpdatedAt = now;
            stale.UpdatedBy = actor;
        }
    }
}
