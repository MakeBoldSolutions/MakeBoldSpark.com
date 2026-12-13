using MakeBoldSpark.Api.Features.ArrowSparkReactions;

namespace MakeBoldSpark.Api.Tests.Features.ArrowSparkReactions;

[TestClass]
public class BoundedRequestBodyTests
{
    [TestMethod]
    public async Task Reader_StopsAtLimitPlusOneWithoutBufferingTheWholeStream()
    {
        using var stream = new MemoryStream(new byte[1024 * 1024]);
        Assert.IsNull(await BoundedRequestBody.ReadAsync(stream, 1024, CancellationToken.None));
        Assert.AreEqual(1025L, stream.Position);
    }
}
