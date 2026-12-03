using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Repository.Interfaces;

namespace SCICHRPortal.Repository.Implementations;

public sealed class AttendanceRequestRepository(ApplicationContext context) : IAttendanceRequestRepository
{
    public Task<bool> IsProjectVisibleAsync(int projectId, CancellationToken cancellationToken) =>
        context.Project.AnyAsync(row => row.Id == projectId && !row.Deleted, cancellationToken);

    public async Task<IReadOnlyList<AttendanceRequestEmployee>> GetEmployeesAsync(int? projectId,
        int[]? employeeIds, CancellationToken cancellationToken)
    {
        var query = context.Employee.AsNoTracking().Where(row => !row.Deleted);
        if (projectId.HasValue)
            query = query.Where(row => row.ProjectId == projectId);
        if (employeeIds != null)
            query = query.Where(row => employeeIds.Contains(row.EmployeeId));
        return await query.Select(row => new AttendanceRequestEmployee(row.EmployeeId, row.EmployeeNo))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetAmbiguousEmployeeNumbersAsync(string[] numbers,
        CancellationToken cancellationToken)
    {
        // Check uniqueness for numbers from scoped employees. No other employee records are returned.
        return await context.Database.SqlQuery<string>($"""
            SELECT upper(btrim("EmployeeNo")) AS "Value"
            FROM "Employee"
            WHERE NOT "Deleted" AND upper(btrim("EmployeeNo")) = ANY ({numbers})
            GROUP BY upper(btrim("EmployeeNo"))
            HAVING count(*) > 1
            """).ToListAsync(cancellationToken);
    }



    public async Task<AttendanceRequestPeriod?> GetActualLogBoundsAsync(int projectId, DateOnly first, DateOnly last,
        CancellationToken cancellationToken)
    {
        var start = first.ToDateTime(TimeOnly.MinValue);
        var end = last.ToDateTime(TimeOnly.MinValue).AddDays(1);
        var bounds = await context.EmployeeTimeLog.AsNoTracking()
            .Where(log => !log.Deleted && log.DateIn >= start && log.DateIn < end && log.Employee != null &&
                !log.Employee.Deleted && (projectId == 0 || log.Employee.ProjectId == projectId))
            .GroupBy(log => 1)
            .Select(group => new
            {
                EarliestPunch = group.Min(log => log.TimeIn),
                EarliestCheckout = group.Min(log => log.TimeOut),
                EarliestShift = group.Min(log => log.ShiftStart),
                LatestPunch = group.Max(log => log.TimeIn),
                LatestCheckout = group.Max(log => log.TimeOut),
                LatestShift = group.Max(log => log.ShiftEnd)
            }).SingleOrDefaultAsync(cancellationToken);

        if (bounds == null)
            return null;

        var earliest = new[] { bounds.EarliestPunch, bounds.EarliestCheckout, bounds.EarliestShift }.Min();
        var latest = new[] { bounds.LatestPunch, bounds.LatestCheckout, bounds.LatestShift }.Max();
        return earliest is { } from && latest is { } to ? new AttendanceRequestPeriod(from, to) : null;
    }

    public async Task<IReadOnlyList<AttendanceRequestOvertimeWindow>> GetSavedOvertimeWindowsAsync(int projectId,
        DateOnly first, DateOnly last, CancellationToken cancellationToken)
    {
        var snapshots = await context.EmployeeDailyAttendanceComputation.AsNoTracking()
            .Where(row => (projectId == 0 || row.ProjectId == projectId) && row.AttendanceDate >= first &&
                row.AttendanceDate <= last && !row.Deleted && row.AttendanceRequestData != null &&
                row.Employee != null && !row.Employee.Deleted && row.Employee.ProjectId == row.ProjectId)
            .Select(row => new { row.EmployeeId, row.AttendanceRequestData })
            .ToListAsync(cancellationToken);
        return snapshots.SelectMany(row => (JsonSerializer.Deserialize<AttendanceRequestMatch[]>(row.AttendanceRequestData!) ?? [])
                .Where(match => match.Kind == AttendanceRequestKind.Overtime && match.ApprovedFrom < match.ApprovedTo &&
                    match.ApprovedHours > 0)
                .Select(match => new AttendanceRequestOvertimeWindow(row.EmployeeId, match.ApprovedFrom!.Value, match.ApprovedTo!.Value)))
            .Distinct().ToArray();
    }

    public async Task<IReadOnlyList<AttendanceRequestLogWindow>> GetOvertimeLogWindowsAsync(int projectId,
        int[] employeeIds, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        return await context.EmployeeTimeLog.AsNoTracking()
            .Where(log => !log.Deleted && log.DateIn != null && employeeIds.Contains(log.EmployeeId) &&
                log.Employee != null && !log.Employee.Deleted && (projectId == 0 || log.Employee.ProjectId == projectId) &&
                log.TimeIn < to && from < log.TimeOut && log.TimeIn < log.TimeOut)
            .Select(log => new AttendanceRequestLogWindow(log.EmployeeId, DateOnly.FromDateTime(log.DateIn!.Value),
                log.TimeIn!.Value, log.TimeOut!.Value))
            .ToListAsync(cancellationToken);
    }

    public async Task<ILookup<int, AttendanceRequestMatch>> GetPortalRequestsAsync(int[] employeeIds,
        DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var business = await context.OfficialBusiness.AsNoTracking()
            .Where(row => !row.Deleted && employeeIds.Contains(row.EmployeeId) && row.From < to && from < row.To)
            .Select(row => new { row.EmployeeId, Id = row.OfficialBusinessId, row.From, row.To })
            .ToListAsync(cancellationToken);
        var leave = await context.Leave.AsNoTracking()
            .Where(row => !row.Deleted && employeeIds.Contains(row.EmployeeId) && row.From < to && from < row.To)
            .Select(row => new { row.EmployeeId, Id = row.LeaveId, row.From, row.To })
            .ToListAsync(cancellationToken);

        return business.Select(row => (row.EmployeeId, Match: new AttendanceRequestMatch(
                AttendanceRequestKind.OfficialBusiness, "Portal", $"OB-{row.Id}", row.From, row.To)))
            .Concat(leave.Select(row => (row.EmployeeId, Match: new AttendanceRequestMatch(
                AttendanceRequestKind.Leave, "Portal", $"Leave-{row.Id}", row.From, row.To))))
            .ToLookup(row => row.EmployeeId, row => row.Match);
    }
}
