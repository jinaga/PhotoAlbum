using PhotoAlbum.App.Pages;
using PhotoAlbum.ViewModels;

namespace PhotoAlbum.App;

public partial class App : Application
{
    private readonly Navigator navigator;
    private readonly LoginViewModel login;

    public App(Navigator navigator, LoginViewModel login)
    {
        InitializeComponent();
        this.navigator = navigator;
        this.login = login;
    }

    // The page is made here, not injected, because it uses styles that InitializeComponent loads.
    protected override Window CreateWindow(IActivationState? activationState) =>
        new(navigator.Start(new LoginPage(login))) { Title = "Photo Album", Width = 1000, Height = 720 };
}
