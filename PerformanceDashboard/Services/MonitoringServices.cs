using Google.Api;
using Google.Api.Gax.ResourceNames;
using Google.Cloud.Monitoring.V3;
using PerformanceDashboard.Models;

namespace PerformanceDashboard.Services;

public interface IMonitoringService
{
    Task<DashboardViewModel> GetLatestMetricsAsync();
}

public class MonitoringService : IMonitoringService
{
    private readonly MetricServiceClient _metricServiceClient;
    private readonly ProjectName _projectName;

    private const string RequestCountMetricType = "custom.googleapis.com/app/request_count";
    private const string CpuUsageMetricType = "custom.googleapis.com/app/cpu_usage_percent";
    private const string MemoryUsageMetricType = "custom.googleapis.com/app/memory_usage_mb";

    public MonitoringService(MetricServiceClient metricServiceClient, ProjectName projectName)
    {
        _metricServiceClient = metricServiceClient;
        _projectName = projectName;
    }

    public async Task<DashboardViewModel> GetLatestMetricsAsync()
    {
        var now = DateTime.UtcNow;
        var interval = new TimeInterval
        {
            // Look for metrics in the last 5 minutes
            StartTime = Google.Protobuf.WellKnownTypes.Timestamp.FromDateTime(now.AddMinutes(-5)),
            EndTime = Google.Protobuf.WellKnownTypes.Timestamp.FromDateTime(now)
        };

        var requestCountTask = GetLatestMetricValueAsync(RequestCountMetricType, interval);
        var cpuUsageTask = GetLatestMetricValueAsync(CpuUsageMetricType, interval);
        var memoryUsageTask = GetLatestMetricValueAsync(MemoryUsageMetricType, interval);

        await Task.WhenAll(requestCountTask, cpuUsageTask, memoryUsageTask);

        return new DashboardViewModel
        {
            RequestCount = requestCountTask.Result,
            CpuUsagePercent = cpuUsageTask.Result,
            MemoryUsageMb = memoryUsageTask.Result,
            LastUpdated = now
        };
    }

    private async Task<double> GetLatestMetricValueAsync(string metricType, TimeInterval interval)
    {
        try
        {
            var request = new ListTimeSeriesRequest
            {
                ProjectName = _projectName,
                Filter = $"metric.type = \"{metricType}\"",
                Interval = interval,
                View = ListTimeSeriesRequest.Types.TimeSeriesView.Full
            };

            var timeSeries = _metricServiceClient.ListTimeSeries(request).FirstOrDefault();

            if (timeSeries != null && timeSeries.Points.Any())
            {
                var latestPoint = timeSeries.Points.OrderByDescending(p => p.Interval.EndTime).First();
                return latestPoint.Value.ValueCase switch
                {
                    TypedValue.ValueOneofCase.Int64Value => latestPoint.Value.Int64Value,
                    TypedValue.ValueOneofCase.DoubleValue => latestPoint.Value.DoubleValue,
                    _ => 0
                };
            }
        }
        catch (Exception ex)
        {
            // Log error appropriately
            Console.WriteLine($"Error fetching metric {metricType}: {ex.Message}");
        }
        return 0; // Return default value if no data is found or an error occurs
    }
}
