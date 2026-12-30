using Assisticant.Collections;
using Assisticant.Fields;
using Jinaga;

namespace PhotoAlbum.ViewModels;

/// <summary>
/// The rows of a specification, and what the view should show while they arrive.
/// </summary>
[NotifyPropertyChanged]
public sealed partial class LiveList<TRow>(IUiThread ui, Comparison<TRow>? order = null) : IDisposable
{
    private readonly TaskCompletionSource loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Func<Func<TRow, Action>, IObserver>? subscribe;
    private readonly Observable<Attempt?> current = new();
    // What a retry leaves on the screen until it has an answer of its own.
    private readonly Observable<Attempt?> previous = new();

    private Attempt? Shown => current.Value is { HasAnswer: true } ? current.Value : previous.Value;

    [Computed] private IEnumerable<TRow> ComputeRows() =>
        order == null ? Shown?.Rows ?? [] : (Shown?.Rows ?? []).Order(Comparer<TRow>.Create(order));
    [Computed] private bool ComputeHasAnswer() => Shown != null;
    [Computed] private bool ComputeHasLoaded() => current.Value is { HasEnded: true, Failure: null };
    [Computed] private bool ComputeIsEmpty() => Shown is { Rows.Count: 0 };
    [Computed] private bool ComputeIsLoading() =>
        !HasAnswer && !IsRetrying && current.Value is { HasRead: true, HasEnded: false };
    [Computed] private bool ComputeIsRetrying() => current.Value is { IsRetry: true, HasEnded: false };
    [Computed] private string? ComputeFailure() => current.Value?.Failure;

    /// <summary>Completes when the first attempt ends, whether or not it succeeds.</summary>
    public Task Loaded => loaded.Task;

    public void Start(Func<Func<TRow, Action>, IObserver> subscribe)
    {
        if (this.subscribe != null) throw new InvalidOperationException("The list has already started.");
        this.subscribe = subscribe;
        Begin(new Attempt());
    }

    [Command]
    private void Retry()
    {
        if (Failure == null || IsRetrying) return;
        current.Value!.Observer?.Stop();
        previous.Value = Shown;
        Begin(new Attempt { IsRetry = true, Failure = Failure });
    }

    public void Dispose()
    {
        current.Value?.Observer?.Stop();
        current.Value = null;
        loaded.TrySetResult();
    }

    private void Begin(Attempt attempt)
    {
        current.Value = attempt;
        _ = Run(attempt);
    }

    private async Task Run(Attempt attempt)
    {
        Exception? failure = null;
        try
        {
            attempt.Observer = subscribe!(row => Add(attempt, row));
            var isKnown = await attempt.Observer.Cached.ConfigureAwait(false);
            Post(attempt, () => { attempt.IsKnown = isKnown; attempt.HasRead = true; });
            await attempt.Observer.Loaded.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            failure = ex;
        }
        Post(attempt, () =>
        {
            attempt.Failure = failure == null ? null : FailureText.Describe(failure);
            attempt.HasEnded = true;
            loaded.TrySetResult();
        });
    }

    private Action Add(Attempt attempt, TRow row)
    {
        Post(attempt, () => attempt.Rows.Add(row));
        return () => Post(attempt, () => attempt.Rows.Remove(row));
    }

    // An attempt that was replaced or closed has nothing more to say.
    private void Post(Attempt attempt, Action action) => ui.Post(() =>
    {
        if (attempt == current.Value) action();
    });

    private sealed partial class Attempt
    {
        public ObservableList<TRow> Rows { get; } = [];
        public IObserver? Observer { get; set; }
        public bool IsRetry { get; init; }
        [Observable] public partial bool IsKnown { get; set; }
        [Observable] public partial bool HasRead { get; set; }
        [Observable] public partial bool HasEnded { get; set; }
        [Observable] public partial string? Failure { get; set; }

        public bool HasAnswer => HasEnded
            ? Failure == null || Rows.Count > 0
            : HasRead && (IsKnown || Rows.Count > 0);
    }
}
