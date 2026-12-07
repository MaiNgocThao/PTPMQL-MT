using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using DemoMVC1.Data;
using DemoMVC1.Services;
using DemoMVC1.Models;
using DemoMVC1.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(builder.Configuration.GetConnectionString("DemoMvcDb") ?? throw new InvalidOperationException("Connection string 'DemoMvcDb' not found.")));

builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 8;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddScoped<StudentIdentityLinker>();
builder.Services.AddScoped<GradeAccessService>();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddScoped<DemoAccountService>();
builder.Services.AddScoped<DemoAccountReadOnlyFilter>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IAppEmailSender, SmtpEmailSender>();

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
    options.Filters.AddService<DemoAccountReadOnlyFilter>());

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.Use(async (httpContext, next) =>
{
    if (httpContext.User.HasClaim(DemoAccountService.DemoClaimType, "true") &&
        !httpContext.RequestServices.GetRequiredService<DemoAccountService>().IsAvailable)
    {
        await httpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity());
    }

    await next();
});
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

using (var scope = app.Services.CreateScope())
{
    await RbacSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();
