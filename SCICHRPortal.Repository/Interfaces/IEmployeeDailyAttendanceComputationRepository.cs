using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Repository.Interfaces;

public interface IEmployeeDailyAttendanceComputationRepository : IScopedService
{
    Task<EmployeeDailyAttendanceComputationPage> GetPageAsync(DateOnly attendanceDate, int projectId, int draw,
        int start, int length, CancellationToken cancellationToken);
    Task<DailyAttendanceComputationSource> GetComputeSourceAsync(int projectId, DateOnly attendanceDate,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<EmployeeDailyAttendanceComputation>> GetForCutOffAsync(int projectId,
        DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken = default);

    Task<bool> SaveApprovalEditsAsync(DateOnly attendanceDate, IReadOnlyList<AttendanceApprovalEdit> edits,
        ImportAudit audit, Func<IReadOnlyDictionary<int, EmployeeDailyAttendanceComputation>, IReadOnlyList<EmployeeAttendance>, IReadOnlyList<AttendanceApprovalEdit>,
            DailyAttendanceApprovalBatch?> compute, CancellationToken cancellationToken);


    Task<DailyAttendanceReimportResult?> WithRefreshLockAsync(int projectId,
        Func<Task<DailyAttendanceReimportResult?>> refresh, CancellationToken cancellationToken);

    Task<bool> RecordImportPhaseAsync(int projectId, DateOnly attendanceDate, bool overnight, ImportAudit audit,
        CancellationToken cancellationToken);

    Task<DailyAttendanceReimportResult?> SaveAsync(int projectId, DateOnly attendanceDate, DateOnly firstDate,
        DateOnly lastDate, ImportAudit audit, Func<IReadOnlyDictionary<DateOnly, DailyAttendanceComputationSource>,
            IReadOnlyDictionary<DateOnly, DailyAttendanceComputationBatch>> compute, CancellationToken cancellationToken);
}
