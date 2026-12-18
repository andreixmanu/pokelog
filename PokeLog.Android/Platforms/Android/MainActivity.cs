using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using PokeLog.Android.Services;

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
        | ConfigChanges.Density)]
public sealed class MainActivity : MauiAppCompatActivity
{
    internal const int PickSaveRequestCode = 4091;

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode == PickSaveRequestCode)
            AndroidSaveFilePicker.HandleActivityResult(this, resultCode, data);
    }
}
