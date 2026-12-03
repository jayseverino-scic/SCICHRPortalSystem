using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Service.Interfaces;

public interface IAttendanceRequestService : IScopedService
{
    Task MatchLogsAsync(IReadOnlyList<EmployeeTimeLog> logs, CancellationToken cancellationToken);
    Task<AttendanceRequestRefresh?> GetRefreshAsync(int projectId, DateOnly date, CancellationToken cancellationToken);
}

public sealed record AttendanceRequestRefresh(IReadOnlyDictionary<int, IReadOnlyList<AttendanceRequestMatch>> Requests,
    DateOnly FirstDate, DateOnly LastDate);

public sealed class AttendanceRequestSourceUnavailableException(string source, Exception innerException)
    : Exception($"Attendance requests from {source} could not be verified.", innerException);
