using Jinaga;
using Jinaga.Extensions;

namespace PhotoAlbum.Model;

[FactType("Photos.Album")]
public record Album(User creator, string identifier)
{
    public IQueryable<User> MemberUsers => Relation.Define(facts =>
        from membership in facts.OfType<AlbumMember>()
        where membership.album == this
        from user in facts.OfType<User>()
        where user == membership.member
        select user);
}

[FactType("Photos.Album.Name")]
public record AlbumName(Album album, string value, AlbumName[] prior);

[FactType("Photos.Album.Member")]
public record AlbumMember(Album album, User member);

/// <summary>
/// Names an image by its content hash. The image itself is uploaded separately.
/// </summary>
[FactType("Photos.Photo")]
public record Photo(Album album, string contentHash, string mediaType, DateTime createdAt);
