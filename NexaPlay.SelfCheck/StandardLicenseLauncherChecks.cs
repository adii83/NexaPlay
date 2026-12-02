using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;

internal static class StandardLicenseLauncherChecks
{
    public static async Task RunAsync()
    {
        var root=Path.Combine(Path.GetTempPath(),"NexaPlay.SelfCheck","standard-launcher-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var file=Path.Combine(root,"key.txt");
        const string fixtureKey="NXP-TEST-TEST-TEST-TEST";
        var count=0;
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);count++;}
        try
        {
            var fake=new License();
            Check(await new StandardLicenseLauncher(fake,false,null).PrepareAsync() is null&&fake.Loads==0,
                "The regular launcher must not activate or read a Standard profile.");
            Check((await new StandardLicenseLauncher(fake,true,null).PrepareAsync())?.IsValid==false&&fake.Loads==0,
                "Missing configuration must not activate a license.");
            await File.WriteAllTextAsync(file,"invalid fixture");
            Check((await new StandardLicenseLauncher(fake,true,file).PrepareAsync())?.IsValid==false&&fake.Activations==0,
                "Invalid key input must not reach the license server.");
            await File.WriteAllTextAsync(file,fixtureKey);
            var launcher=new StandardLicenseLauncher(fake,true,file);
            Check((await launcher.PrepareAsync()) is {IsValid:true,Plan:LicensePlan.Standard}&&fake.Activations==1&&fake.Validations==0&&fake.ActivatedKey==fixtureKey,
                "The configured key must go through the real activation interface, without fabricating its plan.");
            fake.Existing=new LicenseInfo{Key=fixtureKey,Status=LicenseStatus.Valid,Plan=LicensePlan.Standard};
            Check((await launcher.PrepareAsync())?.IsValid==true&&fake.Activations==1&&fake.Validations==1,
                "An existing matching profile must be validated online instead of unnecessarily reactivated.");
            fake.Result=new LicenseInfo{Key=fixtureKey,Status=LicenseStatus.Valid,Plan=LicensePlan.Premium};
            Check((await launcher.PrepareAsync())?.IsValid==false,
                "The Standard launcher must reject a server result for another plan instead of granting a Premium test session.");
            fake.Result=new LicenseInfo{Status=LicenseStatus.DeviceMismatch,Plan=LicensePlan.Standard};
            Check((await launcher.PrepareAsync())?.Status==LicenseStatus.DeviceMismatch,
                "Server device/license rejection must be preserved.");
            using var cts=new CancellationTokenSource();cts.Cancel();
            var cancelled=false;try{await launcher.PrepareAsync(cts.Token);}catch(OperationCanceledException){cancelled=true;}
            Check(cancelled,"Cancelled startup must not continue activation.");
            var main=Path.Combine(root,"app-data");
            Check(DevelopmentLicenseProfile.StoreDirectory(main,false)==main&&
                DevelopmentLicenseProfile.StoreDirectory(main,true)==Path.Combine(main,"development-licenses","standard"),
                "The Standard license file must be isolated from the ordinary app license.");
            var old=Environment.GetEnvironmentVariable("NEXAPLAY_LICENSE_PROFILE");
            try
            {
                Environment.SetEnvironmentVariable("NEXAPLAY_LICENSE_PROFILE","standard");
#if DEBUG
                Check(DevelopmentLicenseProfile.IsStandard,"Debug must recognize the explicit Standard profile.");
#else
                Check(!DevelopmentLicenseProfile.IsStandard,"Release must ignore the development profile environment.");
#endif
                Environment.SetEnvironmentVariable("NEXAPLAY_LICENSE_PROFILE",null);
                Check(!DevelopmentLicenseProfile.IsStandard,"The normal launcher must keep its default license profile.");
            }
            finally{Environment.SetEnvironmentVariable("NEXAPLAY_LICENSE_PROFILE",old);}
        }
        finally{Directory.Delete(root,true);}
        Console.WriteLine($"Standard launcher self-check passed: {count} checks; fixture keys only, no real activation or license-file changes.");
    }

    private sealed class License:ILicenseService
    {
        public int Loads,Activations,Validations;
        public string? ActivatedKey;
        public LicenseInfo Existing=new(){Status=LicenseStatus.Unknown};
        public LicenseInfo Result=new(){Status=LicenseStatus.Valid,Plan=LicensePlan.Standard};
        public Task<LicenseInfo> LoadAsync(){Loads++;return Task.FromResult(Existing);}
        public Task<LicenseInfo> ActivateAsync(string key,CancellationToken ct=default){Activations++;ActivatedKey=key;return Task.FromResult(Result);}
        public Task<LicenseInfo> ValidateExistingAsync(CancellationToken ct=default){Validations++;return Task.FromResult(Result);}
        public Task<LicenseInfo> ValidateOnlineAsync(string key,string device,CancellationToken ct=default)=>throw new InvalidOperationException("Use the normal activation interface.");
        public Task SaveAsync(LicenseInfo info)=>throw new InvalidOperationException("The launcher must not manufacture persisted license data.");
        public Task DeactivateAsync()=>throw new InvalidOperationException("The launcher must not deactivate the default license.");
        public string GetDeviceId()=>"fixture";
    }
}
