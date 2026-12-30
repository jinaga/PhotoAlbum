using PhotoAlbum.ViewModels;

namespace PhotoAlbum.App.Pages;

public partial class AlbumsPage : ContentPage
{
    private readonly AlbumsViewModel viewModel;

    public AlbumsPage(AlbumsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.RefreshOtherAlbums();
    }
}
