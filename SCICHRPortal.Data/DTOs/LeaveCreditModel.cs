namespace SCICHRPortal.Data.DTOs;

public sealed class LeaveCreditCreateRequest
{
    public string? EmployeeNo { get; set; }
    public string? EmployeeName { get; set; } 
    public string? Position { get; set; }
    public string? Rank { get; set; }
    public string? Status { get; set; }
    public DateOnly? DateHired { get; set; }
    public double? LengthOfService { get; set; }
    public double? AvailableYearlyVLBalance { get; set; }
    public double? VLUsed { get; set; }
    public double? VLBalance { get; set; }
    public double? AvailableYearlySLBalance { get; set; }
    public double? SLUsed { get; set; }
    public double? SLBalance { get; set; }
    public string? Remarks { get; set; }
}

public sealed class LeaveCreditUpdateRequest
{
    public int LeaveCreditId { get; set; }
    public string? EmployeeNo { get; set; }
    public string? EmployeeName { get; set; }
    public string? Position { get; set; }
    public string? Rank { get; set; }
    public string? Status { get; set; }
    public DateOnly? DateHired { get; set; }
    public double? LengthOfService { get; set; }
    public double? AvailableYearlyVLBalance { get; set; }
    public double? VLUsed { get; set; }
    public double? VLBalance { get; set; }
    public double? AvailableYearlySLBalance { get; set; }
    public double? SLUsed { get; set; }
    public double? SLBalance { get; set; }
    public string? Remarks { get; set; }
}

public enum LeaveCreditWriteStatus { Success, Invalid, Conflict, NotFound, Forbidden }

public sealed record LeaveCreditWriteResult(LeaveCreditWriteStatus Status, string? Message = null);

public sealed class LeaveCreditPersistenceConflictException(Exception innerException)
    : Exception("A concurrent leave credit persistence conflict occurred.", innerException);
