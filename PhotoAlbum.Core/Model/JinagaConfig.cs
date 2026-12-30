using Jinaga;

namespace PhotoAlbum.Model;

/// <summary>
/// The rules of the application. Jinaga.Tool calls the methods without parameters to
/// write the replicator's policy, and the client is created with the content builder.
/// </summary>
public static class JinagaConfig
{
    public const long MaxImageBytes = 10485760;

    public static string Authorization() => AuthorizationRules.Describe(Authorization);
    public static string Distribution() => DistributionRules.Describe(Distribution);
    public static string Content() => ContentRules.Describe(Content);

    public static AuthorizationRules Authorization(AuthorizationRules r) => r
        .Any<User>()
        .Type<Album>(album => album.creator)
        .Type<AlbumName>(name => name.album.creator)
        .Type<AlbumMember>(membership => membership.album.creator)
        .Type<Photo>((photo, facts) =>
            from album in facts.OfType<Album>()
            where album == photo.album
            from user in album.MemberUsers
            select user);

    public static DistributionRules Distribution(DistributionRules r) => r
        .Share(AlbumSpecifications.AlbumsOfMember).With(user => user)
        .Share(AlbumSpecifications.Names).With(AlbumSpecifications.Members)
        .Share(AlbumSpecifications.Members).With(AlbumSpecifications.Members)
        .Share(AlbumSpecifications.Photos).With(AlbumSpecifications.Members);

    public static ContentRules Content(ContentRules r) => r
        .Type<Photo>(
            photo => photo.contentHash,
            MaxImageBytes,
            photo => photo.mediaType,
            ImageTypes.Jpeg, ImageTypes.Png, ImageTypes.WebP);
}
