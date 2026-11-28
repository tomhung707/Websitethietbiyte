using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
namespace WebAdmin.Controllers;

// Chặn vai trò không được phép vào cả controller (vd. nhân viên kho mở trang Người dùng).
// Chạy sau BaseAdminController: chưa đăng nhập thì đã bị chuyển về trang đăng nhập trước đó.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class ChiChoVaiTroAttribute : ActionFilterAttribute
{
    private readonly string[] _vaiTro;
    public ChiChoVaiTroAttribute(params string[] vaiTro) => _vaiTro = vaiTro;

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var role = context.HttpContext.Session.GetString("RoleName");
        if (role != null && !_vaiTro.Contains(role))
        {
            if (context.Controller is Controller c)
                c.TempData["Loi"] = "Tài khoản của bạn không có quyền truy cập mục này.";
            context.Result = new RedirectToActionResult("Index", "Dashboard", null);
            return;
        }
        base.OnActionExecuting(context);
    }
}
