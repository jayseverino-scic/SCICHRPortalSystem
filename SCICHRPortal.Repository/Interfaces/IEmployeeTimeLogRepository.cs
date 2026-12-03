using SCICHRPortal.Core.Interfaces;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Repository.Interfaces
{
    public interface IEmployeeTimeLogRepository : IRepository,
        IScopedService,
         IInserter<EmployeeTimeLog>,
         IRetriever<EmployeeTimeLog, int>,
         IListRetriever<EmployeeTimeLog>
    {
        Task<EmployeeTimeLogEmployeeLookupPage> SearchEmployeesAsync(string term, int page);
        Task<EmployeeTimeLogPage> GetPageAsync(EmployeeTimeLogPageQuery query, CancellationToken cancellationToken = default);
        Task<bool> DeleteAsync(int id);
        Task<bool> UpdateAsync(EmployeeTimeLog employeeTimeLog, bool replaceRequestMatches = false);
        
        Task<Tuple<IEnumerable<EmployeeTimeLog>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword, DateTime? startDate, DateTime? endDate, string? deviceName);
        Task<DuplicateMessage> HasDuplicateName(EmployeeTimeLog employeeTimeLog);
        Task<(int Imported, int Skipped)> ImportAsync(IReadOnlyList<EmployeeTimeLog> rows,
            Func<EmployeeTimeLog, EmployeeTimeLog, bool> completePartial, ImportAudit? audit = null);
        //Task<IEnumerable<EmployeeTimeLog>> GetDailyLogByDeptAsync(int departmentId, DateTime logDate);
        Task<IEnumerable<EmployeeTimeLog>> GetDailyLogByProjectAsync(int departmentId, DateTime logDate);
        Task<IEnumerable<EmployeeTimeLog>> FilterByProjectAndDateRange(DateTime? startDate, DateTime? endDate, string? projectName);
    }
}
