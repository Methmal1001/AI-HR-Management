namespace HRManagement.API.Services.AI;

public sealed record StoredAIReport(int OwnerUserId, string FileName, byte[] Content, DateTimeOffset CreatedAt);

public interface IAIReportStore
{
    string Save(int ownerUserId, string fileName, byte[] content);
    StoredAIReport? Get(string reportId, int ownerUserId);
}
