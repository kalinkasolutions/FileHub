using FileHub.BusinessLogic.Audio;

namespace FileHub.IntegrationTests;

public sealed class NaturalOrderTests
{
    [Theory]
    [InlineData("Chapter 2.mp3", "Chapter 10.mp3")]
    [InlineData("chapter 2.mp3", "Chapter 3.mp3")]
    [InlineData("ch_09.mp3", "ch_10.mp3")]
    [InlineData("CD1/Track 12.mp3", "CD2/Track 01.mp3")]
    [InlineData("Part 1.mp3", "Part 1a.mp3")]
    [InlineData("track 7.mp3", "track 007a.mp3")]
    public void The_first_comes_before_the_second(string first, string second)
    {
        Assert.True(NaturalOrder.Instance.Compare(first, second) < 0);
        Assert.True(NaturalOrder.Instance.Compare(second, first) > 0);
    }

    [Fact]
    public void Names_that_differ_only_in_case_are_equal()
    {
        Assert.Equal(0, NaturalOrder.Instance.Compare("Chapter 1.MP3", "chapter 1.mp3"));
    }

    [Fact]
    public void A_number_longer_than_any_integer_still_orders_by_value()
    {
        Assert.True(NaturalOrder.Instance.Compare("99999999999999999999999", "100000000000000000000000") < 0);
    }
}
