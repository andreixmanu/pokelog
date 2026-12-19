using Microsoft.Maui.Storage;
using PokeLog.DualScreen;

namespace PokeLog.Android.Services;

/// <summary>
/// Persists the user's Phone (Single-Screen) vs. Handheld (Dual-Screen) mode preference
/// and holds a session-level circuit breaker if the Android Presentation API ever fails.
/// </summary>
public sealed class SecondScreenMode
{
    private const string PreferenceKey = "pokelog_display_mode_pref";

    public DisplayModePreference Preference
    {
        get
        {
            int raw = Preferences.Default.Get(PreferenceKey, (int)DisplayModePreference.Auto);
            return Enum.IsDefined(typeof(DisplayModePreference), raw)
                ? (DisplayModePreference)raw
                : DisplayModePreference.Auto;
        }
        set => Preferences.Default.Set(PreferenceKey, (int)value);
    }

    /// <summary>
    /// Tripped if Presentation.Show() throws a WindowManager / display token exception so
    /// the app gracefully degrades to single-screen mode without crashing for the rest of the session.
    /// </summary>
    public bool DisabledThisSession { get; set; }

    public bool WantsDualScreen(bool hardwareAvailable) =>
        !DisabledThisSession && Preference switch
        {
            DisplayModePreference.SingleScreen => false,
            DisplayModePreference.DualScreen => true,
            _ => hardwareAvailable,
        };
}
