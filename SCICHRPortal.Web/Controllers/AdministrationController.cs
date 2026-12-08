using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;

namespace SCICHRPortal.Web.Controllers
{
    public class AdministrationController : Controller
    {
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Administrator")]
        public IActionResult Users()
        {
            ViewBag.SystemSelected = "Administration";
            return View(new Models.ViewModels.Administration.UserViewModel());
        }

        public IActionResult Index()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Announcement()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Department()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Shift()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Employee()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Audit()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult EmployeeShift()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult EmployeeTimeLog()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Administrator")]
        public IActionResult OfficialBusiness()
        {
            ViewBag.SystemSelected = "Administration";
            return View(new Models.ViewModels.Administration.OfficialBusinessViewModel());
        }
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Administrator")]
        public IActionResult Leave()
        {
            ViewBag.SystemSelected = "Administration";
            return View(new Models.ViewModels.Administration.LeaveViewModel());
        }
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Administrator")]
        public IActionResult Overtime()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult CutOff()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult LeaveType()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        [Microsoft.AspNetCore.Authorization.Authorize]
        public IActionResult Tardiness()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult EmployeeAttendance()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult BiometricsLog()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Position()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult TimekeepingAdminSetup()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult EmployeeAttendanceSummary()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Holiday()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult TimekeepingDevices()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult XCompanyBranch()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult XDepartment()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult XEmployee()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult SZKDevices()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult SGroups()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Device()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult Project()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
        public IActionResult LeaveCredit()
        {
            ViewBag.SystemSelected = "Administration";
            return View();
        }
    }
}
