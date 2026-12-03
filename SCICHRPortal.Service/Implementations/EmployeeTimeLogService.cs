using SCICHRPortal.Core.Interfaces;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Repository.Implementations;
using SCICHRPortal.Repository.Interfaces;
using SCICHRPortal.Service.Interfaces;

namespace SCICHRPortal.Service.Implementations
{
    public class EmployeeTimeLogService : IEmployeeTimeLogService
    {
        private IEmployeeTimeLogRepository EmployeeTimeLogRepository { get; }

        private IAttendanceRequestService AttendanceRequestService { get; }

        public EmployeeTimeLogService(IEmployeeTimeLogRepository employeeTimeLogRepository,
            IAttendanceRequestService attendanceRequestService)
        {
            EmployeeTimeLogRepository = employeeTimeLogRepository;
            AttendanceRequestService = attendanceRequestService;
        }

        public Task<EmployeeTimeLogEmployeeLookupPage> SearchEmployeesAsync(string term, int page) =>
            EmployeeTimeLogRepository.SearchEmployeesAsync(term, page);

        public Task<EmployeeTimeLogPage> GetPageAsync(EmployeeTimeLogPageQuery query, CancellationToken cancellationToken = default) =>
            EmployeeTimeLogRepository.GetPageAsync(query, cancellationToken);

        public async Task<bool> DeleteAsync(int id)
        {
            return await EmployeeTimeLogRepository.DeleteAsync(id);
        }

        public async Task<bool> UpdateAsync(EmployeeTimeLog employeeTimeLog, bool rematchRequests = false,
            CancellationToken cancellationToken = default)
        {
            if (rematchRequests)
                await AttendanceRequestService.MatchLogsAsync([employeeTimeLog], cancellationToken);

            return await EmployeeTimeLogRepository.UpdateAsync(employeeTimeLog, rematchRequests);
        }

        public async Task<Tuple<IEnumerable<EmployeeTimeLog>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword, DateTime? startDate, DateTime? endDate, string? deviceName)
        {
            return await EmployeeTimeLogRepository.FilterAsync(pageNumber, pageSize, searchKeyword, startDate,endDate, deviceName);
        }

        //public async Task<IEnumerable<EmployeeTimeLog>> GetDailyLogByDeptAsync(int departmentId, DateTime logDate)
        //{
        //    return await EmployeeTimeLogRepository.GetDailyLogByDeptAsync(departmentId, logDate);
        //}
        public async Task<IEnumerable<EmployeeTimeLog>> GetDailyLogByProjectAsync(int projectId, DateTime logDate)
        {
            return await EmployeeTimeLogRepository.GetDailyLogByProjectAsync(projectId, logDate);
        }
        public async Task<DuplicateMessage> HasDuplicateName(EmployeeTimeLog employeeTimeLog)
        {
            return await EmployeeTimeLogRepository.HasDuplicateName(employeeTimeLog);
        }

        public async Task InsertAsync(EmployeeTimeLog entity)
        {
            await AttendanceRequestService.MatchLogsAsync([entity], CancellationToken.None);
            await EmployeeTimeLogRepository.InsertAsync(entity);
        }

        public async Task<(int Imported, int Skipped)> ImportAsync(IReadOnlyList<EmployeeTimeLog> rows, string actor,
            ImportAudit? audit = null, CancellationToken cancellationToken = default)
        {
            await AttendanceRequestService.MatchLogsAsync(rows, cancellationToken);
            var now = DateTime.UtcNow;
            foreach (var row in rows)
            {
                row.CreatedAt = now;
                row.CreatedBy = actor;
                row.Comment = TimeLogChanges.Append(null, actor, [$"Imported time record ({row.SystemRemarks})"], now);
            }
            return await EmployeeTimeLogRepository.ImportAsync(rows,
                (saved, incoming) => CompleteImportedSession(saved, incoming, actor, now), audit);
        }

        private static bool CompleteImportedSession(EmployeeTimeLog saved, EmployeeTimeLog incoming,
            string actor, DateTime now)
        {
            if (!TimeLogChanges.IsProtected(saved) || saved.ShiftStart != incoming.ShiftStart ||
                saved.ShiftEnd != incoming.ShiftEnd || saved.TimeIn.HasValue == saved.TimeOut.HasValue ||
                AttendanceRequestHours.Punches(incoming) is null)
                return false;

            if (saved.TimeIn == null && saved.TimeOut == incoming.TimeOut)
            {
                saved.TimeIn = incoming.TimeIn;
                saved.ProjectTimeIn ??= incoming.ProjectTimeIn;
                saved.DeviceTimeIn ??= incoming.DeviceTimeIn;
            }
            else if (saved.TimeOut == null && saved.TimeIn == incoming.TimeIn)
            {
                saved.TimeOut = incoming.TimeOut;
                saved.DateOut = incoming.DateOut;
                saved.ProjectTimeOut ??= incoming.ProjectTimeOut;
                saved.DeviceTimeOut ??= incoming.DeviceTimeOut;
            }
            else
            {
                return false;
            }

            saved.AttendanceRequestData = incoming.AttendanceRequestData;
            saved.AttendanceRequestsPending = incoming.AttendanceRequestsPending;
            saved.Comment = TimeLogChanges.Append(saved.Comment, actor, ["Imported the missing punch"], now);
            if (saved.TimeLogId > 0)
            {
                saved.Version++;
                saved.UpdatedAt = now;
                saved.UpdatedBy = actor;
            }
            return true;
        }

        public async Task<EmployeeTimeLog> GetAsync(int id)
        {
            return await EmployeeTimeLogRepository.GetAsync(id);
        }

        public async Task<IEnumerable<EmployeeTimeLog>> GetAllAsync()
        {
            return await EmployeeTimeLogRepository.GetAllAsync();
        }
        public async Task<IEnumerable<EmployeeTimeLog>> FilterByProjectAndDateRange(DateTime? startDate, DateTime? endDate, string? projectName)
        {
            return await EmployeeTimeLogRepository.FilterByProjectAndDateRange(startDate, endDate, projectName);
        }
    }
}
