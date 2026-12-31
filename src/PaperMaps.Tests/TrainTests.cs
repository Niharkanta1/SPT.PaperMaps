using Xunit;

namespace PaperMaps.Tests;

public sealed class TrainTests
{
    private static readonly float[] Starts = [0, 1, 120, 540, 560, 700];

    [Theory]
    [InlineData(-300, TrainStep.Awaited, 420)]
    [InlineData(0, TrainStep.Arriving, 120)]
    [InlineData(119.5, TrainStep.Arriving, 1)]
    [InlineData(120, TrainStep.Standing, 420)]
    [InlineData(545, TrainStep.Leaving, 0)]
    [InlineData(650, TrainStep.Leaving, 0)]
    [InlineData(700, TrainStep.Away, 0)]
    public void The_timetable_tells_what_the_train_does(double since, TrainStep step, int seconds) =>
        Assert.Equal(new TrainTimes(step, seconds), TrainTimes.Of(since, Starts));

    [Fact]
    public void Without_a_timetable_there_is_no_train() => Assert.Equal(TrainStep.Away, TrainTimes.Of(10, []).Step);

    [Theory]
    [InlineData(420, "7:00")]
    [InlineData(361, "7:00")]
    [InlineData(61, "2:00")]
    [InlineData(60, "1:00")]
    [InlineData(41, "0:50")]
    [InlineData(3, "0:10")]
    public void The_sign_changes_rarely(int seconds, string text) => Assert.Equal(text, TrainTimes.Rough(seconds));
}
