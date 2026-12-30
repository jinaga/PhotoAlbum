using PhotoAlbum.ViewModels;

namespace PhotoAlbum.App.Pages;

public partial class AlbumPage : ContentPage
{
    private readonly AlbumViewModel viewModel;

    public AlbumPage(AlbumViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    private async void OnAddPhoto(object? sender, EventArgs e)
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choose an image",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.MacCatalyst] = ["public.jpeg", "public.png", "org.webmproject.webp"]
                })
            });
            if (file == null) return;
            using var image = await file.OpenReadAsync();
            await viewModel.AddPhoto(image);
        }
        catch (Exception ex)
        {
            viewModel.Error = ex.Message;
        }
    }

    private async void OnRename(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("Rename album", "New name", initialValue: viewModel.Name);
        await viewModel.RenameCommand.ExecuteAsync(name);
    }
}
