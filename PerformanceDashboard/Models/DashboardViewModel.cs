namespace PerformanceDashboard.Models
{
    public class DashboardViewModel
    {
        public double RequestCount { get; set; }
        public double CpuUsagePercent { get; set; }
        public double MemoryUsageMb { get; set; }
        public DateTime LastUpdated { get; set; }
    }
}
