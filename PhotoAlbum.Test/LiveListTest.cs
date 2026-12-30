using Jinaga;
using PhotoAlbum.ViewModels;

namespace PhotoAlbum.Test;

public class LiveListTest
{
    /// <summary>An observer that does what the test says, when the test says it.</summary>
    private sealed class Script : IObserver
    {
        private readonly TaskCompletionSource<bool> cached = new();
        private readonly TaskCompletionSource loaded = new();
        public required Func<string, Action> Add { get; init; }
        public bool Stopped { get; private set; }
        public Task<bool> Cached => cached.Task;
        public Task Loaded => loaded.Task;
        public Task Refresh(CancellationToken? cancellationToken = null) => Task.CompletedTask;
        public void Stop() => Stopped = true;
        public void ReadLocal(bool loadedBefore = false) => Finish(() => cached.SetResult(loadedBefore));
        public void FinishLoading() => Finish(loaded.SetResult);
        public void Fail() => Finish(() => loaded.SetException(new InvalidOperationException("offline")));

        // Under xUnit's context, what awaits the task would run later, on another thread.
        private static void Finish(Action complete)
        {
            using var updates = new Updates();
            var context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try { complete(); }
            finally { SynchronizationContext.SetSynchronizationContext(context); }
        }
    }

    /// <summary>Delivers this thread's notifications at the end of a step, as a UI thread would.</summary>
    private sealed class Updates : IDisposable
    {
        private readonly Assisticant.UpdateScheduler? scheduler = Assisticant.UpdateScheduler.Begin();
        public void Dispose() { if (scheduler != null) foreach (var update in scheduler.End().ToList()) update(); }
    }

    private sealed class Now : IUiThread { public void Post(Action action) => action(); }

    private readonly LiveList<string> list = new(new Now(), string.Compare);
    private readonly List<Script> attempts = [];
    private readonly List<string> screens = [];

    public LiveListTest()
    {
        list.PropertyChanged += (_, _) => screens.Add(Screen);
        _ = Screen; // A binding reads each property once, and is told of changes after that.
        list.Start(add =>
        {
            attempts.Add(new Script { Add = row =>
            {
                using var updates = new Updates();
                var remove = add(row);
                return () => { using var removal = new Updates(); remove(); };
            } });
            return attempts[^1];
        });
    }

    private void Retry() { using var updates = new Updates(); list.RetryCommand.Execute(null); }
    private Script Latest => attempts[^1];

    /// <summary>What a view shows that has one element for each property.</summary>
    private string Screen => string.Join("+", new[]
    {
        list.IsLoading ? "indicator" : null,
        list.IsEmpty ? "empty" : null,
        list.Rows.Count > 0 ? string.Join(",", list.Rows) : null,
        list.Failure != null ? list.IsRetrying ? "retrying" : "failure" : null
    }.Where(part => part != null).DefaultIfEmpty("blank"));

    [Fact]
    public void StartsBlank() => Assert.Equal("blank", Screen);

    [Fact]
    public void LocalRowsAppearWithoutAnIndicator()
    {
        Latest.Add("b");
        Latest.Add("a");
        Assert.Equal("blank", Screen);
        Latest.ReadLocal();
        Assert.Equal("a,b", Screen);
        Assert.False(list.HasLoaded);
        Latest.FinishLoading();
        Assert.Equal("a,b", Screen);
        Assert.True(list.HasLoaded);
        Assert.DoesNotContain(screens, screen => screen.Contains("indicator") || screen.Contains("empty"));
    }

    [Fact]
    public void ShowsTheIndicatorOnlyWhenItHasToAsk()
    {
        Latest.ReadLocal();
        Assert.Equal("indicator", Screen);
        Latest.Add("a");
        Latest.FinishLoading();
        Assert.Equal("a", Screen);
        Assert.DoesNotContain(screens, screen => screen.Contains("empty"));
    }

    [Fact]
    public void AnEmptyAnswerIsShownOnlyOnceItIsOne()
    {
        Latest.ReadLocal();
        Assert.Equal("indicator", Screen);
        Latest.FinishLoading();
        Assert.Equal("empty", Screen);
        var remove = Latest.Add("a");
        Assert.Equal("a", Screen);
        remove();
        Assert.Equal("empty", Screen);
    }

    [Fact]
    public void AListThatWasEmptyBeforeIsShownWithoutAnIndicator()
    {
        Latest.ReadLocal(loadedBefore: true);
        Assert.Equal("empty", Screen);
        Assert.False(list.HasLoaded);
        Latest.FinishLoading();
        Assert.Equal("empty", Screen);
        Assert.DoesNotContain(screens, screen => screen.Contains("indicator"));
    }

    [Fact]
    public void AFirstFailureIsNotAnEmptyAnswer()
    {
        Latest.ReadLocal();
        Latest.Fail();
        Assert.Equal("failure", Screen);
        Assert.True(list.Loaded.IsCompletedSuccessfully);
        // Something the user adds while offline is still shown.
        Latest.Add("a");
        Assert.Equal("a+failure", Screen);
    }

    [Fact]
    public void AFailedRefreshKeepsTheRows()
    {
        Latest.Add("a");
        Latest.ReadLocal();
        Latest.Fail();
        Assert.Equal("a+failure", Screen);
        Assert.False(list.HasLoaded);
    }

    [Fact]
    public void ARetryChangesNothingUntilItEnds()
    {
        Latest.Add("a");
        Latest.ReadLocal();
        Latest.Fail();
        var first = Latest;
        screens.Clear();

        Retry();
        Assert.True(first.Stopped);
        Assert.Equal("a+retrying", Screen);
        Retry();
        Assert.Equal(2, attempts.Count);

        Latest.Add("a");
        Latest.ReadLocal();
        Latest.Add("b");
        Latest.FinishLoading();
        Assert.Equal("a,b", Screen);
        Assert.DoesNotContain(screens, screen => screen.Contains("indicator") || screen.Contains("empty"));
    }

    [Fact]
    public void ARetryWithNothingToShowKeepsTheFailureInsteadOfAnIndicator()
    {
        Latest.ReadLocal();
        Latest.Fail();
        Retry();
        Latest.ReadLocal();
        Assert.Equal("retrying", Screen);
        Latest.Fail();
        Assert.Equal("failure", Screen);
        Retry();
        Latest.ReadLocal();
        Latest.FinishLoading();
        Assert.Equal("empty", Screen);
    }

    [Fact]
    public void AClosedListIgnoresWhatArrivesLater()
    {
        list.Dispose();
        Assert.True(Latest.Stopped);
        Latest.Add("a");
        Latest.ReadLocal();
        Latest.FinishLoading();
        Assert.Equal("blank", Screen);
        Assert.True(list.Loaded.IsCompleted);
    }
}
