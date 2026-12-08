using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Drawing.Printing;
using SCICHRPortal.Data.Entities;
using SCICHRPortal.Data.Entities.Metadatas;
using SCICHRPortal.Data.Enums;
using SCICHRPortal.Data.DTOs;
using SCICHRPortal.Service.Implementations;
using SCICHRPortal.Service.Interfaces;
using SCICHRPortal.Utility.Constants;
using SCICHRPortal.Utility.Settings;

namespace SCICHRPortal.API.Controllers.Authenticated
{
    [Authorize]
    [Route("api/Authenticated/[controller]")]
    [ApiController]
    public class LeaveCreditController : ControllerBase
    {
        private ILeaveCreditService LeaveCreditService { get; }
        public LeaveCreditController(ILeaveCreditService leaveCreditService)
        {
            LeaveCreditService = leaveCreditService;
        }
        [HttpGet()]
        public async Task<IActionResult> GetAsync()
        {
            var leaveCredit = await LeaveCreditService.GetAllAsync();
            return Ok(leaveCredit.Select(d => ToRow(d, 0)));
        }

        [HttpGet("Filter")]
        public async Task<IActionResult> FilterAsync(int pageNumber, int pageSize, string? searchKeyword)
        {
            var tuple = await LeaveCreditService.FilterAsync(pageNumber, pageSize, searchKeyword!);
            var maxOrderNumber = pageNumber * pageSize;
            var orderNumber = maxOrderNumber - pageSize + 1;
            var data = tuple.Item1.Select(d => ToRow(d, orderNumber++));

            var dto = new
            {
                Data = data,
                Total = tuple.Item2
            };
            return Ok(dto);
        }

        private static object ToRow(LeaveCredit d, int orderNumber)
        {
            return new
            {
                d.LeaveCreditId,
                d.EmployeeName,
                d.EmployeeNo,
                d.Position,
                d.Rank,
                d.Status,
                d.DateHired,
                d.LengthOfService,
                d.AvailableYearlyVLBalance,
                d.VLUsed,
                d.VLBalance,
                d.AvailableYearlySLBalance,
                d.SLUsed,
                d.SLBalance,
                d.Remarks,
                IsTodayAnnouncement = DateTime.Today == d.CreatedAt.Date,
                d.CreatedAt,
                OrderNumber = orderNumber
            };
        }


        [HttpPost()]
        public async Task<IActionResult> InsertAsync(LeaveCreditCreateRequest leaveCredit)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var result = await LeaveCreditService.CreateAsync(leaveCredit);
            return result.Status switch
            {
                LeaveCreditWriteStatus.Invalid => BadRequest(new { result.Message }),
                LeaveCreditWriteStatus.Conflict => Conflict(new { result.Message }),
                LeaveCreditWriteStatus.Forbidden => StatusCode(403, new { result.Message }),
                _ => StatusCode(201)
            };
        }


        [HttpPut()]
        public async Task<IActionResult> UpdateAsync(LeaveCreditUpdateRequest leaveCredit)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);
            var result = await LeaveCreditService.UpdateAsync(leaveCredit);
            return result.Status switch
            {
                LeaveCreditWriteStatus.Invalid => BadRequest(new { result.Message }),
                LeaveCreditWriteStatus.Conflict => Conflict(new { result.Message }),
                LeaveCreditWriteStatus.NotFound => NotFound(ResponseMessage.NotFound),
                LeaveCreditWriteStatus.Forbidden => StatusCode(403, new { result.Message }),
                _ => Ok()
            };
        }


        [HttpDelete("{leaveCreditId}")]
        public async Task<IActionResult> DeleteAsync(int leaveCreditId)
        {
            if (!ModelState.IsValid)
                return BadRequest("Bad Request.");

            var deleted = await LeaveCreditService.DeleteAsync(leaveCreditId);
            if (!deleted)
                return NotFound(ResponseMessage.NotFound);

            return Ok();
        }
    }
}
