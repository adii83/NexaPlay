using NexaPlay.Core.Models;

namespace NexaPlay.Contracts.Services;

public interface INativeSharingPageService
{
    string AssetsRoot { get; }
    Task<NativeSharingResponse> HandleAsync(FixEntry account,string requestUri,string method,string body,CancellationToken ct);
}
