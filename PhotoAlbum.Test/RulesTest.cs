using System.Collections.Immutable;
using Jinaga;
using Jinaga.Authorization;
using Jinaga.UnitTest;
using PhotoAlbum.Model;

namespace PhotoAlbum.Test;

/// <summary>
/// Who may create each fact, and what each specification returns. JinagaTest does not enforce
/// distribution rules (jinaga/jinaga.net#210), so LiveTest covers who may read.
/// </summary>
public class RulesTest
{
    private static readonly User Alice = new("alice");
    private static readonly User Ben = new("ben");
    private static readonly User Carol = new("carol");
    private static readonly Album Album = new(Alice, "album");
    private static readonly AlbumName Name = new(Album, "Hiking", []);
    private static readonly Photo Photo = new(Album, "hash", ImageTypes.Png, DateTime.UnixEpoch);
    private static readonly object[] Known =
        [Album, Name, new AlbumMember(Album, Alice), new AlbumMember(Album, Ben), Photo];

    private static JinagaClient As(User user) => JinagaTest.Create(options =>
    {
        options.User = user;
        options.Authorization = JinagaConfig.Authorization;
        options.InitialState = Known.ToImmutableList();
    });

    private static Photo Another => new(Album, "another", ImageTypes.Png, DateTime.UnixEpoch);

    [Fact]
    public async Task AMemberCanAddAPhoto() => await As(Ben).Fact(Another);

    [Fact]
    public async Task AnOutsiderCannotAddAPhoto() =>
        await Assert.ThrowsAsync<AuthorizationException>(() => As(Carol).Fact(Another));

    [Fact]
    public async Task TheCreatorCanAddAMember() => await As(Alice).Fact(new AlbumMember(Album, Carol));

    [Fact]
    public async Task AMemberCannotAddAMember() =>
        await Assert.ThrowsAsync<AuthorizationException>(() => As(Ben).Fact(new AlbumMember(Album, Carol)));

    [Fact]
    public async Task TheCreatorCanRename() => await As(Alice).Fact(new AlbumName(Album, "Walks", [Name]));

    [Fact]
    public async Task AMemberCannotRename() =>
        await Assert.ThrowsAsync<AuthorizationException>(() => As(Ben).Fact(new AlbumName(Album, "Walks", [Name])));

    [Fact]
    public async Task TheSpecificationsFindTheAlbum()
    {
        var j = As(Ben);
        var row = Assert.Single(await j.Query(AlbumSpecifications.AlbumsOfMember, Ben));
        Assert.Equal(["Hiking"], row.names.Select(name => name.value));
        Assert.Single(await j.Query(AlbumSpecifications.Names, Album));
        Assert.Equal(2, (await j.Query(AlbumSpecifications.Members, Album)).Count);
        Assert.Equal(Photo, Assert.Single(await j.Query(AlbumSpecifications.Photos, Album)));
    }
}
