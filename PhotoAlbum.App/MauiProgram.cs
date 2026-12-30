using PhotoAlbum.Replicator;
using PhotoAlbum.ViewModels;

namespace PhotoAlbum.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Must queue, even on the main thread, so that a change is stored before anybody reads it.
        Assisticant.UpdateScheduler.Initialize(action =>
            Application.Current!.Dispatcher.DispatchDelayed(TimeSpan.Zero, action));

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton(new DemoReplicator(DemoReplicator.DefaultEndpoint));
        builder.Services.AddSingleton<OpenedAlbums>();
        builder.Services.AddSingleton<IUiThread, UiThread>();
        builder.Services.AddSingleton<Navigator>();
        builder.Services.AddSingleton<INavigator>(services => services.GetRequiredService<Navigator>());
        builder.Services.AddSingleton<LoginViewModel>();

        return builder.Build();
    }
}
