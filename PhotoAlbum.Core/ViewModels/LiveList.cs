using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jinaga;

namespace PhotoAlbum.ViewModels;

/// <summary>
/// The rows of a specification, and what the view should show while they arrive.
/// </summary>
/// <remarks>
/// <para>
/// Jinaga reads this computer's facts first, and only then asks the replicator. So a list starts
/// blank: every property here is false or null. It shows an indicator only once it knows that it
/// has nothing to show and has to ask. A list that starts by loading would flash the indicator
/// before rows that were here all along.
/// </para>
/// <para>
/// <see cref="Rows"/>, <see cref="IsEmpty"/>, <see cref="IsLoading"/> and <see cref="Failure"/>
/// are independent. Bind an element to each, side by side. Rows and a failure appear together
/// when a refresh fails. Do not use a collection's own empty view, which cannot tell an empty
/// answer from no answer yet.
/// </para>
/// <para>Use a list on the UI thread. The handlers it passes out may be called on any thread.</para>
/// </remarks>
public sealed partial class LiveList<TRow>(IUiThread ui, Comparison<TRow>? order = null)
    : ObservableObject, IDisposable
{
    private readonly TaskCompletionSource loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Func<Func<TRow, Action>, IObserver>? subscribe;
    private Attempt? current;
    // The attempt whose rows are on the screen. A retry fills its own list until it has an answer.
    private Attempt? shown;

    public ObservableCollection<TRow> Rows { get; } = [];

    /// <summary>Whether the rows are an answer, even if there are none.</summary>
    [ObservableProperty]
    public partial bool HasAnswer { get; private set; }

    /// <summary>
    /// Whether the replicator has answered. Before that, the rows may be only some of them: those
    /// that another list happened to bring here. That is enough to show, but not to conclude that
    /// something is missing.
    /// </summary>
    [ObservableProperty]
    public partial bool HasLoaded { get; private set; }

    /// <summary>Whether to show the empty state: there is an answer, and it has no rows.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>
    /// Whether to show an indicator, and the only signal for one. Never true alongside rows, nor
    /// during a retry.
    /// </summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the last attempt failed. A retry keeps it until that attempt ends.</summary>
    [ObservableProperty]
    public partial string? Failure { get; private set; }

    [ObservableProperty]
    public partial bool IsRetrying { get; private set; }

    /// <summary>Completes when the first attempt ends, whether or not it succeeds.</summary>
    public Task Loaded => loaded.Task;

    /// <param name="subscribe">
    /// Starts an observer. It is given a function that adds a row, and returns the function that
    /// removes that row, which is what a Jinaga handler returns.
    /// </param>
    public void Start(Func<Func<TRow, Action>, IObserver> subscribe)
    {
        if (this.subscribe != null) throw new InvalidOperationException("The list has already started.");
        this.subscribe = subscribe;
        _ = Run(current = new Attempt());
    }

    [RelayCommand]
    private void Retry()
    {
        if (Failure == null || IsRetrying || current == null) return;
        IsRetrying = true;
        current.Observer?.Stop();
        _ = Run(current = new Attempt());
    }

    public void Dispose()
    {
        current?.Observer?.Stop();
        current = null;
        loaded.TrySetResult();
    }

    private async Task Run(Attempt attempt)
    {
        Exception? failure = null;
        try
        {
            attempt.Observer = subscribe!(row => Add(attempt, row));
            // Completes when the rows on this computer have been delivered, and says whether this
            // list has been loaded here before. If it has, then having no rows is an answer.
            var isKnown = await attempt.Observer.Cached.ConfigureAwait(false);
            Post(attempt, () =>
            {
                if (isKnown || attempt.Rows.Count > 0) Show(attempt);
                else IsLoading = !HasAnswer && !IsRetrying;
            });
            await attempt.Observer.Loaded.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            failure = ex;
        }
        Post(attempt, () =>
        {
            attempt.HasEnded = true;
            // After a failure, rows from this computer are still worth showing. No rows are not
            // an answer.
            if (failure == null || attempt.Rows.Count > 0) Show(attempt);
            IsLoading = false;
            IsRetrying = false;
            HasLoaded |= failure == null;
            Failure = failure == null ? null : FailureText.Describe(failure);
            loaded.TrySetResult();
        });
    }

    private Action Add(Attempt attempt, TRow row)
    {
        Post(attempt, () =>
        {
            attempt.Rows.Add(row);
            if (shown == attempt) Insert(row);
            // The first attempt failed with nothing to show, and now there is something.
            else if (attempt.HasEnded) Show(attempt);
            IsEmpty = HasAnswer && Rows.Count == 0;
        });
        return () => Post(attempt, () =>
        {
            attempt.Rows.Remove(row);
            if (shown == attempt) Rows.Remove(row);
            IsEmpty = HasAnswer && Rows.Count == 0;
        });
    }

    private void Show(Attempt attempt)
    {
        if (shown != attempt)
        {
            shown = attempt;
            Rows.Clear();
            foreach (var row in attempt.Rows) Insert(row);
        }
        IsLoading = false;
        HasAnswer = true;
        IsEmpty = Rows.Count == 0;
    }

    private void Insert(TRow row)
    {
        if (order == null) Rows.Add(row);
        else Rows.InsertSorted(row, order);
    }

    // An attempt that was replaced or closed has nothing more to say.
    private void Post(Attempt attempt, Action action) => ui.Post(() =>
    {
        if (attempt == current) action();
    });

    private sealed class Attempt
    {
        public List<TRow> Rows { get; } = [];
        public IObserver? Observer { get; set; }
        public bool HasEnded { get; set; }
    }
}
