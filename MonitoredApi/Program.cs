using Google.Api.Gax.ResourceNames;
using Google.Cloud.Monitoring.V3;
using Google.Api;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// --- Google Cloud Configuration ---
// Ensure the GOOGLE_APPLICATION_CREDENTIALS environment variable is set
// to the path of your service account JSON key file.
var projectId = "probable-analog-410105"; // <-- IMPORTANT: SET YOUR GCP PROJECT ID HERE
builder.Services.AddSingleton(MetricServiceClient.Create());
builder.Services.AddSingleton(new ProjectName(projectId));
builder.Services.AddHostedService<MetricsReporterService>();
// --- End Google Cloud Configuration ---

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

// Simple endpoint to simulate traffic
app.MapGet("/", () => $"MonitoredApi is running. Sending metrics to GCP Project: {projectId}");

app.Run();


/// <summary>
/// A background service that periodically collects and sends performance metrics to Google Cloud Monitoring.
/// </summary>
public class MetricsReporterService : BackgroundService
{
    private readonly ILogger<MetricsReporterService> _logger;
    private readonly MetricServiceClient _metricServiceClient;
    private readonly ProjectName _projectName;
    private readonly Random _random = new();

    // Custom metric types. These names must be unique within your GCP project.
    private const string RequestCountMetricType = "custom.googleapis.com/app/request_count";
    private const string CpuUsageMetricType = "custom.googleapis.com/app/cpu_usage_percent";
    private const string MemoryUsageMetricType = "custom.googleapis.com/app/memory_usage_mb";


    public MetricsReporterService(ILogger<MetricsReporterService> logger, MetricServiceClient metricServiceClient, ProjectName projectName)
    {
        _logger = logger;
        _metricServiceClient = metricServiceClient;
        _projectName = projectName;

        // It's a good practice to create the metric descriptors once when the application starts.
        InitializeMetricDescriptors();
    }

    private void InitializeMetricDescriptors()
    {
        _logger.LogInformation("Initializing custom metric descriptors...");
        try
        {
            // FIXED: 'MetricKind' and 'ValueType' are now fully qualified to remove all ambiguity.
            CreateMetricDescriptor(RequestCountMetricType, "The number of requests processed by the application.", Google.Api.MetricDescriptor.Types.MetricKind.Gauge, Google.Api.MetricDescriptor.Types.ValueType.Int64);
            CreateMetricDescriptor(CpuUsageMetricType, "The CPU utilization percentage of the application.", Google.Api.MetricDescriptor.Types.MetricKind.Gauge, Google.Api.MetricDescriptor.Types.ValueType.Double);
            CreateMetricDescriptor(MemoryUsageMetricType, "The memory consumption in megabytes of the application.", Google.Api.MetricDescriptor.Types.MetricKind.Gauge, Google.Api.MetricDescriptor.Types.ValueType.Int64);
            _logger.LogInformation("Successfully initialized metric descriptors.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create metric descriptors. Please ensure the service account has 'Monitoring Editor' permissions.");
        }
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Metrics Reporter Service is starting.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogInformation("Sending metrics to Google Cloud Monitoring.");
                await SendMetrics();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while sending metrics.");
            }

            // Wait for 20 seconds before sending the next batch of metrics
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        }
    }

    private async Task SendMetrics()
    {
        // Simulate performance data
        long requestCount = _random.Next(50, 200); // Simulate requests per interval
        double cpuUsage = _random.NextDouble() * 80.0; // Simulate 0-80% CPU usage
        long memoryUsage = GC.GetTotalMemory(false) / (1024 * 1024); // Get actual app memory usage

        // Prepare the time series data points
        var timeSeries = new List<TimeSeries>
        {
            CreateTimeSeries(RequestCountMetricType, requestCount),
            CreateTimeSeries(CpuUsageMetricType, cpuUsage),
            CreateTimeSeries(MemoryUsageMetricType, memoryUsage)
        };

        // Write the time series data to Google Cloud Monitoring
        await _metricServiceClient.CreateTimeSeriesAsync(_projectName, timeSeries);

        _logger.LogInformation("Successfully sent metrics: Requests={requests}, CPU={cpu}%, Memory={mem}MB", requestCount, Math.Round(cpuUsage, 2), memoryUsage);
    }

    private TimeSeries CreateTimeSeries(string metricType, long value)
    {
        return new TimeSeries
        {
            Metric = new Metric { Type = metricType },
            Resource = new MonitoredResource { Type = "global" },
            Points = { CreatePoint(value) }
        };
    }

    private TimeSeries CreateTimeSeries(string metricType, double value)
    {
        return new TimeSeries
        {
            Metric = new Metric { Type = metricType },
            Resource = new MonitoredResource { Type = "global" },
            Points = { CreatePoint(value) }
        };
    }

    // The ambiguous 'Point' is now explicitly defined as Google.Cloud.Monitoring.V3.Point
    private Google.Cloud.Monitoring.V3.Point CreatePoint(long value) => new() { Interval = GetCurrentTimeInterval(), Value = new TypedValue { Int64Value = value } };
    private Google.Cloud.Monitoring.V3.Point CreatePoint(double value) => new() { Interval = GetCurrentTimeInterval(), Value = new TypedValue { DoubleValue = value } };

    private TimeInterval GetCurrentTimeInterval()
    {
        var currentTime = new Google.Protobuf.WellKnownTypes.Timestamp
        {
            Seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        };
        return new TimeInterval { EndTime = currentTime };
    }

    // FIXED: 'MetricKind' and 'ValueType' are now fully qualified here as well.
    private void CreateMetricDescriptor(string metricType, string description, Google.Api.MetricDescriptor.Types.MetricKind kind, Google.Api.MetricDescriptor.Types.ValueType type)
    {
        var descriptor = new MetricDescriptor
        {
            MetricKind = kind,
            ValueType = type,
            Description = description,
            DisplayName = metricType.Split('/').Last().Replace('_', ' ').ToUpper(),
            Type = metricType,
        };

        try
        {
            _metricServiceClient.GetMetricDescriptor(new GetMetricDescriptorRequest { Name = MetricDescriptorName.Format(_projectName.ProjectId, metricType) });
            _logger.LogInformation("Metric descriptor for {metricType} already exists.", metricType);
        }
        catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
        {
            var request = new CreateMetricDescriptorRequest
            {
                ProjectName = _projectName,
                MetricDescriptor = descriptor
            };
            _metricServiceClient.CreateMetricDescriptor(request);
            _logger.LogInformation("Created new metric descriptor for {metricType}", metricType);
        }
    }
}