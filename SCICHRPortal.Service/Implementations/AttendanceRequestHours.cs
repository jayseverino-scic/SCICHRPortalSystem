using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;

namespace SCICHRPortal.Service.Implementations;

public readonly record struct AttendanceInterval(DateTime Start, DateTime End)
{
    public TimeSpan Duration => End - Start;

    public AttendanceInterval? Intersect(AttendanceInterval other)
    {
        var start = Start > other.Start ? Start : other.Start;
        var end = End < other.End ? End : other.End;
        return start < end ? new AttendanceInterval(start, end) : null;
    }
}

public sealed record AttendanceCoverage(double RegularHours, double OBHours, double LeaveHours,
    double UncoveredHours, double? LateMinutes, double? UndertimeMinutes);

public static class AttendanceRequestHours
{
    public static AttendanceCoverage Calculate(AttendanceInterval shift, IEnumerable<AttendanceInterval> punches,
        IEnumerable<AttendanceInterval> leave, IEnumerable<AttendanceInterval> officialBusiness,
        DateTime? timeIn, DateTime? timeOut, int graceMinutes)
    {
        var worked = Union(Clip(punches, shift));
        var ob = Union(Subtract(Clip(officialBusiness, shift), worked));
        var leaveCredit = Union(Subtract(Clip(leave, shift), Union(worked.Concat(ob))));
        var coverage = Union(worked.Concat(ob).Concat(leaveCredit));
        var late = timeIn is { } start
            ? UncoveredMinutes(new AttendanceInterval(shift.Start, start), shift, coverage) : (double?)null;
        var undertime = timeOut is { } end
            ? UncoveredMinutes(new AttendanceInterval(end, shift.End), shift, coverage) : (double?)null;

        return new AttendanceCoverage(Hours(worked) + Hours(ob), Hours(ob), Hours(leaveCredit),
            Hours(Subtract([shift], coverage)), late <= graceMinutes ? 0 : late, undertime);
    }

    public static IReadOnlyDictionary<int, double> AllocateOvertime(IEnumerable<EmployeeTimeLog> logs,
        IReadOnlyDictionary<int, IReadOnlyList<AttendanceRequestMatch>> requests)
    {
        var hours = new Dictionary<int, double>();
        foreach (var employee in logs.GroupBy(log => log.EmployeeId))
        {
            if (!requests.TryGetValue(employee.Key, out var matches))
                continue;

            var eligible = employee.SelectMany(log => OutsideShift(log)
                .Select(period => (log.TimeLogId, Period: period))).ToArray();
            var credited = new List<AttendanceInterval>();
            foreach (var request in matches.Where(row => row.Kind == AttendanceRequestKind.Overtime &&
                         row.ApprovedHours > 0 && row.ApprovedFrom < row.ApprovedTo)
                         .OrderBy(row => row.ApprovedTo).ThenBy(row => row.ApprovedFrom)
                         .ThenBy(row => row.Reference, StringComparer.Ordinal))
            {
                var window = new AttendanceInterval(request.ApprovedFrom!.Value, request.ApprovedTo!.Value);
                var approved = Math.Min((decimal)window.Duration.Ticks / TimeSpan.TicksPerHour, request.ApprovedHours!.Value);
                var remaining = (long)(approved * TimeSpan.TicksPerHour);
                var periods = eligible.Select(item => (item.TimeLogId, item.Period, Window: item.Period.Intersect(window)))
                    .Where(item => item.Window.HasValue)
                    .OrderBy(item => item.Window.GetValueOrDefault().Start)
                    .ThenBy(item => item.Period.Start).ThenBy(item => item.TimeLogId);
                foreach (var (id, _, work) in periods)
                {
                    if (remaining <= 0)
                        break;

                    foreach (var interval in Subtract([work.GetValueOrDefault()], Union(credited)))
                    {
                        var ticks = Math.Min(remaining, interval.Duration.Ticks);
                        credited.Add(new AttendanceInterval(interval.Start, interval.Start.AddTicks(ticks)));
                        hours[id] = hours.GetValueOrDefault(id) + TimeSpan.FromTicks(ticks).TotalHours;
                        remaining -= ticks;
                        if (remaining <= 0)
                            break;
                    }
                }
            }
        }

        return hours;
    }

    public static AttendanceInterval? Punches(EmployeeTimeLog log) =>
        log.TimeIn is { } start && log.TimeOut is { } end && start < end ? new(start, end) : null;

    public static AttendanceInterval? Shift(EmployeeTimeLog log) =>
        !log.IsNoShift && log.ShiftStart is { } start && log.ShiftEnd is { } end && start < end ? new(start, end) : null;

    internal static AttendanceInterval? MatchWindow(EmployeeTimeLog log)
    {
        var points = new[] { log.ShiftStart, log.ShiftEnd, log.TimeIn, log.TimeOut }.OfType<DateTime>().ToArray();
        if (points.Length == 0)
            return null;
        var start = points.Min();
        var end = points.Max();
        if (log.TimeIn.HasValue != log.TimeOut.HasValue && (log.TimeIn ?? log.TimeOut) == end && end < DateTime.MaxValue)
        {
            // Include a single observed punch at the upper edge of the broad source lookup.
            end = end < DateTime.MaxValue.AddSeconds(-1) ? end.AddSeconds(1) : DateTime.MaxValue;
        }

        return start < end ? new(start, end) : null;
    }

    internal static double WorkedHours(AttendanceInterval shift, IEnumerable<AttendanceInterval> punches) =>
        Hours(Union(Clip(punches, shift)));

    private static IEnumerable<AttendanceInterval> OutsideShift(EmployeeTimeLog log)
    {
        if (Punches(log) is not { } punches)
            return [];
        return Shift(log) is { } shift ? Subtract([punches], [shift]) : [punches];
    }

    private static double UncoveredMinutes(AttendanceInterval interval, AttendanceInterval shift,
        IReadOnlyList<AttendanceInterval> coverage) =>
        interval.Intersect(shift) is { } bounded ? Hours(Subtract([bounded], coverage)) * 60 : 0;

    private static double Hours(IEnumerable<AttendanceInterval> intervals) =>
        intervals.Sum(interval => interval.Duration.TotalHours);

    private static IEnumerable<AttendanceInterval> Clip(IEnumerable<AttendanceInterval> intervals, AttendanceInterval window) =>
        intervals.Select(interval => interval.Intersect(window)).OfType<AttendanceInterval>();

    internal static List<AttendanceInterval> Union(IEnumerable<AttendanceInterval> intervals)
    {
        var result = new List<AttendanceInterval>();
        foreach (var interval in intervals.OrderBy(row => row.Start).ThenBy(row => row.End))
        {
            if (result.Count == 0 || interval.Start > result[^1].End)
                result.Add(interval);
            else if (interval.End > result[^1].End)
                result[^1] = new AttendanceInterval(result[^1].Start, interval.End);
        }

        return result;
    }

    internal static IEnumerable<AttendanceInterval> Subtract(IEnumerable<AttendanceInterval> intervals,
        IReadOnlyList<AttendanceInterval> excluded)
    {
        foreach (var interval in intervals)
        {
            var cursor = interval.Start;
            foreach (var skip in excluded)
            {
                if (skip.End <= cursor)
                    continue;
                if (skip.Start >= interval.End)
                    break;
                if (skip.Start > cursor)
                    yield return new AttendanceInterval(cursor, skip.Start);
                cursor = skip.End;
            }

            if (cursor < interval.End)
                yield return new AttendanceInterval(cursor, interval.End);
        }
    }
}
