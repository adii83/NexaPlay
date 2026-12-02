using NexaPlay.Core.Models;

namespace NexaPlay.Contracts.Services;

public interface IAccountReportService
{
    Task<AccountReportResult> ReportAsync(FixEntry entry, CancellationToken ct = default);
    Task<AccountReportResult> ReportDetailsAsync(FixEntry entry,string reason,string note,CancellationToken ct=default) => ReportAsync(entry,ct);
}
