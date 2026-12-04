namespace NexaPlay.Core.Models;

public sealed record AccountReportResult(bool Success, string Title, string Message,
    int? RetryAfterSeconds = null, bool DeliveryUncertain = false);
