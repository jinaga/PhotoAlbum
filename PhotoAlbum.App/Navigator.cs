using PhotoAlbum.App.Pages;
using PhotoAlbum.Replicator;
using PhotoAlbum.ViewModels;

namespace PhotoAlbum.App;

public class UiThread : IUiThread
{
    public void Post(Action action) => MainThread.BeginInvokeOnMainThread(action);
}

public class Navigator(OpenedAlbums opened, IUiThread ui) : INavigator
{
    private NavigationPage? root;

    public NavigationPage Start(Page first)
    {
        root = new NavigationPage(first);
        // A page that is left for good stops listening to the replicator.
        root.Popped += (_, e) => (e.Page.BindingContext as IDisposable)?.Dispose();
        return root;
    }

    public Task ShowAlbums(UserSession session) =>
        root!.PushAsync(new AlbumsPage(new AlbumsViewModel(session, opened, this, ui)));

    public Task ShowAlbum(UserSession session, OpenedAlbum album) =>
        root!.PushAsync(new AlbumPage(new AlbumViewModel(session, album, ui)));
}
