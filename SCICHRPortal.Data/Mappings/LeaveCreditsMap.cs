using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCICHRPortal.Data.Entities;
namespace SCICHRPortal.Data.Mappings
{
    public class LeaveCreditsMap
    {
        public LeaveCreditsMap(EntityTypeBuilder<LeaveCredits> entityBuilder)
        {
            entityBuilder.HasKey(e => e.LeaveCreditsId);
            entityBuilder.Property(e => e.EmployeeNo).IsRequired().HasMaxLength(50);
            entityBuilder.Property(e => e.EmployeeName).IsRequired().HasMaxLength(100);
            entityBuilder.Property(e => e.Position).IsRequired().HasMaxLength(100);
            entityBuilder.Property(e => e.Rank).IsRequired().HasMaxLength(50);
            entityBuilder.Property(e => e.Status).IsRequired().HasMaxLength(50);
            entityBuilder.Property(e => e.DateHired).IsRequired();
            entityBuilder.Property(e => e.LengthOfService).IsRequired();
            entityBuilder.Property(e => e.AvailableYearlyVLBalance).IsRequired();
            entityBuilder.Property(e => e.VLUsed).IsRequired();
            entityBuilder.Property(e => e.VLBalance).IsRequired();
            entityBuilder.Property(e => e.AvailableYearlySLBalance).IsRequired();
            entityBuilder.Property(e => e.SLUsed).IsRequired();
            entityBuilder.Property(e => e.SLBalance).IsRequired();
            entityBuilder.Property(e => e.Remarks).HasMaxLength(500);
        }
    }
}
