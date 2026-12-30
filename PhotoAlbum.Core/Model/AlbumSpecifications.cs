using Jinaga;
using Jinaga.Observers;
using Jinaga.Patterns;

namespace PhotoAlbum.Model;

public record AlbumRow(Album album, IObservableCollection<AlbumName> names);

/// <summary>
/// What each screen reads. The policy shares each of these with the users who may see it.
/// </summary>
public static class AlbumSpecifications
{
    public static readonly Specification<User, AlbumRow> AlbumsOfMember =
        Given<User>.Match((user, facts) =>
            from membership in facts.OfType<AlbumMember>()
            where membership.member == user
            from album in facts.OfType<Album>()
            where album == membership.album
            select new AlbumRow(
                album,
                facts.Observable(
                    facts.OfType<AlbumName>(name => name.album == album)
                        .WhereCurrent(next => next.prior))));

    public static readonly Specification<Album, AlbumName> Names =
        Given<Album>.Match((album, facts) =>
            facts.OfType<AlbumName>(name => name.album == album)
                .WhereCurrent(next => next.prior));

    public static readonly Specification<Album, User> Members =
        Given<Album>.Match(album => album.MemberUsers);

    /// <summary>
    /// Also the proof that a member sends to read an image: it leads from the album to the photo.
    /// </summary>
    public static readonly Specification<Album, Photo> Photos =
        Given<Album>.Match((album, facts) =>
            from photo in facts.OfType<Photo>()
            where photo.album == album
            select photo);
}
