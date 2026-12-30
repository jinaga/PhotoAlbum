using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PhotoAlbum.Replicator;

namespace PhotoAlbum.ViewModels;

public partial class LoginViewModel(DemoReplicator replicator, INavigator navigator) : ObservableObject
{
    private UserSession? session;

    public IReadOnlyList<string> UserNames => DemoReplicator.UserNames;

    [ObservableProperty]
    public partial string? Error { get; set; }

    [RelayCommand]
    private async Task Login(string userName)
    {
        Error = null;
        try
        {
            await EndSession();
            session = await replicator.Login(userName);
            await navigator.ShowAlbums(session);
        }
        catch (Exception ex)
        {
            Error = FailureText.Describe(ex);
        }
    }

    /// <summary>Logs the last user out. The login screen calls this when it appears again.</summary>
    public async Task EndSession()
    {
        if (session is { } ended)
        {
            session = null;
            await ended.DisposeAsync();
        }
    }
}
