using System.Collections.Concurrent;

namespace HRManagement.API.Services.AI;

public sealed class AIReportStore : IAIReportStore
{
    private readonly ConcurrentDictionary<string, StoredAIReport> _reports = new();

    public string Save(int ownerUserId, string fileName, byte[] content)
    {
        var id = Guid.NewGuid().ToString("N");
        _reports[id] = new StoredAIReport(ownerUserId, fileName, content, DateTimeOffset.UtcNow);
        return id;
    }

    public StoredAIReport? Get(string reportId, int ownerUserId)
    {
        if (_reports.TryGetValue(reportId, out var report) &&
            report.OwnerUserId == ownerUserId &&
            report.CreatedAt > DateTimeOffset.UtcNow.AddHours(-24))
            return report;
        return null;
    }
}
