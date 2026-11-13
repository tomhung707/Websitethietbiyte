using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
namespace WebAdmin.Controllers;
public class BaseAdminController : Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var token = HttpContext.Session.GetString("Token");
        if (string.IsNullOrEmpty(token))
        {
            context.Result = RedirectToAction("Login", "Account");
            return;
        }
        ViewBag.HoTen = HttpContext.Session.GetString("HoTen");
        ViewBag.RoleName = HttpContext.Session.GetString("RoleName");
        base.OnActionExecuting(context);
    }

    // API từ chối (403) nên trang không có dữ liệu để hiện -> đưa về Tổng quan kèm thông báo, không để lỗi 500
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        if (HttpContext.Items.ContainsKey("KhongCoQuyen") && (context.Exception != null || context.Result is ViewResult { Model: null })
            && context.RouteData.Values["controller"] as string != "Dashboard")
        {
            context.ExceptionHandled = true;
            TempData["Loi"] = "Tài khoản của bạn không có quyền dùng chức năng này.";
            context.Result = RedirectToAction("Index", "Dashboard");
        }
        base.OnActionExecuted(context);
    }
}