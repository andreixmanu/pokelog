using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Widget;
using PokeLog.Android.Platforms.Android;
using PokeLog.Android.Services;
using PokeLog.ViewModels;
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
public sealed class MainActivity : MauiAppCompatActivity
{
    internal const int PickSaveRequestCode = 4091;
    private const string MovedToMainExtra = "pokelog.moved-to-main-screen";
    private bool _hasPaused;
    private bool _skipNextResumeScan;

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
                try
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
                catch
                {
                    // Fall through to single-screen mode if ROM restricts SetLaunchDisplayId.
                }
            }

            Toast.MakeText(this, "PokéLog opened on the secondary display — running in single-screen mode.", ToastLength.Short)?.Show();
        }
    }

    protected override void OnResume()
    {
        base.OnResume();
        if (IsFinishing || IsDestroyed)
            return;

        GetSecondaryHost()?.ResumeAfterActivityPause();
        if (_hasPaused)
        {
            _hasPaused = false;
            if (_skipNextResumeScan)
            {
                _skipNextResumeScan = false;
                return;
            }

            var vm = IPlatformApplication.Current?.Services.GetService<MainViewModel>();
            if (vm is not null)
                _ = vm.ScanForUpdatesAsync(silentIfNone: true);
        }
    }

    protected override void OnPause()
    {
        _hasPaused = true;
        GetSecondaryHost()?.SuspendForActivityPause();
        base.OnPause();
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode == PickSaveRequestCode)
        {
            _skipNextResumeScan = true;
            AndroidSaveFilePicker.HandleActivityResult(this, resultCode, data);
        }
    }

    protected override void OnDestroy()
    {
        AndroidSaveFilePicker.CancelPendingPick();
        base.OnDestroy();
    }

    private static AndroidSecondaryDisplayHost? GetSecondaryHost() =>
        IPlatformApplication.Current?.Services.GetService<AndroidSecondaryDisplayHost>();
}
