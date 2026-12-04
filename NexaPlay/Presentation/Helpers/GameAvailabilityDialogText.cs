using NexaPlay.Core.Models;

namespace NexaPlay.Presentation.Helpers;

public static class GameAvailabilityDialogText
{
    public static string Title(GameAvailabilityRoute route) => route == GameAvailabilityRoute.Bypass
        ? "Bypass tersedia" : "Game Denuvo — Steam Sharing";
    public static string Message(GameAvailabilityRoute route) => route == GameAvailabilityRoute.Bypass
        ? "Silakan Add Game untuk melanjutkan."
        : "Game ini tersedia melalui Steam Sharing. Cek apakah bisa dimainkan di akun pribadi atau harus memakai akun sharing.";
    public static string OpenButton(GameAvailabilityRoute route) => route == GameAvailabilityRoute.Bypass
        ? "Buka Bypass" : "Cek dahulu";
}
