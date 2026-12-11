using MongoDB.Driver;
using NSubstitute;
using WasteBatteriesSubmitBackend.Utils.Mongo;

namespace WasteBatteriesSubmitBackend.Tests.Unit.Utils.Mongo;

public class UnitOfWorkTests
{
    [Fact]
    public async Task ExecuteAsync_WhenWorkReturns_CommitsThroughTheSessionAndReturnsTheResult()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var session = Substitute.For<IClientSessionHandle>();
        TransactionOptions? options = null;
        session.WithTransactionAsync(
                Arg.Any<Func<IClientSessionHandle, CancellationToken, Task<string>>>(),
                Arg.Any<TransactionOptions>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                options = call.Arg<TransactionOptions>();
                var work = call.Arg<Func<IClientSessionHandle, CancellationToken, Task<string>>>();
                return work(session, call.Arg<CancellationToken>());
            });
        var client = Substitute.For<IMongoClient>();
        client.StartSessionAsync(null, cancellationToken).Returns(session);
        var factory = Substitute.For<IMongoDbClientFactory>();
        factory.GetClient().Returns(client);

        var result = await new UnitOfWork(factory).ExecuteAsync(
            (transaction, token) =>
            {
                Assert.Same(session, transaction.Session);
                Assert.Equal(cancellationToken, token);
                return Task.FromResult("saved");
            },
            cancellationToken);

        Assert.Equal("saved", result);
        Assert.Equal(ReadConcern.Snapshot, options!.ReadConcern);
        Assert.Equal(ReadPreference.Primary, options.ReadPreference);
        Assert.Equal(WriteConcern.WMajority, options.WriteConcern);
        session.Received(1).Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_WhenWorkThrows_PropagatesTheExceptionAndDisposesTheSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var session = Substitute.For<IClientSessionHandle>();
        session.WithTransactionAsync(
                Arg.Any<Func<IClientSessionHandle, CancellationToken, Task<string>>>(),
                Arg.Any<TransactionOptions>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var work = call.Arg<Func<IClientSessionHandle, CancellationToken, Task<string>>>();
                return work(session, call.Arg<CancellationToken>());
            });
        var client = Substitute.For<IMongoClient>();
        client.StartSessionAsync(null, cancellationToken).Returns(session);
        var factory = Substitute.For<IMongoDbClientFactory>();
        factory.GetClient().Returns(client);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new UnitOfWork(factory).ExecuteAsync<string>(
                (_, _) => throw new InvalidOperationException("conflict"),
                cancellationToken));

        Assert.Equal("conflict", exception.Message);
        session.Received(1).Dispose();
    }
}
