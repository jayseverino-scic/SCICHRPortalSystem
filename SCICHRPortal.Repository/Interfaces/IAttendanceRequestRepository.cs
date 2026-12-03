using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Repository.Interfaces;

public interface IAttendanceRequestRepository : IScopedService
{
    Task<bool> IsProjectVisibleAsync(int projectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRequestEmployee>> GetEmployeesAsync(int? projectId, int[]? employeeIds,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetAmbiguousEmployeeNumbersAsync(string[] numbers, CancellationToken cancellationToken);
    Task<AttendanceRequestPeriod?> GetActualLogBoundsAsync(int projectId, DateOnly first, DateOnly last,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRequestOvertimeWindow>> GetSavedOvertimeWindowsAsync(int projectId,
        DateOnly first, DateOnly last, CancellationToken cancellationToken);
    Task<IReadOnlyList<AttendanceRequestLogWindow>> GetOvertimeLogWindowsAsync(int projectId, int[] employeeIds,
        DateTime from, DateTime to, CancellationToken cancellationToken);
    Task<ILookup<int, AttendanceRequestMatch>> GetPortalRequestsAsync(int[] employeeIds, DateTime from, DateTime to,
        CancellationToken cancellationToken);
}

public sealed record AttendanceRequestPeriod(DateTime From, DateTime To);
public sealed record AttendanceRequestOvertimeWindow(int EmployeeId, DateTime From, DateTime To);
public sealed record AttendanceRequestLogWindow(int EmployeeId, DateOnly AttendanceDate, DateTime From, DateTime To);
