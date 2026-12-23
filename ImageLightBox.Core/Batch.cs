namespace ImageLightBox.Core;

/// <summary>A file an action couldn't be done on, and why.</summary>
public sealed record BatchFailure(string Path, string Reason);

/// <param name="Done">What the action returned for each file it was done on.</param>
/// <param name="Gone">Files that something else had moved or deleted.</param>
/// <param name="Failures">Files the action failed on, which are still where they were.</param>
public sealed record BatchResult<T>(IReadOnlyList<T> Done, IReadOnlyList<string> Gone, IReadOnlyList<BatchFailure> Failures);

/// <summary>Does the same thing to many files, one after the other. Safe on any thread.</summary>
public static class Batch
{
    /// <summary>A file that fails or is gone doesn't stop the rest. Other exceptions than those files give are errors in the action, and do.</summary>
    /// <param name="progress">Gets the number of the file about to be worked on, from 1.</param>
    public static BatchResult<T> Run<T>(IReadOnlyList<string> paths, Func<string, T> action, IProgress<int>? progress = null)
    {
        var done = new List<T>();
        var gone = new List<string>();
        var failures = new List<BatchFailure>();
        for (var i = 0; i < paths.Count; i++)
        {
            progress?.Report(i + 1);
            try
            {
                done.Add(action(paths[i]));
            }
            catch (FileNotFoundException)
            {
                gone.Add(paths[i]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                failures.Add(new(paths[i], ex.Message));
            }
        }
        return new(done, gone, failures);
    }
}
