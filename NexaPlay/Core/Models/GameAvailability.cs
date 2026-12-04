namespace NexaPlay.Core.Models;

public enum GameAvailabilityRoute { Unavailable, Bypass, SteamSharing }
public enum GameAvailabilityAction { Cancel, OpenDetail, AddGame }
public enum GameAvailabilityStep { ContinueAdd, ShowBypass, WarnSteamSharing, OpenSteamSharing, Unavailable }

public sealed record GameAvailability(GameAvailabilityRoute Route, FixEntry? Entry)
{
    public GameAvailabilityStep NextStep(bool hasDenuvo, bool addingGame) =>
        addingGame && !hasDenuvo ? GameAvailabilityStep.ContinueAdd : Route switch
        {
            GameAvailabilityRoute.Bypass => addingGame ? GameAvailabilityStep.ContinueAdd : GameAvailabilityStep.ShowBypass,
            GameAvailabilityRoute.SteamSharing => hasDenuvo ? GameAvailabilityStep.WarnSteamSharing : GameAvailabilityStep.OpenSteamSharing,
            _ => GameAvailabilityStep.Unavailable
        };
}
