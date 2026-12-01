using VirGo.Application.Common;

namespace VirGo.UnitTests;

/// <summary>Spec 103: reglas de <see cref="PageRequest"/> y <see cref="PagedList{T}"/>.</summary>
public sealed class PagingTests
{
    [Theory]
    [InlineData(1, 20, 0, 21)]
    [InlineData(3, 20, 40, 21)]
    [InlineData(500, 100, 49_900, 101)]
    public void SkipAndFetchFollowThePage(int number, int size, int skip, int fetch)
    {
        var page = new PageRequest(number, size);

        Assert.Equal(skip, page.Skip);
        Assert.Equal(fetch, page.Fetch);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(501, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void OutOfRangePagesAreRejected(int number, int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRequest(number, size));
    }

    [Fact]
    public void FirstPageKeepsTodaysLimit()
    {
        Assert.Equal(1, PageRequest.First.Number);
        Assert.Equal(100, PageRequest.First.Size);
    }

    [Fact]
    public void ExtraItemMeansThereIsAnotherPage()
    {
        var page = new PageRequest(1, 2);

        var list = PagedList.From([1, 2, 3], page);

        Assert.Equal([1, 2], list.Items);
        Assert.True(list.HasMore);
    }

    [Fact]
    public void NoExtraItemMeansLastPage()
    {
        var page = new PageRequest(2, 2);

        var list = PagedList.From([5], page);

        Assert.Equal([5], list.Items);
        Assert.False(list.HasMore);
    }

    [Fact]
    public void DifferentPagesHaveDifferentKeys()
    {
        Assert.NotEqual(new PageRequest(1, 20).Key, new PageRequest(2, 20).Key);
        Assert.NotEqual(new PageRequest(1, 20).Key, new PageRequest(1, 21).Key);
    }
}
