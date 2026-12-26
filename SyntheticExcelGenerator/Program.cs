using SyntheticExcelGenerator.Services;
using SyntheticExcelGenerator.Templates;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

var config = builder.Configuration.GetSection("Generator");
var root = Path.GetFullPath(config["StateRoot"] ?? "Dataset/.state", builder.Environment.ContentRootPath);
var webRoot = Path.GetFullPath(builder.Environment.WebRootPath);
if (root.Equals(webRoot, StringComparison.OrdinalIgnoreCase) ||
    root.StartsWith(webRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Veri dizini wwwroot dışında olmalı.");

builder.Services.AddSingleton(new DatasetOptions(root, Math.Clamp(config.GetValue("MaxDocuments", 10000), 1, 10000)));
builder.Services.AddSingleton(new OutputFolders(webRoot));
builder.Services.AddSingleton<WorkbookPlanner>();
builder.Services.AddSingleton<SizeEstimator>();
builder.Services.AddSingleton<WorkbookReport>();
builder.Services.AddSingleton<GenerationQueue>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ProductGenerator>();
builder.Services.AddSingleton<CustomerGenerator>();
builder.Services.AddSingleton<OrderGenerator>();
builder.Services.AddSingleton<SplitPlanner>();
builder.Services.AddSingleton<IExcelTemplate, StandardTemplate>();
builder.Services.AddSingleton<IExcelTemplate, VerticalTemplate>();
builder.Services.AddSingleton<IExcelTemplate, IrregularTemplate>();
builder.Services.AddSingleton<IExcelTemplate, MultiTableTemplate>();
builder.Services.AddSingleton<ExcelGenerator>();
builder.Services.AddSingleton<AnnotationGenerator>();
builder.Services.AddSingleton<DatasetValidator>();
builder.Services.AddSingleton<DatasetGenerator>();
builder.Services.AddHostedService<GenerationWorker>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.Use(async (context, next) =>
{
    var address = context.Connection.RemoteIpAddress;
    if (address is null || !System.Net.IPAddress.IsLoopback(address))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next();
});
app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthorization();
app.MapStaticAssets();
app.MapControllerRoute("default", "{controller=Generator}/{action=Index}/{id?}").WithStaticAssets();
app.Run();

