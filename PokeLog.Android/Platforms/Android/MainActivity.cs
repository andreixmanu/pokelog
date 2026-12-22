using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Widget;
using PokeLog.Android.Platforms.Android;
using PokeLog.Android.Services;
using AndroidDisplay = Android.Views.Display;

namespace PokeLog.Android;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize
        | ConfigChanges.Orientation
        | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize
        | ConfigChanges.Density
        | ConfigChanges.Keyboard
        | ConfigChanges.KeyboardHidden
        | ConfigChanges.Navigation)]
[IntentFilter(
    new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = "pokelog",
    DataHost = "oauth-done")]
public sealed class MainActivity : MauiAppCompatActivity
{
    internal const int PickSaveRequestCode = 4091;
    internal const int PickFolderRequestCode = 4092;
    private const string MovedToMainExtra = "pokelog.moved-to-main-screen";

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // Guard against upside-down launches from the lower screen of dual-screen handhelds.
        if (savedInstanceState is null
            && OperatingSystem.IsAndroidVersionAtLeast(30)
            && AndroidSecondaryDisplayHost.LaunchedOnLowerScreen(this))
        {
            if (Intent?.GetBooleanExtra(MovedToMainExtra, false) != true)
            {
                var relaunch = new Intent(this, typeof(MainActivity));
                if (Intent?.Extras is not null)
                    relaunch.PutExtras(Intent.Extras);
                relaunch.PutExtra(MovedToMainExtra, true);
                relaunch.AddFlags(ActivityFlags.NewTask | ActivityFlags.MultipleTask);

                var options = ActivityOptions.MakeBasic();
                options?.SetLaunchDisplayId(AndroidDisplay.DefaultDisplay);
                StartActivity(relaunch, options?.ToBundle());
                FinishAndRemoveTask();
                return;
            }

            Toast.MakeText(this, "PokéLog opened on the secondary display — running in single-screen mode.", ToastLength.Short)?.Show();
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        GetSecondaryHost()?.ResumeAfterActivityPause();
    }

    protected override void OnPause()
    {
        GetSecondaryHost()?.SuspendForActivityPause();
        base.OnPause();
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode == PickSaveRequestCode)
            AndroidSaveFilePicker.HandleActivityResult(this, resultCode, data);
        else if (requestCode == PickFolderRequestCode)
            AndroidSaveFolderStore.HandleActivityResult(this, resultCode, data);
    }

    private static AndroidSecondaryDisplayHost? GetSecondaryHost() =>
        IPlatformApplication.Current?.Services.GetService<AndroidSecondaryDisplayHost>();
}
