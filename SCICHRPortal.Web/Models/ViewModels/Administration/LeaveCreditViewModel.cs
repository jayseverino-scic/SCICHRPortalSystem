using System.ComponentModel.DataAnnotations;
namespace SCICHRPortal.Web.Models.ViewModels.Administration
{
    public class LeaveCreditViewModel
    {
        [MaxLength(50)]
        [Required(ErrorMessage = "Employee No is required.")]
        public string? EmployeeNo { get; set; }
        [MaxLength(256)]
        [Required(ErrorMessage = "Employee Name is required.")]
        public string? EmployeeName { get; set; }
        public string? Position { get; set; }
        public string? Rank { get; set; }
        public string? Status { get; set; }
        [Required(ErrorMessage = "Date Hired is required.")]
        public DateOnly? DateHired { get; set; }
        [Required(ErrorMessage = "Length of Service is required.")]
        public double? LengthOfService { get; set; }
        [Required(ErrorMessage = "Available Yearly VL Balance is required.")]
        public double? AvailableYearlyVLBalance { get; set; }
        [Required(ErrorMessage = "VL Used is required.")]
        public double? VLUsed { get; set; }
        [Required(ErrorMessage = "VL Balance is required.")]
        public double? VLBalance { get; set; }
        [Required(ErrorMessage = "Available Yearly SL Balance is required.")]
        public double? AvailableYearlySLBalance { get; set; }
        [Required(ErrorMessage = "SL Used is required.")]
        public double? SLUsed { get; set; }
        [Required(ErrorMessage = "SL Balance is required.")]        
        public double? SLBalance { get; set; }
        public string? Remarks { get; set; }
    }
}
