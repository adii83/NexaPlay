namespace NexaPlay.Contracts.Services;

public interface ISteamSharingNoticeService
{
    bool IsVisitAccepted { get; }
    Task<bool> NeedsAcknowledgementAsync(CancellationToken ct = default);
    Task<bool> AcknowledgeAsync(bool hasRead, bool suppressTwoDays, CancellationToken ct = default);
    void EndVisit();
}
