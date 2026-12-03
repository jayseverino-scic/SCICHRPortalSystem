using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Data;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Repository.Interfaces;
using SCICHRPortal.Utility.Extensions;

namespace SCICHRPortal.Repository.Implementations
{
    public partial class EmployeeTimeLogRepository : Repository, IEmployeeTimeLogRepository
    {
        public EmployeeTimeLogRepository(ApplicationContext context, XscribeContext xscribeContext, TimekeepingContext timekeepingContext)
    : base(context, xscribeContext, timekeepingContext)
        {
        }

        public async Task<EmployeeTimeLogEmployeeLookupPage> SearchEmployeesAsync(string term, int page)
        {
            const int pageSize = 20;
            var normalized = term.Trim().ToUpper();
            var rows = await Context.Employee!
                .AsNoTracking()
                .Where(e => !e.Deleted &&
                    ((e.EmployeeNo ?? "").ToUpper().Contains(normalized) ||
                     (e.FirstName ?? "").ToUpper().Contains(normalized) ||
                     (e.LastName ?? "").ToUpper().Contains(normalized) ||
                     ((e.FirstName ?? "") + " " + (e.LastName ?? "")).ToUpper().Contains(normalized) ||
                     ((e.LastName ?? "") + " " + (e.FirstName ?? "")).ToUpper().Contains(normalized)))
                .OrderBy(e => e.EmployeeId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize + 1)
                .Select(e => new EmployeeTimeLogEmployeeLookupItem
                {
                    EmployeeId = e.EmployeeId,
                    EmployeeNo = e.EmployeeNo,
                    FirstName = e.FirstName,
                    LastName = e.LastName
                })
                .ToListAsync();
            return new EmployeeTimeLogEmployeeLookupPage
            {
                Data = rows.Take(pageSize).ToList(),
                More = rows.Count > pageSize
            };
        }
        public async Task<bool> DeleteAsync(int id)
        {
            var item = await Context.EmployeeTimeLog!
                        .SingleOrDefaultAsync(s => s.TimeLogId == id && !s.Deleted);
            if (item == null)
                return false;

            item.Deleted = true;
            await Context.SaveChangesAsync();
            return true;
        }

        public async Task<Tuple<IEnumerable<EmployeeTimeLog>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword, DateTime? startDate, DateTime? endDate, string? deviceName)
        {
            var employeeTimeLogs = Context.EmployeeTimeLog!
                .Include(e => e.Employee)
                .Where(e => e.Deleted == false);

            if (startDate.HasValue && endDate.HasValue)
                employeeTimeLogs = employeeTimeLogs.Where(e => e.DateIn >= startDate && e.DateIn <= endDate).AsNoTracking();

            var total = employeeTimeLogs.Count();

            employeeTimeLogs = employeeTimeLogs
                .OrderByDescending(e => e.TimeLogId)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize);

            return new Tuple<IEnumerable<EmployeeTimeLog>, int>(await employeeTimeLogs.ToListAsync(), total);
        }
        //public async Task<IEnumerable<EmployeeTimeLog>> GetDailyLogByDeptAsync(int departmentId, DateTime logDate)
        //{
        //    IEnumerable<EmployeeTimeLog> employeeTimeLogs;
        //    if (departmentId != 0)
        //    {
        //        employeeTimeLogs = await Context.EmployeeTimeLog!
        //        .Include(t => t.Employee)
        //            .ThenInclude(e => e!.Department)
        //        .Where(e => e.Deleted == false && e.Employee!.Department_Id == departmentId && e.DateIn == logDate).AsNoTracking()
        //        .ToListAsync();
        //    }
        //    else
        //    {
        //        employeeTimeLogs = await Context.EmployeeTimeLog!
        //          .Include(t => t.Employee)
        //          .Where(e => e.Deleted == false && e.DateIn == logDate).AsNoTracking().ToListAsync();
        //    }
        //    return employeeTimeLogs;
        //}
        public async Task<IEnumerable<EmployeeTimeLog>> GetAllAsync()
        {
            var employeeTimeLogs = await Context.EmployeeTimeLog!.Where(s => !s.Deleted)
              .ToListAsync();
            return employeeTimeLogs;
        }

        public async Task<EmployeeTimeLog> GetAsync(int id)
        {
            var item = await Context.EmployeeTimeLog!
                    .AsNoTracking().Include(s => s.Attachment)
                    .SingleOrDefaultAsync(s => s.TimeLogId == id && !s.Deleted);
            return item!;
        }

        public async Task<DuplicateMessage> HasDuplicateName(EmployeeTimeLog employeeTimeLog)
        {
            var dateIn = employeeTimeLog.DateIn?.Date;
            var dateOut = employeeTimeLog.DateOut?.Date;
            var duplicated = await Context.EmployeeTimeLog!.AnyAsync(t =>
                !t.Deleted && t.TimeLogId != employeeTimeLog.TimeLogId &&
                t.EmployeeId == employeeTimeLog.EmployeeId &&
                t.DateIn.HasValue && t.DateIn.Value.Date == dateIn &&
                t.DateOut.HasValue && t.DateOut.Value.Date == dateOut &&
                t.TimeIn == employeeTimeLog.TimeIn && t.TimeOut == employeeTimeLog.TimeOut);

            return new DuplicateMessage
            {
                IsDuplicated = duplicated,
                Message = duplicated ? "A time log with the same employee, dates, and times already exists." : null
            };
        }

        public async Task InsertAsync(EmployeeTimeLog entity)
        {
            await using var transaction = await Context.Database.BeginTransactionAsync();
            await LockAttendanceDatesAsync([entity]);
            await Context.EmployeeTimeLog!.AddAsync(entity);
            await Context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        public async Task<(int Imported, int Skipped)> ImportAsync(IReadOnlyList<EmployeeTimeLog> rows,
            Func<EmployeeTimeLog, EmployeeTimeLog, bool> completePartial, ImportAudit? audit = null)
        {
            if (rows.Count == 0) return (0, 0);

            var employeeIds = rows.Select(row => row.EmployeeId).Distinct().ToArray();
            var firstDate = rows.Min(row => row.DateIn)?.Date;
            var firstShiftDate = rows.Min(row => row.ShiftStart)?.Date;
            if (firstShiftDate < firstDate) firstDate = firstShiftDate;
            var endExclusive = rows.Max(row => row.DateOut)?.Date.AddDays(1);

            const int maxAttempts = 3;
            for (var attempt = 1; ; attempt++)
            {
                var pending = new List<EmployeeTimeLog>();
                try
                {
                    await using var transaction = await Context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                    await LockAttendanceDatesAsync(rows);
                    var existing = await Context.EmployeeTimeLog
                        .Where(row => !row.Deleted && employeeIds.Contains(row.EmployeeId)
                            && row.DateIn >= firstDate && row.DateIn < endExclusive)
                        .OrderBy(row => row.TimeLogId)
                        .ToListAsync();
                    var completed = 0;
                    var byEmployee = existing.ToLookup(row => row.EmployeeId);
                    foreach (var group in rows.GroupBy(row => row.EmployeeId))
                    {
                        var known = byEmployee[group.Key].ToList();
                        foreach (var row in group)
                        {
                            var saved = known.FirstOrDefault(record => MatchesImportedSession(record, row));
                            if (saved != null)
                            {
                                if (completePartial(saved, row) && saved.TimeLogId > 0)
                                    completed++;
                                continue;
                            }
                            pending.Add(row);
                            known.Add(row);
                        }
                    }

                    if (pending.Count == 0 && completed == 0) return (0, rows.Count);

                    Context.EmployeeTimeLog.AddRange(pending);
                    if (audit is null) await Context.SaveChangesAsync();
                    else await Context.SaveChangesAsync(audit);
                    await transaction.CommitAsync();
                    var imported = pending.Count + completed;
                    return (imported, rows.Count - imported);
                }
                catch (Exception exception)
                {
                    // Discard entries from the failed transaction, including generated audit rows.
                    Context.ChangeTracker.Clear();
                    foreach (var row in pending) row.TimeLogId = 0;
                    if (attempt >= maxAttempts || exception.GetBaseException() is not PostgresException
                        { SqlState: PostgresErrorCodes.SerializationFailure })
                        throw;
                }
            }
        }

        private static bool MatchesImportedSession(EmployeeTimeLog saved, EmployeeTimeLog incoming)
        {
            if (saved.DateIn?.Date == incoming.DateIn?.Date && saved.DateOut?.Date == incoming.DateOut?.Date
                && saved.TimeIn == incoming.TimeIn && saved.TimeOut == incoming.TimeOut)
                return true;

            // Earlier imports could choose different punches for this same shift.
            return saved.SystemRemarks is "Biometrics" or "File"
                && ((saved.ShiftStart.HasValue && saved.ShiftEnd.HasValue
                        && saved.ShiftStart == incoming.ShiftStart && saved.ShiftEnd == incoming.ShiftEnd)
                    || (saved.TimeIn < incoming.TimeOut && incoming.TimeIn < saved.TimeOut));
        }

        public async Task<bool> UpdateAsync(EmployeeTimeLog employeeTimeLog, bool replaceRequestMatches = false)
        {
            await using var transaction = await Context.Database.BeginTransactionAsync();
            var original = await Context.EmployeeTimeLog.AsNoTracking()
                .Where(row => row.TimeLogId == employeeTimeLog.TimeLogId && !row.Deleted)
                .Select(row => new EmployeeTimeLog { EmployeeId = row.EmployeeId, DateIn = row.DateIn })
                .SingleOrDefaultAsync();
            if (original is null)
                return false;

            await LockAttendanceDatesAsync([original, employeeTimeLog]);
            var record = await Context.EmployeeTimeLog.SingleOrDefaultAsync(row =>
                row.TimeLogId == employeeTimeLog.TimeLogId && !row.Deleted);
            if (record is null)
                return false;
            if (record.Version != employeeTimeLog.Version - 1)
                throw new DbUpdateConcurrencyException("The time log changed before the update.");

            if (!replaceRequestMatches)
            {
                employeeTimeLog.AttendanceRequestData = record.AttendanceRequestData;
                employeeTimeLog.AttendanceRequestsPending = record.AttendanceRequestsPending;
            }
            Context.Entry(record).CurrentValues.SetValues(employeeTimeLog);
            Context.Entry(record).Property(e => e.Version).OriginalValue = employeeTimeLog.Version - 1;
            if (employeeTimeLog.Attachment is { TimeLogAttachmentId: 0 } attachment)
                Context.TimeLogAttachment.Add(attachment);
            // The record, its comment, attachment and existing audit trail commit together.
            await Context.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }
        private async Task LockAttendanceDatesAsync(IReadOnlyList<EmployeeTimeLog> logs)
        {
            var employeeIds = logs.Select(log => log.EmployeeId).Distinct().ToArray();
            var projects = await Context.Employee.AsNoTracking()
                .Where(row => employeeIds.Contains(row.EmployeeId) && !row.Deleted && row.ProjectId.HasValue)
                .ToDictionaryAsync(row => row.EmployeeId, row => row.ProjectId.GetValueOrDefault());

            var dates = logs.Where(log => log.DateIn.HasValue && projects.ContainsKey(log.EmployeeId))
                .Select(log => (ProjectId: projects[log.EmployeeId], Date: DateOnly.FromDateTime(log.DateIn.GetValueOrDefault())))
                .Distinct().OrderBy(key => key.ProjectId).ThenBy(key => key.Date).ToArray();
            foreach (var projectId in dates.Select(key => key.ProjectId).Distinct())
                await Context.LockAttendanceProjectAsync(projectId);

            foreach (var (projectId, date) in dates)
                await Context.LockAttendanceDateAsync(projectId, date);
        }

        public async Task<IEnumerable<EmployeeTimeLog>> FilterByProjectAndDateRange(DateTime? startDate, DateTime? endDate, string? projectName)
        {
            var query = Context.EmployeeTimeLog!
                .AsNoTracking()
                .Include(e => e.Employee)
                .Where(e => !e.Deleted);

            if (startDate.HasValue)
            {
                var start = startDate.Value.Date;
                query = query.Where(e => e.DateIn >= start);
            }
            if (endDate.HasValue)
            {
                var end = endDate.Value.Date;
                // An exclusive next-day boundary includes the entire end date.
                if (end < DateTime.MaxValue.Date)
                {
                    var endExclusive = end.AddDays(1);
                    query = query.Where(e => e.DateIn < endExclusive);
                }
                else
                {
                    query = query.Where(e => e.DateIn <= DateTime.MaxValue);
                }
            }
            if (!string.IsNullOrWhiteSpace(projectName))
            {
                var project = projectName.ToUpper();
                query = query.Where(e => e.ProjectTimeIn != null && e.ProjectTimeIn.ToUpper() == project);
            }
            return await query.ToListAsync();
        }
        public async Task<IEnumerable<EmployeeTimeLog>> GetDailyLogByProjectAsync(int projectId, DateTime logDate)
        {
            IEnumerable<EmployeeTimeLog> employeeTimeLogs;
            if (projectId != 0)
            {
                employeeTimeLogs = await Context.EmployeeTimeLog!
                .Include(t => t.Employee)
                    .ThenInclude(e => e!.Department)
                .Where(e => e.Deleted == false && e.Employee!.ProjectId == projectId && e.DateIn == logDate).AsNoTracking()
                .ToListAsync();
            }
            else
            {
                employeeTimeLogs = await Context.EmployeeTimeLog!
                  .Include(t => t.Employee)
                  .Where(e => e.Deleted == false && e.DateIn == logDate).AsNoTracking().ToListAsync();
            }
            return employeeTimeLogs;
        }
    }
}
