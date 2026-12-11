using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using sayHello.DataAccess;
using sayHello.DTOs.Message;

namespace sayHello.Business.Services
{
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class ChatHub : Hub
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ChatHub> _logger;
        private readonly MessageService _MessageService;

        public ChatHub(AppDbContext context, ILogger<ChatHub> logger, MessageService messageService)
        {
            _context = context;
            _logger = logger;
            _MessageService = messageService;
        }

        // The user id always comes from the JWT, never from the client.
        private int CurrentUserId =>
            int.Parse(Context.UserIdentifier ?? throw new HubException("Not authenticated."));

        // Room names used by the frontend: "{groupId}_Room" and "{minUserId}_{maxUserId}_Room".
        private async Task<bool> CanAccessRoomAsync(int userId, string chatRoom)
        {
            var parts = chatRoom.Split('_');

            if (parts.Length == 3 && parts[2] == "Room"
                && int.TryParse(parts[0], out var a) && int.TryParse(parts[1], out var b))
                return userId == a || userId == b;

            if (parts.Length == 2 && parts[1] == "Room" && int.TryParse(parts[0], out var groupId))
                return await _context.GroupMembers
                    .AnyAsync(gm => gm.GroupId == groupId && gm.UserId == userId);

            return false;
        }

        public async Task JoinChatRoom(string userId, string chatRoom)
        {
            var currentUserId = CurrentUserId;
            if (!await CanAccessRoomAsync(currentUserId, chatRoom))
                throw new HubException("You cannot join this chat.");

            await Groups.AddToGroupAsync(Context.ConnectionId, chatRoom);
            await Clients.Group(chatRoom).SendAsync("UserJoinedRoom", currentUserId.ToString());
        }

        public async Task<MessageDetailsDto> SendMessage(string chatRoom, CreateMessageDto dto)
        {
            if (string.IsNullOrEmpty(chatRoom) || dto == null)
                throw new ArgumentException("Invalid chatRoom or messageDto.");

            var senderId = CurrentUserId;

            if (!await CanAccessRoomAsync(senderId, chatRoom))
                throw new HubException("You cannot send messages to this chat.");

            if (dto.GroupId.HasValue)
            {
                var isMember = await _context.GroupMembers
                    .AnyAsync(gm => gm.GroupId == dto.GroupId.Value && gm.UserId == senderId);
                if (!isMember)
                    throw new HubException("You are not a member of this group.");
            }

            if (!dto.GroupId.HasValue && dto.ReceiverId.HasValue)
            {
                var receiverId = dto.ReceiverId.Value;
                var isBlocked = await _context.BlockedUsers.AnyAsync(b =>
                    (b.UserId == senderId && b.BlockedByUserId == receiverId) ||
                    (b.UserId == receiverId && b.BlockedByUserId == senderId));
                if (isBlocked)
                    throw new HubException("You cannot message this user.");
            }

            try
            {
                var senderName = await _context.Users
    .Where(u => u.UserId == senderId)
    .Select(u => u.Username)
    .FirstOrDefaultAsync();

                var safeDto = dto with { SenderId = senderId };
                var message = await _MessageService.AddMessageAsync(safeDto);

                // The stored message has no sender name, but group chats show it for live messages.
                await Clients.Group(chatRoom).SendAsync("ReceiveMessage", new
                {
                    message.MessageId,
                    message.Content,
                    message.SendDT,
                    message.ReadDT,
                    message.ReadStatus,
                    message.SenderId,
                    message.ReceiverId,
                    message.GroupId,
                    SenderName = senderName
                });
                await NotifyRecipientsAsync(senderId, senderName, safeDto);
                return message;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending message");
                throw;
            }
        }

        // Best effort: a failed notification must never fail the message itself.
        private async Task NotifyRecipientsAsync(int senderId, string? senderName, CreateMessageDto dto)
        {
            try
            {

                if (dto.GroupId.HasValue)
                {
                    var groupId = dto.GroupId.Value;
                    var groupName = await _context.Groups
                        .Where(g => g.GroupId == groupId)
                        .Select(g => g.Name)
                        .FirstOrDefaultAsync();
                    var memberIds = await _context.GroupMembers
                        .Where(gm => gm.GroupId == groupId && gm.UserId != senderId)
                        .Select(gm => gm.UserId.ToString())
                        .Distinct()
                        .ToListAsync();

                    await Clients.Users(memberIds).SendAsync("NewMessageNotification",
                        new { senderId, senderName, groupId = (int?)groupId, groupName, content = dto.Content });
                }
                else if (dto.ReceiverId.HasValue)
                {
                    await Clients.User(dto.ReceiverId.Value.ToString()).SendAsync("NewMessageNotification",
                        new { senderId, senderName, groupId = (int?)null, groupName = (string?)null, content = dto.Content });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send notification");
            }
        }
    }
}