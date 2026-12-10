using System.Reflection;
using S1API.Networking;

namespace S1API.Tests.Networking;

public sealed class ModChannelTests : IDisposable
{
    private readonly List<string> _log = new();

    public ModChannelTests()
    {
        ModChannel.ResetForTesting();
        ModChannel.LogSinkForTesting = _log.Add;
    }

    public void Dispose()
    {
        ModChannel.ResetForTesting();
        ModChannel.LogSinkForTesting = null;
    }

    [Fact]
    public void GetReturnsOneChannelPerId()
    {
        Assert.Same(ModChannel.Get("doodesch.chassis"), ModChannel.Get("doodesch.chassis"));
        Assert.NotSame(ModChannel.Get("doodesch.chassis"), ModChannel.Get("doodesch.rollin"));
        Assert.Equal("doodesch.rollin", ModChannel.Get("doodesch.rollin").Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void GetRejectsEmptyIds(string? id)
    {
        Assert.Throws<ArgumentException>(() => ModChannel.Get(id!));
    }

    [Fact]
    public void ChannelIdsMayContainAnyCharacter()
    {
        Assert.Equal("a|b c", ModChannel.Get("a|b c").Id);
    }

    [Fact]
    public void MaxPayloadCharsIsAStaticReadonlyFieldNotAConstant()
    {
        FieldInfo? field = typeof(ModChannel).GetField(nameof(ModChannel.MaxPayloadChars), BindingFlags.Public | BindingFlags.Static);

        Assert.NotNull(field);
        Assert.True(field!.IsInitOnly);
        Assert.False(field.IsLiteral);
        Assert.Equal(60000, ModChannel.MaxPayloadChars);
    }

    [Theory]
    [InlineData("S1API.Internal.Networking.ModChannelFrame")]
    [InlineData("S1API.Internal.Patches.ModChannelPatches")]
    [InlineData("S1API.Internal.Patches.ModChannelServerReaderPatch")]
    [InlineData("S1API.Internal.Patches.ModChannelSendLogicPatch")]
    [InlineData("S1API.Internal.Patches.ModChannelReceiveLogicPatch")]
    public void TheQuestStateTransportIsGone(string typeName)
    {
        Assert.Null(typeof(ModChannel).Assembly.GetType(typeName));
    }

    [Fact]
    public void AThrowingHandlerDoesNotStopTheOthers()
    {
        ModChannel channel = ModChannel.Get("mod.a");
        var got = new List<string>();
        channel.OnClientReceive += _ => throw new InvalidOperationException("boom");
        channel.OnClientReceive += payload => got.Add(payload);
        channel.OnServerReceive += (_, _) => throw new InvalidOperationException("boom");
        channel.OnServerReceive += (sender, payload) => got.Add("server:" + payload + ":" + (sender == null));

        channel.DeliverToClient("hello");
        channel.DeliverToServer(null, "hi");

        Assert.Equal(new[] { "hello", "server:hi:True" }, got);
        Assert.Contains(_log, line => line.StartsWith("error: Channel 'mod.a': OnClientReceive handler of S1API.Tests threw"));
        Assert.Contains(_log, line => line.StartsWith("error: Channel 'mod.a': OnServerReceive handler of S1API.Tests threw"));
    }

    [Fact]
    public void ReceivedMessagesReachOnlyTheirChannel()
    {
        var a = new List<string>();
        var b = new List<string>();
        ModChannel.Get("mod.a").OnClientReceive += a.Add;
        ModChannel.Get("mod.b").OnClientReceive += b.Add;

        ModChannel.ReceiveFromServer("mod.a", "for a");

        Assert.Equal(new[] { "for a" }, a);
        Assert.Empty(b);
    }

    [Fact]
    public void ReceivedNullPayloadIsDeliveredAsEmpty()
    {
        var got = new List<string>();
        ModChannel.Get("mod.a").OnClientReceive += got.Add;

        ModChannel.ReceiveFromServer("mod.a", null);

        Assert.Equal(new[] { string.Empty }, got);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ReceivedMessageWithoutChannelIdIsDroppedWithOneWarning(string? channelId)
    {
        ModChannel.ReceiveFromServer(channelId, "x");
        ModChannel.ReceiveFromClient(channelId, "x", null, "client 3");

        Assert.Single(_log, line => line.StartsWith("warn: A ModChannel message from the server has no channel id"));
        Assert.Single(_log, line => line.StartsWith("warn: "));
    }

    [Fact]
    public void UnknownChannelIsWarnedOnce()
    {
        ModChannel.ReceiveFromServer("mod.missing", "1");
        ModChannel.ReceiveFromServer("mod.missing", "2");

        Assert.Single(_log, line => line.StartsWith("warn: Channel 'mod.missing' received a message, but no mod here uses it."));
        Assert.Single(_log, line => line.StartsWith("debug: Channel 'mod.missing' received a message"));
    }

    [Fact]
    public void MissingHandlerIsLoggedOnceAtDebugPerDirection()
    {
        ModChannel channel = ModChannel.Get("mod.quiet");
        channel.DeliverToClient("1");
        channel.DeliverToClient("2");
        channel.DeliverToServer(null, "3");
        channel.DeliverToServer(null, "4");

        Assert.Single(_log, line => line == "debug: Channel 'mod.quiet' got a message for the client, but nothing handles OnClientReceive here.");
        Assert.Single(_log, line => line == "debug: Channel 'mod.quiet' got a message for the server, but nothing handles OnServerReceive here.");
        Assert.DoesNotContain(_log, line => !line.StartsWith("debug: "));
    }

    [Fact]
    public void ClientMessageWithUnresolvedSenderIsDeliveredWithNullAndWarnedOnce()
    {
        var senders = new List<bool>();
        ModChannel.Get("mod.a").OnServerReceive += (sender, _) => senders.Add(sender == null);

        ModChannel.ReceiveFromClient("mod.a", "1", null, "client 7");
        ModChannel.ReceiveFromClient("mod.a", "2", null, "client 7");

        Assert.Equal(new[] { true, true }, senders);
        Assert.Single(_log, line => line.StartsWith("warn: Channel 'mod.a': a message from client 7 has no player yet"));
    }

    [Fact]
    public void SendPayloadOverTheLimitIsRejectedWithOneError()
    {
        ModChannel channel = ModChannel.Get("mod.big");

        Assert.True(channel.TryPayload(new string('x', ModChannel.MaxPayloadChars), "SendToServer", out string text));
        Assert.Equal(ModChannel.MaxPayloadChars, text.Length);

        Assert.False(channel.TryPayload(new string('x', ModChannel.MaxPayloadChars + 1), "SendToServer", out _));
        Assert.False(channel.TryPayload(new string('x', ModChannel.MaxPayloadChars + 1), "SendToServer", out _));

        Assert.Single(_log, line => line.StartsWith("error: Channel 'mod.big': SendToServer payload has 60001 characters"));
        Assert.Single(_log, line => line.StartsWith("debug: Channel 'mod.big': SendToServer payload has 60001 characters"));
    }

    [Fact]
    public void ReceivedPayloadOverTheLimitIsDroppedOnBothSides()
    {
        var got = new List<string>();
        ModChannel channel = ModChannel.Get("mod.big");
        channel.OnClientReceive += got.Add;
        channel.OnServerReceive += (_, payload) => got.Add(payload);
        string tooLong = new string('x', ModChannel.MaxPayloadChars + 1);

        ModChannel.ReceiveFromServer("mod.big", tooLong);
        ModChannel.ReceiveFromClient("mod.big", tooLong, null, "client 2");
        ModChannel.ReceiveFromServer("mod.big", new string('x', ModChannel.MaxPayloadChars));

        Assert.Single(got);
        Assert.Equal(ModChannel.MaxPayloadChars, got[0].Length);
        Assert.Single(_log, line => line.StartsWith("warn: Channel 'mod.big': a message from the server has 60001 characters"));
        Assert.Single(_log, line => line.StartsWith("debug: Channel 'mod.big': a message from client 2 has 60001 characters"));
    }

    [Fact]
    public void NullPayloadIsSentAsEmpty()
    {
        Assert.True(ModChannel.Get("mod.a").TryPayload(null, "SendToClients", out string text));
        Assert.Equal(string.Empty, text);
    }

    [Fact]
    public void ReportsAreOncePerChannelAndCondition()
    {
        ModChannel.WarnOnce("mod.a", "SendToServer.not-connected", "a1");
        ModChannel.WarnOnce("mod.a", "SendToServer.not-connected", "a2");
        ModChannel.WarnOnce("mod.b", "SendToServer.not-connected", "b1");
        ModChannel.WarnOnce("mod.a", "SendToClients.not-server", "a3");
        ModChannel.FailOnce("mod.a", "SendTo.failed", "a4");
        ModChannel.FailOnce("mod.a", "SendTo.failed", "a5");

        Assert.Equal(
            new[]
            {
                "warn: a1 Repeats on this channel are logged at debug level only.",
                "debug: a2",
                "warn: b1 Repeats on this channel are logged at debug level only.",
                "warn: a3 Repeats on this channel are logged at debug level only.",
                "error: a4 Repeats on this channel are logged at debug level only.",
                "debug: a5",
            },
            _log);
    }
}
