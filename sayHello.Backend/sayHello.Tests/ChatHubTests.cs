using AutoMapper;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using sayHello.Business;
using sayHello.Business.Services;
using sayHello.DTOs.Message;
using sayHello.Entities;
using sayHello.Mappers;
using sayHello.Validation;
using Xunit;

namespace sayHello.Tests;

public class ChatHubTests : IClassFixture<TestDb>
{
    private readonly TestDb _db;

    public ChatHubTests(TestDb db) => _db = db;

    private static string Room(User a, User b) =>
        $"{Math.Min(a.UserId, b.UserId)}_{Math.Max(a.UserId, b.UserId)}_Room";

    // Hub acting as the given user (the id the real hub reads from the JWT).
    private ChatHub CreateHub(int currentUserId, out IClientProxy roomProxy, out IGroupManager groups)
    {
        var ctx = _db.CreateContext();
        var mapper = new MapperConfiguration(c => c.AddProfile<MessageMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var messageService = new MessageService(ctx, NullLogger<MessageService>.Instance, mapper, new MessageValidator());
        var hub = new ChatHub(ctx, NullLogger<ChatHub>.Instance, messageService);

        var context = Substitute.For<HubCallerContext>();
        context.UserIdentifier.Returns(currentUserId.ToString());
        context.ConnectionId.Returns("test-connection");

        roomProxy = Substitute.For<IClientProxy>();
        var clients = Substitute.For<IHubCallerClients>();
        clients.Group(Arg.Any<string>()).Returns(roomProxy);

        groups = Substitute.For<IGroupManager>();

        hub.Context = context;
        hub.Clients = clients;
        hub.Groups = groups;
        return hub;
    }

    [Fact]
    public async Task JoinChatRoom_OwnPrivateRoom_JoinsTheGroup()
    {
        var a = _db.AddUser("x");
        var b = _db.AddUser("x");
        var hub = CreateHub(a.UserId, out _, out var groups);

        await hub.JoinChatRoom(a.UserId.ToString(), Room(a, b));

        await groups.Received(1).AddToGroupAsync("test-connection", Room(a, b), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinChatRoom_PrivateRoomOfOtherUsers_IsRejected()
    {
        var a = _db.AddUser("x");
        var b = _db.AddUser("x");
        var intruder = _db.AddUser("x");
        var hub = CreateHub(intruder.UserId, out _, out var groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinChatRoom(intruder.UserId.ToString(), Room(a, b)));

        await groups.DidNotReceiveWithAnyArgs().AddToGroupAsync(default!, default!, default);
    }

    [Fact]
    public async Task JoinChatRoom_GroupWhereUserIsNotMember_IsRejected()
    {
        var member = _db.AddUser("x");
        var outsider = _db.AddUser("x");
        var groupId = _db.AddGroup(member.UserId);
        var hub = CreateHub(outsider.UserId, out _, out var groups);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinChatRoom(outsider.UserId.ToString(), $"{groupId}_Room"));

        await groups.DidNotReceiveWithAnyArgs().AddToGroupAsync(default!, default!, default);
    }

    [Fact]
    public async Task SendMessage_ValidPrivateMessage_IsStoredAndBroadcastToTheRoom()
    {
        var a = _db.AddUser("x");
        var b = _db.AddUser("x");
        var hub = CreateHub(a.UserId, out var roomProxy, out _);

        var result = await hub.SendMessage(Room(a, b),
            new CreateMessageDto("hello", a.UserId, "UnRead", b.UserId, null, null));

        Assert.Equal("hello", result.Content);
        Assert.Equal(1, _db.CountMessagesFrom(a.UserId));
        await roomProxy.Received(1).SendCoreAsync("ReceiveMessage", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessage_SenderIdInRequestIsIgnored_TokenIdIsUsed()
    {
        var a = _db.AddUser("x");
        var b = _db.AddUser("x");
        var hub = CreateHub(a.UserId, out _, out _);

        // The client claims the message comes from b.
        var result = await hub.SendMessage(Room(a, b),
            new CreateMessageDto("spoofed", b.UserId, "UnRead", b.UserId, null, null));

        Assert.Equal(a.UserId, result.SenderId);
        Assert.Equal(0, _db.CountMessagesFrom(b.UserId));
    }

    [Fact]
    public async Task SendMessage_BetweenBlockedUsers_IsRejectedInBothDirections()
    {
        var blocker = _db.AddUser("x");
        var blocked = _db.AddUser("x");
        _db.Block(blocker.UserId, blocked.UserId);

        var hubBlocked = CreateHub(blocked.UserId, out _, out _);
        await Assert.ThrowsAsync<HubException>(() => hubBlocked.SendMessage(Room(blocker, blocked),
            new CreateMessageDto("hi", blocked.UserId, "UnRead", blocker.UserId, null, null)));

        var hubBlocker = CreateHub(blocker.UserId, out _, out _);
        await Assert.ThrowsAsync<HubException>(() => hubBlocker.SendMessage(Room(blocker, blocked),
            new CreateMessageDto("hi", blocker.UserId, "UnRead", blocked.UserId, null, null)));

        Assert.Equal(0, _db.CountMessagesFrom(blocked.UserId));
        Assert.Equal(0, _db.CountMessagesFrom(blocker.UserId));
    }
}