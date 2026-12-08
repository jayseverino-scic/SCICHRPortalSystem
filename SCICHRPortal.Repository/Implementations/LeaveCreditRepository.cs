using Microsoft.EntityFrameworkCore;
using System.Data;
using Npgsql;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Data.Entities.Metadatas;
using SCICHRPortal.Repository.Interfaces;
using SCICHRPortal.Utility.Extensions;

namespace SCICHRPortal.Repository.Implementations
{
    public class LeaveCreditRepository : Repository, ILeaveCreditRepository
    {
        public LeaveCreditRepository(ApplicationContext context, XscribeContext xscribeContext, TimekeepingContext timekeepingContext)
    : base(context, xscribeContext, timekeepingContext)
        {
        }

        public async Task ExecuteWriteAsync(Func<Task> operation)
        {
            await using var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                await operation();
                await transaction.CommitAsync();
            }
            catch (Exception exception) when (
                exception is PostgresException { SqlState: "40001" or "40P01" } ||
                exception is DbUpdateException { InnerException: PostgresException { SqlState: "40001" or "40P01" } })
            {
                Context.ChangeTracker.Clear();
                throw new LeaveCreditPersistenceConflictException(exception);
            }
        }
        public async Task<bool> DeleteAsync(int leaveCreditId)
        {
            var leaveCredit = await Context.LeaveCredits!
                        .SingleOrDefaultAsync(s => s.LeaveCreditId == leaveCreditId && !s.Deleted);
            if (leaveCredit == null)
                return false;

            leaveCredit.Deleted = true;
            await Context.SaveChangesAsync();
            return true;
        }

        public async Task<Tuple<IEnumerable<LeaveCredit>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword)
        {
            var leaveCredits = Context.LeaveCredits!.AsNoTracking()
              .Where(e => e.Deleted == false);

            if (!String.IsNullOrWhiteSpace(searchKeyword))
            {
                leaveCredits = leaveCredits
                    .Where(e =>
                        e.EmployeeName!.ToLower().Contains(searchKeyword.ToLower()));
            }

            var total = await leaveCredits.CountAsync();

            leaveCredits = leaveCredits
                .OrderByDescending(e => e.LeaveCreditId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize);

            return new Tuple<IEnumerable<LeaveCredit>, int>(await leaveCredits.ToListAsync(), total);
        }

        public async Task<IEnumerable<LeaveCredit>> GetAllAsync()
        {
            var leaveCredits = await Context.LeaveCredits!.AsNoTracking().Where(s => !s.Deleted)
              .ToListAsync();
            return leaveCredits;
        }

        public async Task<LeaveCredit> GetAsync(int id)
        {
            var leaveCredit = await Context.LeaveCredits!.AsNoTracking()
                    .SingleOrDefaultAsync(s => s.LeaveCreditId == id && !s.Deleted);
            return leaveCredit!;
        }

        public async Task InsertAsync(LeaveCredit leaveCredit)
        {
            Context.LeaveCredits!.Add(leaveCredit);
            await Context.SaveChangesAsync();
        }

        public async Task UpdateAsync(LeaveCredit leaveCredit)
        {
            var tracked = await Context.LeaveCredits!
                .SingleAsync(existing => existing.LeaveCreditId == leaveCredit.LeaveCreditId && !existing.Deleted);
            tracked.EmployeeNo = leaveCredit.EmployeeNo;
            tracked.EmployeeName = leaveCredit.EmployeeName;
            tracked.Position = leaveCredit.Position;
            tracked.Rank = leaveCredit.Rank;
            tracked.Status = leaveCredit.Status;
            tracked.DateHired = leaveCredit.DateHired;
            tracked.LengthOfService = leaveCredit.LengthOfService;
            tracked.AvailableYearlyVLBalance = leaveCredit.AvailableYearlyVLBalance;
            tracked.VLUsed = leaveCredit.VLUsed;
            tracked.VLBalance = leaveCredit.VLBalance;
            tracked.AvailableYearlyVLBalance = leaveCredit.AvailableYearlyVLBalance;
            tracked.SLUsed = leaveCredit.SLUsed;
            tracked.SLBalance = leaveCredit.SLBalance;
            tracked.AvailableYearlySLBalance = leaveCredit.AvailableYearlySLBalance;
            tracked.Remarks = leaveCredit.Remarks;
            tracked.UpdatedAt = leaveCredit.UpdatedAt;
            tracked.UpdatedBy = leaveCredit.UpdatedBy;
            tracked.UpdatedAt = leaveCredit.UpdatedAt;
            tracked.UpdatedBy = leaveCredit.UpdatedBy;

            await Context.SaveChangesAsync();
        }

    }
}

