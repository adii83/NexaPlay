namespace NexaPlay.Core.Models;

public enum BypassRunOutcome { Applied, Cancelled, Failed }

public sealed record BypassRunResult(BypassRunOutcome Outcome, string Message, bool GameFilesMayHaveChanged = false);
