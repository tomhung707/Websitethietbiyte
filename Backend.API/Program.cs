using System.Text;
using Backend.API.Data;
using Backend.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
// Số tiền trong thông báo hiển thị kiểu Việt Nam (3.490.000 đ)
var vanHoa = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
vanHoa.NumberFormat.NumberGroupSeparator = ".";
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = vanHoa;
var builder = WebApplication.CreateBuilder(args);
// Cấu hình riêng từng máy (chuỗi kết nối SQL Server...), file này không commit lên git
// để các thành viên không ghi đè cấu hình của nhau. Biến môi trường vẫn được ưu tiên cao nhất.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
// Khoá ký token không nằm trong git (ai đọc được khoá là tự tạo được token Admin). Mỗi máy tự sinh khoá riêng
// ở lần chạy đầu và lưu vào file jwt.key cạnh appsettings; muốn tự đặt thì khai báo Jwt:Key trong appsettings.Local.json.
var fileKhoaJwt = Path.Combine(builder.Environment.ContentRootPath, "jwt.key");
if (string.IsNullOrWhiteSpace(builder.Configuration["Jwt:Key"]))
{
    if (!File.Exists(fileKhoaJwt))
        File.WriteAllText(fileKhoaJwt, Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
    builder.Configuration["Jwt:Key"] = File.ReadAllText(fileKhoaJwt).Trim();
}
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
    };
    // Token còn hạn 7 ngày nên phải kiểm tra lại trạng thái tài khoản ở mỗi request:
    // tài khoản bị khoá (hoặc đã xoá) mất quyền ngay, không chờ token hết hạn
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async ctx =>
        {
            var id = ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var conHoatDong = int.TryParse(id, out var userId)
                && await db.Users.AnyAsync(u => u.UserId == userId && u.TrangThai);
            if (!conHoatDong) ctx.Fail("Tài khoản đã bị khoá hoặc không còn tồn tại.");
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddScoped<ThongBaoService>();
builder.Services.AddScoped<CareService>();
builder.Services.AddScoped<NhapKhoExcelService>();
builder.Services.AddScoped<ChatService>();
builder.Services.AddSingleton<OtpService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowWebApps", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});
builder.Services.AddControllers().AddJsonOptions(x =>
    x.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "MedEquip API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new()
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Nhập: Bearer {token}"
    });
    c.AddSecurityRequirement(new()
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    DbSchemaUpdater.EnsureUpToDate(db, app.Logger);
}
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode = 500;
        context.Response.ContentType = "application/json";
        var exceptionHandlerPathFeature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
        var exception = exceptionHandlerPathFeature?.Error;
        
        await context.Response.WriteAsJsonAsync(new 
        { 
            message = "Đã xảy ra lỗi trên hệ thống, vui lòng thử lại sau.",
            detail = app.Environment.IsDevelopment() ? exception?.ToString() : null
        });
    });
});
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
// App mobile (máy ảo Android) gọi http://10.0.2.2:7000 — nếu chuyển hướng sang https thì
// chứng chỉ dev không hợp lệ với 10.0.2.2, app nhận lỗi và hiện danh sách trống
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseCors("AllowWebApps");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();