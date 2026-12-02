using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Services;

public sealed class StandardLicenseLauncher : IStandardLicenseLauncher
{
    private readonly ILicenseService _license;
    private readonly string? _keyFile;
    public bool IsEnabled { get; }

    public StandardLicenseLauncher(ILicenseService license)
        : this(license, DevelopmentLicenseProfile.IsStandard, Environment.GetEnvironmentVariable("NEXAPLAY_STANDARD_KEY_FILE")) { }

    public StandardLicenseLauncher(ILicenseService license, bool enabled, string? keyFile)
    { _license=license; IsEnabled=enabled; _keyFile=keyFile; }

    public async Task<LicenseInfo?> PrepareAsync(CancellationToken ct = default)
    {
        if (!IsEnabled) return null;
        try
        {
            if (string.IsNullOrWhiteSpace(_keyFile)) return Invalid("Berkas lisensi Standard belum dikonfigurasi.");
            var key=(await File.ReadAllTextAsync(_keyFile,ct)).Trim().ToUpperInvariant();
            if (!Regex.IsMatch(key,"^NXP(?:-[A-Z0-9]{4}){4}$")) return Invalid("Format lisensi Standard tidak valid.");
            var existing=await _license.LoadAsync();
            ct.ThrowIfCancellationRequested();
            var result=existing.IsValid&&existing.Key==key
                ? await _license.ValidateExistingAsync(ct)
                : await _license.ActivateAsync(key,ct);
            if (result.IsValid&&result.Plan!=LicensePlan.Standard)
                return Invalid("Lisensi yang dikonfigurasi bukan paket Standard. Launcher dihentikan.");
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return Invalid("Berkas lisensi Standard belum dapat dibaca."); }
    }

    private static LicenseInfo Invalid(string message) => new() {Status=LicenseStatus.Invalid,Message=message};
}
