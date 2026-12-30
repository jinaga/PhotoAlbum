using System.Net.Http;
using Jinaga.Http;

namespace PhotoAlbum.ViewModels;

internal static class FailureText
{
    public static string Describe(Exception exception) => exception switch
    {
        ContentRefusedException refusal => $"The replicator refused this request ({refusal.Code}).",
        HttpRequestException => "The replicator cannot be reached. Is it running?",
        _ => exception.Message
    };
}
