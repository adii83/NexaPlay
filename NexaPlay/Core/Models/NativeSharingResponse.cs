namespace NexaPlay.Core.Models;

public sealed record NativeSharingResponse(int Status, string ContentType, byte[] Body);
