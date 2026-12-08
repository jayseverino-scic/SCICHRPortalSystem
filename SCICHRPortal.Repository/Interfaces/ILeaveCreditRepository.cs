using SCICHRPortal.Core.Interfaces;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Data.Entities.Metadatas;
using SCICHRPortal.Utility.Interface;

namespace SCICHRPortal.Repository.Interfaces
{
    public interface ILeaveCreditRepository : IRepository,
        IScopedService,
         IRetriever<LeaveCredit, int>,
         IListRetriever<LeaveCredit>
    {
        Task<bool> DeleteAsync(int leaveCreditId);
        Task<Tuple<IEnumerable<LeaveCredit>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword);
        Task InsertAsync(LeaveCredit leaveCredi);
        Task UpdateAsync(LeaveCredit leaveCredit);
        Task ExecuteWriteAsync(Func<Task> operation);
    }
}
