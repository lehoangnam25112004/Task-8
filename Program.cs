using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
QuestPDF.Settings.License = LicenseType.Community;

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
})
.AddRoles<IdentityRole>()
.AddErrorDescriber<VietnameseIdentityErrorDescriber>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    var previous = options.Events.OnRedirectToAccessDenied;
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/Employees") ||
            context.Request.Path.StartsWithSegments("/Departments") ||
            context.Request.Path.StartsWithSegments("/Teams") ||
            context.Request.Path.StartsWithSegments("/Materials") ||
            context.Request.Path.StartsWithSegments("/Equipment"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "text/plain; charset=utf-8";
            return context.Response.WriteAsync("Bạn không có quyền truy cập chức năng này.");
        }
        return previous(context);
    };
});

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.AddService<VietnameseIdentityPageFilter>();
    options.ModelMetadataDetailsProviders.Add(new VietnameseValidationMetadataProvider());
    var messages = options.ModelBindingMessageProvider;
    messages.SetAttemptedValueIsInvalidAccessor((value, name) => $"{UiDisplay.Field(name)} không đúng định dạng.");
    messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => "Giá trị nhập không đúng định dạng.");
    messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Giá trị nhập không hợp lệ.");
    messages.SetNonPropertyValueMustBeANumberAccessor(() => "Vui lòng nhập một số hợp lệ.");
    messages.SetMissingBindRequiredValueAccessor(name => $"Vui lòng nhập {UiDisplay.Field(name)}.");
    messages.SetMissingKeyOrValueAccessor(() => "Thiếu thông tin bắt buộc.");
    messages.SetMissingRequestBodyRequiredValueAccessor(() => "Vui lòng cung cấp nội dung yêu cầu.");
    messages.SetUnknownValueIsInvalidAccessor(name => $"{UiDisplay.Field(name)} không hợp lệ.");
    messages.SetValueIsInvalidAccessor(value => "Giá trị nhập không hợp lệ.");
    messages.SetValueMustBeANumberAccessor(name => $"{UiDisplay.Field(name)} phải là số hợp lệ.");
    messages.SetValueMustNotBeNullAccessor(value => "Thông tin này không được để trống.");
});
builder.Services.AddScoped<VietnameseIdentityPageFilter>();
builder.Services.AddRazorPages();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IProjectDocumentService, ProjectDocumentService>();
builder.Services.AddScoped<IWbsService, WbsService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IProgressService, ProgressService>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<ITeamService, TeamService>();
builder.Services.AddScoped<IMaterialService, MaterialService>();
builder.Services.AddScoped<MaterialCategoryService>();
builder.Services.AddScoped<EquipmentCategoryService>();
builder.Services.AddScoped<IEquipmentService, EquipmentService>();
builder.Services.AddScoped<ProjectResourceService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IConstructionLogAccessService, ConstructionLogAccessService>();
builder.Services.AddScoped<IConstructionLogService, ConstructionLogService>();
builder.Services.AddScoped<IQualityService, QualityService>();
builder.Services.AddScoped<ProjectCostService>();
builder.Services.AddScoped<CostReportService>();
builder.Services.AddScoped<CostSnapshotService>();
builder.Services.AddScoped<CostSnapshotExportService>();
builder.Services.AddScoped<MaintenanceReportExportService>();
builder.Services.AddScoped<ProgressReportService>();
builder.Services.AddScoped<ProgressSnapshotService>();
builder.Services.AddScoped<ProgressSnapshotExportService>();
builder.Services.AddScoped<QualityReportService>();
builder.Services.AddScoped<QualitySnapshotService>();
builder.Services.AddScoped<QualitySnapshotExportService>();
builder.Services.AddScoped<ResourceReportService>();
builder.Services.AddScoped<ResourceReportExportService>();
builder.Services.AddScoped<ResourceSnapshotService>();
builder.Services.AddScoped<HandoverReportService>();
builder.Services.AddScoped<HandoverReportExportService>();
builder.Services.AddScoped<ProjectHandoverService>();
builder.Services.AddScoped<ICompletionService, CompletionService>();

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
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await DbInitializer.ApplyMigrationsAsync(dbContext, app.Configuration);
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    await DbInitializer.SeedRolesAsync(roleManager);
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("DbInitializer");
    await DbInitializer.SeedAdminAsync(
        userManager,
        app.Configuration,
        logger);
    if (Task03TestDataSeeder.IsEnabled(app.Configuration))
    {
        await Task03TestDataSeeder.SeedAsync(
            dbContext,
            userManager,
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(),
            logger);
    }
    var projectService = scope.ServiceProvider.GetRequiredService<IProjectService>();
    await DbInitializer.SeedSampleDataAsync(dbContext, projectService, app.Configuration);

    // Dữ liệu kiểm thử TASK-02: chỉ Development và phải bật cờ cấu hình rõ ràng.
    if (app.Environment.IsDevelopment())
    {
        if (Task02TestDataSeeder.IsEnabled(app.Configuration, "CPMS_REMOVE_TASK02_TEST_DATA"))
        {
            await Task02TestDataSeeder.RemoveAsync(dbContext, logger);
        }
        else if (Task02TestDataSeeder.IsEnabled(app.Configuration, "CPMS_SEED_TASK02_TEST_DATA"))
        {
            await Task02TestDataSeeder.SeedAsync(
                dbContext,
                projectService,
                scope.ServiceProvider.GetRequiredService<IEmployeeService>(),
                logger);
        }
    }
}

app.Run();
