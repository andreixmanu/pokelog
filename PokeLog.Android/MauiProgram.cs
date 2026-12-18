using PokeLog.Android.Services;
using PokeLog.Android.Views;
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
        builder.Services.AddSingleton<PokemonSaveService>();
        builder.Services.AddSingleton<LivingDexService>();
        builder.Services.AddSingleton(_ => new ProfileService(Path.Combine(FileSystem.AppDataDirectory, "profiles")));
        builder.Services.AddSingleton<MainViewModel>();

        builder.Services.AddSingleton<ProfilePage>();
        builder.Services.AddSingleton<LivingDexPage>();
        builder.Services.AddSingleton<OverviewPage>();
        builder.Services.AddSingleton<PokedexPage>();
        builder.Services.AddSingleton<MilestonesPage>();
        builder.Services.AddSingleton<AppShell>();

        return builder.Build();
    }
}
