using ImageLightBox.Core;

namespace ImageLightBox.Tests;

public sealed class BatchTests
{
    private sealed class Steps : List<int>, IProgress<int>
    {
        public void Report(int value) => Add(value);
    }

    [Fact]
    public void One_bad_file_does_not_stop_the_rest()
    {
        var steps = new Steps();

        var result = Batch.Run(["a", "gone", "locked", "denied", "cancelled", "b"], path => path switch
        {
            "gone" => throw new FileNotFoundException(),
            "locked" => throw new IOException("In use."),
            "denied" => throw new UnauthorizedAccessException("No access."),
            "cancelled" => throw new OperationCanceledException("Cancelled."),
            _ => path + "!",
        }, steps);

        Assert.Equal(["a!", "b!"], result.Done);
        Assert.Equal(["gone"], result.Gone);
        Assert.Equal([new("locked", "In use."), new("denied", "No access."), new("cancelled", "Cancelled.")], result.Failures);
        Assert.Equal([1, 2, 3, 4, 5, 6], steps);
    }

    [Fact]
    public void A_missing_folder_is_a_failure_as_the_drive_may_be_unplugged() =>
        Assert.Single(Batch.Run<string>(["a"], _ => throw new DirectoryNotFoundException("No such folder.")).Failures);

    [Fact]
    public void An_error_in_the_action_itself_is_not_hidden() =>
        Assert.Throws<InvalidOperationException>(() => Batch.Run<string>(["a"], _ => throw new InvalidOperationException()));
}
