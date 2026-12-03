using System.Text.Json;
using Microsoft.Extensions.Logging;
using Npgsql;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Repository.Interfaces;
using SCICHRPortal.Service.Interfaces;
using SCICHRPortal.Utility.Helpers;
using SCICHRPortal.Utility.Jira;

namespace SCICHRPortal.Service.Implementations;

public sealed class AttendanceRequestService(IAttendanceRequestRepository repository, IJiraRequestClient jira,
    IOvertimeRepository overtime, ILogger<AttendanceRequestService> logger) : IAttendanceRequestService
{
    public async Task MatchLogsAsync(IReadOnlyList<EmployeeTimeLog> logs, CancellationToken cancellationToken)
    {
        if (logs.Count == 0)
            return;

        var employees = await repository.GetEmployeesAsync(null, logs.Select(log => log.EmployeeId).Distinct().ToArray(),
            cancellationToken);
        var windows = logs.Select(AttendanceRequestHours.MatchWindow).OfType<AttendanceInterval>().ToArray();
        if (windows.Length == 0)
        {
            foreach (var log in logs)
                SetMatches(log, [], false);
            return;
        }

        var from = windows.Min(window => window.Start);
        var to = windows.Max(window => window.End);
        var local = await ReadPortalAsync(employees, from, to, cancellationToken);
        var external = await ReadExternalAsync(employees, from, to, cancellationToken, allowPartial: true);
        var matches = Merge(employees, local, external.Rows);
        foreach (var log in logs)
            SetMatches(log, ForLog(log, matches), external.Pending);
    }


    public async Task<AttendanceRequestRefresh?> GetRefreshAsync(int projectId, DateOnly date,
        CancellationToken cancellationToken)
    {
        if (projectId > 0 && !await repository.IsProjectVisibleAsync(projectId, cancellationToken))
            return null;

        var employees = await repository.GetEmployeesAsync(projectId > 0 ? projectId : null, null, cancellationToken);
        var first = date;
        var last = date;
        while (true)
        {
            var firstRead = first;
            var lastRead = last;
            var from = firstRead.ToDateTime(TimeOnly.MinValue);
            // Include the following checkout date for overnight sessions.
            var to = lastRead.ToDateTime(TimeOnly.MinValue).AddDays(2);
            var bounds = await repository.GetActualLogBoundsAsync(projectId, firstRead, lastRead, cancellationToken);
            if (bounds != null)
            {
                if (bounds.From < from) from = DateTime.SpecifyKind(bounds.From, DateTimeKind.Unspecified);
                if (bounds.To >= to) to = DateTime.SpecifyKind(
                    bounds.To < DateTime.MaxValue.AddSeconds(-1) ? bounds.To.AddSeconds(1) : DateTime.MaxValue,
                    DateTimeKind.Unspecified);
            }

            var external = await ReadExternalAsync(employees, from, to, cancellationToken);
            var previous = (await repository.GetSavedOvertimeWindowsAsync(projectId, firstRead, lastRead, cancellationToken))
                .ToHashSet();
            var current = external.Rows.SelectMany(entry => entry.Value.Where(IsApprovedOvertime)
                .Select(row => new AttendanceRequestOvertimeWindow(entry.Key, row.ApprovedFrom!.Value, row.ApprovedTo!.Value)));
            var windows = current.Concat(previous).Distinct().ToArray();
            if (windows.Length > 0)
            {
                var logs = await repository.GetOvertimeLogWindowsAsync(projectId, windows.Select(row => row.EmployeeId).Distinct().ToArray(),
                    windows.Min(row => row.From), windows.Max(row => row.To), cancellationToken);
                var logsByEmployee = logs.ToLookup(log => log.EmployeeId);
                foreach (var window in windows)
                {
                    var touched = logsByEmployee[window.EmployeeId]
                        .Where(log => log.From < window.To && window.From < log.To).ToArray();
                    if (!previous.Contains(window) && !touched.Any(log => log.AttendanceDate >= first && log.AttendanceDate <= last))
                        continue;

                    foreach (var log in touched)
                    {
                        if (log.AttendanceDate < first) first = log.AttendanceDate;
                        if (log.AttendanceDate > last) last = log.AttendanceDate;
                    }

                    // Revisit saved dates even if a linked punch was since moved or deleted.
                    if (previous.Contains(window))
                    {
                        var approvedStart = DateOnly.FromDateTime(window.From);
                        var approvedEnd = DateOnly.FromDateTime(window.To.AddTicks(-1));
                        if (approvedStart < first) first = approvedStart;
                        if (approvedEnd > last) last = approvedEnd;
                    }
                }
            }

            if (first != firstRead || last != lastRead)
                continue;

            var local = await ReadPortalAsync(employees, from, to, cancellationToken);
            return new AttendanceRequestRefresh(Merge(employees, local, external.Rows), first, last);
        }
    }

    internal static bool IsApprovedOvertime(AttendanceRequestMatch row) =>
        row.Kind == AttendanceRequestKind.Overtime && row.ApprovedFrom < row.ApprovedTo && row.ApprovedHours > 0;

    private async Task<Dictionary<int, IReadOnlyList<AttendanceRequestMatch>>> ReadPortalAsync(
        IReadOnlyList<AttendanceRequestEmployee> employees, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        var ids = employees.Select(employee => employee.EmployeeId).ToArray();
        var local = await repository.GetPortalRequestsAsync(ids, from, to, cancellationToken);
        return ids.ToDictionary(id => id, id => (IReadOnlyList<AttendanceRequestMatch>)local[id].ToArray());
    }

    private async Task<ExternalMatches> ReadExternalAsync(IReadOnlyList<AttendanceRequestEmployee> employees,
        DateTime from, DateTime to, CancellationToken cancellationToken, bool allowPartial = false)
    {
        var grouped = employees.Where(row => !string.IsNullOrWhiteSpace(row.EmployeeNo))
            .ToLookup(row => Normalize(row.EmployeeNo), StringComparer.Ordinal);
        var ambiguous = (await repository.GetAmbiguousEmployeeNumbersAsync(grouped.Select(group => group.Key).ToArray(),
            cancellationToken)).ToHashSet(StringComparer.Ordinal);
        var byNumber = grouped.Where(group => group.Count() == 1 && !ambiguous.Contains(group.Key))
            .ToDictionary(group => group.Key, group => group.Single().EmployeeId, StringComparer.Ordinal);
        var result = byNumber.Values.ToDictionary(id => id, _ => new List<AttendanceRequestMatch>());
        if (byNumber.Count == 0)
            return new ExternalMatches(result, false);

        var pending = false;
        await ReadJiraAsync(JiraRequestType.OfficialBusiness, AttendanceRequestKind.OfficialBusiness);
        await ReadJiraAsync(JiraRequestType.Leave, AttendanceRequestKind.Leave);

        try
        {
            var first = DateOnly.FromDateTime(from);
            if (first > DateOnly.MinValue)
                first = first.AddDays(-1);
            var rows = await overtime.GetAttendanceRequestsAsync(byNumber.Keys.ToArray(), first,
                DateOnly.FromDateTime(to.AddTicks(-1)), cancellationToken);
            foreach (var row in rows)
            {
                if (byNumber.TryGetValue(Normalize(row.employee_overtime_summary_employee_hris_id), out var id) &&
                    MapOvertime(row) is { } match && match.From < to && from < match.To)
                {
                    result[id].Add(match);
                }
            }
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or InvalidOperationException or IOException)
        {
            SourceUnavailable("Clara Forms", exception);
        }

        return new ExternalMatches(result, pending);

        async Task ReadJiraAsync(JiraRequestType type, AttendanceRequestKind kind)
        {
            var requests = new List<(int EmployeeId, AttendanceRequestMatch Match)>();
            try
            {
                string? cursor = null;
                var cursors = new HashSet<string>(StringComparer.Ordinal);
                do
                {
                    var page = await jira.GetAttendancePageAsync(type, from, to, cursor, cancellationToken);
                    foreach (var row in page.Data)
                    {
                        if (!byNumber.TryGetValue(Normalize(row.EmployeeNo), out var id) ||
                            row.From is not { } sourceStart || row.To is not { } sourceEnd)
                            continue;

                        var start = TimeZoneInfo.ConvertTime(sourceStart, PhilippineTime.Zone).DateTime;
                        var end = TimeZoneInfo.ConvertTime(sourceEnd, PhilippineTime.Zone).DateTime;
                        if (start < end && start < to && from < end)
                            requests.Add((id, new AttendanceRequestMatch(kind, "Jira", row.Key, start, end)));
                    }
                    cursor = page.NextPageToken;
                    if (cursor != null && !cursors.Add(cursor))
                        throw new JiraRequestException(JiraRequestFailure.Upstream);
                } while (cursor != null);
            }
            catch (JiraRequestException exception)
            {
                SourceUnavailable("Jira", exception);
                return;
            }

            foreach (var (employeeId, match) in requests)
                result[employeeId].Add(match);
        }

        void SourceUnavailable(string source, Exception cause)
        {
            var failure = new AttendanceRequestSourceUnavailableException(source, cause);
            if (!allowPartial)
                throw failure;

            logger.LogWarning("{Reason} Time logs will be saved with request matching pending.", failure.Message);
            pending = true;
        }
    }

    private sealed record ExternalMatches(IReadOnlyDictionary<int, List<AttendanceRequestMatch>> Rows, bool Pending);

    private static AttendanceRequestMatch? MapOvertime(ClaraFormOTRequest row)
    {
        var reference = row.employee_overtime_summary_request_reference?.Trim();
        var id = row.employee_overtime_summary_id;
        if (row.employee_overtime_summary_overtime_date_from is not { } date ||
            (string.IsNullOrEmpty(reference) && id == null))
            return null;

        var last = row.employee_overtime_summary_overtime_date_to ?? date;
        if (last < date || last == DateOnly.MaxValue)
            return null;

        DateTime? approvedStart = null;
        DateTime? approvedEnd = null;
        if (row.employee_overtime_summary_approved_start_time is { } start &&
            row.employee_overtime_summary_approved_end_time is { } end)
        {
            approvedStart = date.ToDateTime(start);
            approvedEnd = last.ToDateTime(end);
            if (date == last && end < start)
                approvedEnd = approvedEnd.Value.AddDays(1);
        }

        var filedStart = date.ToDateTime(TimeOnly.MinValue);
        var filedEnd = last.AddDays(1).ToDateTime(TimeOnly.MinValue);
        if (approvedEnd > filedEnd)
            filedEnd = approvedEnd.Value;

        return new AttendanceRequestMatch(AttendanceRequestKind.Overtime, "Clara Forms",
            string.IsNullOrEmpty(reference) ? id.GetValueOrDefault().ToString("D") : reference, filedStart, filedEnd,
            row.employee_overtime_summary_filed_hours, row.employee_overtime_summary_approved_hours,
            approvedStart, approvedEnd);
    }

    private static Dictionary<int, IReadOnlyList<AttendanceRequestMatch>> Merge(
        IReadOnlyList<AttendanceRequestEmployee> employees,
        IReadOnlyDictionary<int, IReadOnlyList<AttendanceRequestMatch>> local,
        IReadOnlyDictionary<int, List<AttendanceRequestMatch>> external) =>
        employees.ToDictionary(employee => employee.EmployeeId, employee =>
            (IReadOnlyList<AttendanceRequestMatch>)local[employee.EmployeeId]
                .Concat(external.GetValueOrDefault(employee.EmployeeId) ?? [])
                .OrderBy(row => row.Kind).ThenBy(row => row.Source, StringComparer.Ordinal)
                .ThenBy(row => row.Reference, StringComparer.Ordinal)
                .ThenByDescending(row => row.ApprovedHours).ThenBy(row => row.From).ThenBy(row => row.To)
                .DistinctBy(row => (row.Kind, row.Source, row.Reference)).ToArray());

    internal static IReadOnlyList<AttendanceRequestMatch> ForLog(EmployeeTimeLog log,
        IReadOnlyDictionary<int, IReadOnlyList<AttendanceRequestMatch>> matches)
    {
        if (!matches.TryGetValue(log.EmployeeId, out var rows))
            return [];

        var shift = AttendanceRequestHours.Shift(log);
        var punches = AttendanceRequestHours.Punches(log);
        var singlePunch = log.TimeIn.HasValue != log.TimeOut.HasValue ? log.TimeIn ?? log.TimeOut : null;
        return rows.Where(row =>
        {
            var interval = new AttendanceInterval(row.From, row.To);
            return shift?.Intersect(interval) != null || punches?.Intersect(interval) != null ||
                row.From <= singlePunch && singlePunch < row.To;
        }).ToArray();
    }

    internal static void SetMatches(EmployeeTimeLog log, IReadOnlyList<AttendanceRequestMatch> matches, bool pending)
    {
        log.AttendanceRequestData = JsonSerializer.Serialize(matches);
        log.AttendanceRequestsPending = pending;
    }

    private static string Normalize(string? number) => number?.Trim().ToUpperInvariant() ?? string.Empty;
}
