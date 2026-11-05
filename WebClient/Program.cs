using System.Globalization;
using WebClient.Services;
// Số tiền hiển thị kiểu Việt Nam (3.490.000 đ); dấu thập phân vẫn là dấu chấm để đọc dữ liệu form như cũ
var vanHoa = (CultureInfo)CultureInfo.InvariantCulture.Clone();
vanHoa.NumberFormat.NumberGroupSeparator = ".";
CultureInfo.DefaultThreadCurrentCulture = vanHoa;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".WebClient.Session";
});
builder.Services.AddTransient<PhienHetHanHandler>();
builder.Services.AddHttpClient<ApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"]!);
}).AddHttpMessageHandler<PhienHetHanHandler>();
builder.Services.AddScoped<CartService>();
var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");
app.UseHttpsRedirection();

// Ảnh do người dùng tải lên nằm ở wwwroot của Backend.API -> chuyển hướng sang đó
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]!.TrimEnd('/');
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    if (path.StartsWithSegments("/images/products") || path.StartsWithSegments("/images/events") || path.StartsWithSegments("/images/brands")
        || path.StartsWithSegments("/images/reviews") || path.StartsWithSegments("/uploads"))
    {
        context.Response.Redirect(apiBaseUrl + path);
        return;
    }
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();