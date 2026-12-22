using PokeLog.Android.Platforms.Android;
using PokeLog.Android.Services;
using PokeLog.Android.Views;
using PokeLog.DualScreen;
using PokeLog.Services;
using PokeLog.ViewModels;

namespace PokeLog.Android;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddSingleton<ISaveFilePicker, AndroidSaveFilePicker>();
        builder.Services.AddSingleton<ILocalSaveFolderStore, AndroidSaveFolderStore>();
        builder.Services.AddSingleton<IGoogleAuthBroker, AndroidGoogleAuthBroker>();
        builder.Services.AddSingleton<PokemonSaveService>();
        builder.Services.AddSingleton<LivingDexService>();
        builder.Services.AddSingleton(_ => new ProfileService(Path.Combine(FileSystem.AppDataDirectory, "profiles")));
        builder.Services.AddSingleton(_ => new GoogleDriveSyncService(FileSystem.AppDataDirectory));

        // Dual-screen handheld services (AYN Thor, Anbernic RG DDS, RG DS, or Phone single-screen)
        builder.Services.AddSingleton<SecondScreenMode>();
        builder.Services.AddSingleton<SecondScreenRoutes>();
        builder.Services.AddSingleton<AndroidSecondaryDisplayHost>();
        builder.Services.AddSingleton<ISecondaryDisplay>(sp => sp.GetRequiredService<AndroidSecondaryDisplayHost>());
        builder.Services.AddSingleton(sp =>
        {
            var mode = sp.GetRequiredService<SecondScreenMode>();
            return new DualScreenViewModel(
                sp.GetRequiredService<SecondScreenRoutes>(),
                sp.GetRequiredService<ISecondaryDisplay>(),
                initialPreference: mode.Preference,
                savePreference: pref => mode.Preference = pref);
        });

        builder.Services.AddSingleton<MainViewModel>();

        builder.Services.AddSingleton<ProfilePage>();
        builder.Services.AddSingleton<LivingDexPage>();
        builder.Services.AddSingleton<OverviewPage>();
        builder.Services.AddSingleton<PokedexPage>();
        builder.Services.AddSingleton<MilestonesPage>();

        // Transient: Android Presentation must build a fresh ContentPage after every dismiss/rebuild.
        builder.Services.AddTransient<SecondScreenPage>();
        builder.Services.AddSingleton<AppShell>();

        return builder.Build();
    }
}
