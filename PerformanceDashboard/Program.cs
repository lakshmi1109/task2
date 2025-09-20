using Google.Api.Gax.ResourceNames;
using Google.Cloud.Monitoring.V3;
using PerformanceDashboard.Services;

var builder = WebApplication.CreateBuilder(args);

// --- Google Cloud Configuration ---
// Ensure the GOOGLE_APPLICATION_CREDENTIALS environment variable is set
// to the path of your service account JSON key file.
var projectId = "probable-analog-410105"; // <-- IMPORTANT: SET YOUR GCP PROJECT ID HERE
builder.Services.AddSingleton(MetricServiceClient.Create());
builder.Services.AddSingleton(new ProjectName(projectId));
builder.Services.AddScoped<IMonitoringService, MonitoringService>();
// --- End Google Cloud Configuration ---


builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.Run();
