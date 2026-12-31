# Photo Album

A Mac and Windows app, built with .NET MAUI, that shares photos among the members of an album. It
shows how [Jinaga.NET](https://github.com/jinaga/jinaga.net) stores images: a fact names an image by its
hash, the replicator keeps the bytes, and only the people who may read the fact may read the image.

## Run it

You need the .NET 10 SDK with the `maui` workload and Docker. On a Mac, you also need Xcode. Each
computer builds the app for itself: a Mac builds the Mac app, and Windows builds the Windows app.

On a Mac:

```bash
docker compose -f replicator/docker-compose.yml up -d --wait
dotnet build PhotoAlbum.App
open "PhotoAlbum.App/bin/Debug/net10.0-maccatalyst/maccatalyst-arm64/Photo Album.app"
```

On an Intel Mac, the last folder is `maccatalyst-x64`.

On Windows:

```powershell
docker compose -f replicator/docker-compose.yml up -d --wait
dotnet build PhotoAlbum.App
& "PhotoAlbum.App\bin\Debug\net10.0-windows10.0.19041.0\win-x64\PhotoAlbum.App.exe"
```

Then:

1. Choose **Alice**. Create an album, open it, add Ben, and add a photo.
2. Go back to the list of users and choose **Ben**. The album and its photo are there.
3. Go back again and choose **Carol**, who is not a member. The app remembers the albums opened on
   this computer, so Carol can try to open Alice's. The replicator refuses the image.

Alice, Ben and Carol are demo users with no passwords. The app signs their tokens with the key in
`replicator/authentication/demo.provider`, which is published here, so use it for nothing else.
The replicator listens only on this computer.

To stop the replicator, run `docker compose -f replicator/docker-compose.yml down`. Add `-v` to
delete the albums too.

## Find your way around

| Folder | What it holds |
|---|---|
| `PhotoAlbum.Core/Model` | The facts, the specifications, and the rules in `JinagaConfig` |
| `PhotoAlbum.Core/Replicator` | The demo login |
| `PhotoAlbum.Core/ViewModels` | What each screen does, with no reference to MAUI |
| `PhotoAlbum.App` | The screens |
| `PhotoAlbum.Test` | Tests of the rules, and of the view models against a real replicator |
| `replicator` | The replicator's container, policy and authentication provider |

### Fact model

The fact types and predecessor relationships in [`PhotoAlbum.Core/Model/Facts.cs`](PhotoAlbum.Core/Model/Facts.cs)
are shown below. Edges point from each fact back to the fact that identifies or predates it. The dashed
`prior` edge represents an `AlbumName` update: a new name points to the name that it replaces.

```mermaid
graph BT
    User
    Album
    AlbumName
    AlbumMember
    Photo

    Album -->|creator| User
    AlbumName -->|album| Album
    AlbumName -.->|prior| AlbumName
    AlbumMember -->|album| Album
    AlbumMember -->|member| User
    Photo -->|album| Album
```

After changing a rule, write the replicator's policy again and restart it:

```bash
dotnet tool restore
dotnet build PhotoAlbum.Core
dotnet jinaga print policy PhotoAlbum.Core/bin/Debug/net10.0/PhotoAlbum.Core.dll > replicator/policies/photo-album.policy
docker compose -f replicator/docker-compose.yml restart
```

### Showing lists without a flicker

Jinaga reads the facts on this computer first, and asks the replicator after that. `LiveList` in
`PhotoAlbum.Core/ViewModels` turns that into properties for a view:

| What is known | `Rows` | `IsLoading` | `IsEmpty` | `Failure` |
|---|---|---|---|---|
| Nothing yet | | | | |
| There is nothing here, and this list has not loaded before | | true | | |
| There is nothing here, and this list has loaded before | | | true | |
| There are rows, from here or from the replicator | shown | | | |
| The replicator answered, and there are none | | | true | |
| The replicator could not be asked | shown, if any | | | shown |

The view is blank in the first row, because rows usually follow in a few milliseconds. Each page
binds one element to each property, side by side.

## Test it

The live tests use a second replicator, so that they leave the demo's albums alone.

```bash
PHOTO_ALBUM_PORT=8098 docker compose -p photo-album-test -f replicator/docker-compose.yml up -d --wait
PHOTO_ALBUM_TEST_REPLICATOR=http://localhost:8098/jinaga dotnet test PhotoAlbum.Test
docker compose -p photo-album-test -f replicator/docker-compose.yml down -v
```

Without `PHOTO_ALBUM_TEST_REPLICATOR`, the live tests are skipped.

## Limits

- Facts are kept in memory, so the app needs the replicator to start.
- An image that has not been uploaded is kept in memory too, because Jinaga does not store it
  ([jinaga.net#459](https://github.com/jinaga/jinaga.net/issues/459)). If an upload fails, the
  photo shows a **Try again** button, which works until the app is closed.
