using SCICHRPortal.Core.Interfaces;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Data.Entities.Metadatas;
using SCICHRPortal.Repository.Interfaces;
using SCICHRPortal.Service.Interfaces;
using SCICHRPortal.Data.Enums;
using SCICHRPortal.Utility.Securities;
using SCICHRPortal.Data.Entities;

namespace SCICHRPortal.Service.Implementations
{
    public class LeaveCreditService : ILeaveCreditService
    {
        private ILeaveCreditRepository LeaveCreditRepository { get; }
        private IProjectRepository ProjectRepository { get; }
        private ProjectDataScope ProjectScope { get; }

        public LeaveCreditService(ILeaveCreditRepository leaveCreditRepository, IProjectRepository projectRepository,
            ProjectDataScope? projectScope = null)
        {
            LeaveCreditRepository = leaveCreditRepository;
            ProjectRepository = projectRepository;
            ProjectScope = projectScope ?? new();
        }

        public Task<LeaveCreditWriteResult> CreateAsync(LeaveCreditCreateRequest request) =>
            ExecuteAsync(() => CreateCoreAsync(request));

        private async Task<LeaveCreditWriteResult> CreateCoreAsync(LeaveCreditCreateRequest request)
        {
            var error = ValidateCommon(request.EmployeeName);
            if (error != null) return new(LeaveCreditWriteStatus.Invalid, error);


            if (error != null) return new(LeaveCreditWriteStatus.Invalid, error);

            var existing = await LeaveCreditRepository.GetAllAsync();
            if (IsDuplicate(existing, request.EmployeeName!))
                return new(LeaveCreditWriteStatus.Conflict, "Leave credit already exists for this employee.");

            var now = DateTime.UtcNow;
            var leaveCredit = new LeaveCredit
            {
                EmployeeName = NormalizeWhitespace(request.EmployeeName!),
                CreatedAt = now,
                CreatedBy = "manuel"
            };
            await LeaveCreditRepository.InsertAsync(leaveCredit);
            return new(LeaveCreditWriteStatus.Success);
        }

        public Task<LeaveCreditWriteResult> UpdateAsync(LeaveCreditUpdateRequest request) =>
            ExecuteAsync(() => UpdateCoreAsync(request));

        private async Task<LeaveCreditWriteResult> UpdateCoreAsync(LeaveCreditUpdateRequest request)
        {
            if (request.LeaveCreditId <= 0)
                return new(LeaveCreditWriteStatus.Invalid, "Leave credit ID is required.");
            var existing = await LeaveCreditRepository.GetAsync(request.LeaveCreditId);
            if (existing == null)
                return new(LeaveCreditWriteStatus.NotFound, "Leave credit was not found.");


            var error = ValidateCommon(request.EmployeeName);
            if (error != null) return new(LeaveCreditWriteStatus.Invalid, error);


            var all = await LeaveCreditRepository.GetAllAsync();
            if (IsDuplicate(all.Where(l => l.LeaveCreditId != request.LeaveCreditId), request.EmployeeName!))
                return new(LeaveCreditWriteStatus.Conflict, "Leave credit already exists for this employee.");

            existing.EmployeeNo = request.EmployeeNo;
            existing.EmployeeName = NormalizeWhitespace(request.EmployeeName!);
            existing.Position = request.Position;
            existing.Rank = request.Rank;
            existing.Status = request.Status;
            existing.DateHired = request.DateHired;
            existing.LengthOfService = request.LengthOfService;
            existing.AvailableYearlyVLBalance = request.AvailableYearlyVLBalance;
            existing.VLUsed = request.VLUsed;
            existing.VLBalance = request.VLBalance;
            existing.AvailableYearlySLBalance = request.AvailableYearlySLBalance;
            existing.SLUsed = request.SLUsed;
            existing.SLBalance = request.SLBalance;
            existing.Remarks = request.Remarks;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = "manuel";
            await LeaveCreditRepository.UpdateAsync(existing);
            return new(LeaveCreditWriteStatus.Success);
        }

        private static string? ValidateCommon(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Leave credit name is required.";
            if (NormalizeWhitespace(name).Length > 256) return "Leave credit name is too long.";
            return null;
        }

        private async Task<bool> ProjectsAreActive(IEnumerable<int> selectedIds)
        {
            var ids = selectedIds.ToArray();
            if (ids.Length == 0) return true;
            var activeIds = (await ProjectRepository.GetAllAsync())
                .Where(project => !project.Deleted)
                .Select(project => project.Id).ToHashSet();
            return ids.All(id => id > 0 && activeIds.Contains(id));
        }

        private static bool IsDuplicate(IEnumerable<LeaveCredit> existing, string name)
        {
            var keyName = NormalizeWhitespace(name).ToUpperInvariant();
            return existing.Any(h => !h.Deleted &&
                NormalizeWhitespace(h.EmployeeName ?? "").ToUpperInvariant() == keyName);
        }

        private static string NormalizeWhitespace(string name) =>
            string.Join(" ", name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        private bool MayTargetProjects(bool? allProjects, int[] projectIds) =>
            !ProjectScope.Access.IsRestricted || ProjectScope.Access.ProjectId is > 0 &&
                allProjects == false && projectIds.Length > 0 && projectIds.All(id => id == ProjectScope.Access.ProjectId);


        private async Task<LeaveCreditWriteResult> ExecuteAsync(Func<Task<LeaveCreditWriteResult>> operation)
        {
            LeaveCreditWriteResult? result = null;
            try
            {
                await LeaveCreditRepository.ExecuteWriteAsync(async () => result = await operation());
                return result!;
            }
            catch (LeaveCreditPersistenceConflictException)
            {
                return new(LeaveCreditWriteStatus.Conflict, "The leave credit changed while saving. Reload and try again.");
            }
        }

        public async Task<IEnumerable<LeaveCredit>> GetAllAsync()
        {
            return await LeaveCreditRepository.GetAllAsync();
        }

        public async Task<LeaveCredit> GetAsync(int id)
        {
            return await LeaveCreditRepository.GetAsync(id);
        }

        public async Task<bool> DeleteAsync(int leaveCreditId)
        {
            var result = await ExecuteAsync(async () =>
            {
                return await LeaveCreditRepository.DeleteAsync(leaveCreditId)
                    ? new(LeaveCreditWriteStatus.Success) : new(LeaveCreditWriteStatus.NotFound);
            });
            return result.Status == LeaveCreditWriteStatus.Success;
        }

        public async Task<Tuple<IEnumerable<LeaveCredit>, int>> FilterAsync(int pageNumber, int pageSize, string searchKeyword)
        {
            return await LeaveCreditRepository.FilterAsync(pageNumber, pageSize, searchKeyword);
        }

    }
}
