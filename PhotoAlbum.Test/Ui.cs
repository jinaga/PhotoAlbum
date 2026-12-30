using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Assisticant;
using PhotoAlbum.ViewModels;
namespace PhotoAlbum.Test;

/// <summary>One thread that owns the view models, as MAUI's main thread does.</summary>
internal sealed class Ui : SynchronizationContext, IUiThread
{
    public static readonly Ui Thread = new();
    private readonly BlockingCollection<Action> queue = [];
    private Ui() => new System.Threading.Thread(() => { SetSynchronizationContext(this); foreach (var a in queue.GetConsumingEnumerable()) a(); }) { IsBackground = true }.Start();
    [ModuleInitializer] internal static void Initialize() => UpdateScheduler.Initialize(Thread.Post);
    public void Post(Action action) => queue.Add(action);
    public override void Post(SendOrPostCallback d, object? state) => queue.Add(() => d(state));
    public static Task Run(Func<Task> test)
    {
        var done = new TaskCompletionSource();
        Thread.Post(async () => { try { await test(); done.SetResult(); } catch (Exception ex) { done.SetException(ex); } });
        return done.Task;
    }
}
