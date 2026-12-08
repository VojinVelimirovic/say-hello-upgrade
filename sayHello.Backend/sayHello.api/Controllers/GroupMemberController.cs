using System.Net;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using sayHello.api.Authorization;
using sayHello.api.Controllers.Base;
using sayHello.Business;
using sayHello.DataAccess;
using sayHello.DTOs.Group;
using Microsoft.AspNetCore.SignalR;
using sayHello.Business.Services;
using System.Security.Claims;

namespace sayHello.api.Controllers;

[Route("GroupMember")]
[ApiController]
public class GroupMemberController : BaseController
{
    private readonly GroupMemberService _GroupMemberService;
    private readonly AppDbContext _context;
    private readonly IHubContext<ChatHub> _hub;

    public GroupMemberController(GroupMemberService GroupMemberService,
    ILogger<GroupMemberController> logger, AppDbContext context, IHubContext<ChatHub> hub)
    : base(logger)
    {
        _GroupMemberService = GroupMemberService;
        _context = context;
        _hub = hub;
    }

    [HttpGet("all", Name = "GetAllGroupMember")]
    [RequirePermission(Permissions.ManageGroups)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IEnumerable<GroupDetailsMemberDto>>> GetAllGroupMember()
        => await HandleResponse(() => _GroupMemberService.GetAllGroupMembersAsync(), "GroupMember retrieved successfully");

    [HttpGet("all/{GroupId:int}", Name = "GetAllGroupMemberById")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IEnumerable<GroupDetailsMemberDto>>> GetAllGroupMember(int GroupId)
       => await HandleResponse(() => _GroupMemberService.GetAllGroupMembersAsync(GroupId), "GroupMember retrieved successfully");


    [HttpPost("", Name = "CreateGroupMember")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<GroupDetailsMemberDto>> CreateGroupMember(
    [FromForm] CreateGroupMemberDto newGroupMemberDto)
    {
        var alreadyMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == newGroupMemberDto.groupId && gm.UserId == newGroupMemberDto.userId);
        if (alreadyMember)
            return Conflict(new { message = "User is already a member of this group." });

        ActionResult<GroupDetailsMemberDto> groupMember;
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            groupMember = await HandleResponse(() => _GroupMemberService.AddGroupMemberAsync(newGroupMemberDto));

            var user = await _context.Users.FirstOrDefaultAsync(us => us.UserId == newGroupMemberDto.userId);
            if (user != null)
            {
                user.Role = "GroupMember";
                _context.Users.Update(user);
                await _context.SaveChangesAsync();
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        await NotifyAddedToGroupAsync(newGroupMemberDto);
        return groupMember;
    }

    // The member is already saved at this point, so a failed notification must only be
    // logged. If it were thrown, the client would see an error for a request that succeeded.
    private async Task NotifyAddedToGroupAsync(CreateGroupMemberDto dto)
    {
        try
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (currentUserId == dto.userId.ToString())
                return; // the group creator adds themselves and needs no notification

            var groupName = await _context.Groups
                .Where(g => g.GroupId == dto.groupId)
                .Select(g => g.Name)
                .FirstOrDefaultAsync();

            await _hub.Clients.User(dto.userId.ToString())
                .SendAsync("AddedToGroupNotification", new { groupId = dto.groupId, groupName });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send AddedToGroupNotification");
        }
    }


    [HttpGet("countGroupMembers", Name = "GetGroupMembersCount")]
    [RequirePermission(Permissions.ManageGroups)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<int>> GroupMembersCount(int GroupId)
        => await HandleResponse(()=>_GroupMemberService.GroupMembersCountAsync(GroupId), "Group members count retrieved successfully");
    
    [HttpDelete("deleteGroupMember/{id:int}", Name = "HardDeleteGroupMember")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> HardDeleteGroupMember([FromRoute] int id)
        => await HandleResponse(()=>_GroupMemberService.HardDeleteGroupMemberAsync(id), "Group member deleting  successfully");
    
    [HttpDelete("deleteGroupMemberByUserId/{id:int}", Name = "HardDeleteGroupMemberByUserId")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> HardDeleteGroupMemberByUserId([FromRoute] int UsreId)
        => await HandleResponse(()=>_GroupMemberService.HardDeleteGroupMemberByUserIdAsync(UsreId), "Group member deleting  successfully");
    
    [HttpGet("count", Name = "GetAllGroupsContainingUserCount")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<int>> GetAllGroupsContainingUserCount(int id)
        => await HandleResponse(()=>_GroupMemberService.GetAllGroupsContainingUserCountAsync(id), "Groups count retrieved successfully");

    [HttpGet("UserId", Name = "GroupMemberExistsByUserId")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> GroupMemberExistsByUserId(int UserId)
        => await HandleResponse(()=>_GroupMemberService.GroupMemberExistsByUserIdAsync(UserId), "Yes , This user is GroupMember");

}
