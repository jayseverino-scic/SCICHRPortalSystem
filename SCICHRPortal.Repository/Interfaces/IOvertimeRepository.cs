using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Repository.Interfaces
{
    public interface IOvertimeRepository : IScopedService
    {
        Task<OvertimePage> GetPageAsync(OvertimePageQuery query, CancellationToken cancellationToken);
        Task<IReadOnlyList<ClaraFormOTRequest>> GetAttendanceRequestsAsync(string[] employeeNumbers,
            DateOnly from, DateOnly to, CancellationToken cancellationToken);
    }
}
