using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.Text;

namespace SCICHRPortal.Data.Entities
{
    public class LeaveCredits : BaseEntity
    {
        public int LeaveCreditsId { get; set; }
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
}
