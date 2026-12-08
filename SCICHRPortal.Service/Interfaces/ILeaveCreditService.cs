using SCICHRPortal.Core.Interfaces;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Service.Interfaces
{
    public interface ILeaveCreditService :
        IScopedService,
         IRetriever<LeaveCredit, int>,
         IListRetriever<LeaveCredit>
    {
        Task<bool> DeleteAsync(int leaveCreditId);
        Task<Tuple<IEnumerable<LeaveCredit>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword);
        Task<LeaveCreditWriteResult> CreateAsync(LeaveCreditCreateRequest request);
        Task<LeaveCreditWriteResult> UpdateAsync(LeaveCreditUpdateRequest request);
    }
}
