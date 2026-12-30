using PhotoAlbum.ViewModels;

namespace PhotoAlbum.App.Pages;

public partial class AlbumsPage : ContentPage
{
    public AlbumsPage(AlbumsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
