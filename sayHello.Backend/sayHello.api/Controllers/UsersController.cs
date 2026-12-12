using System.Net;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using sayHello.api.Authorization;
using sayHello.api.Controllers.Base;
using sayHello.Business;
using sayHello.DTOs.User;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity.Data;

namespace sayHello.api.Controllers;

[Route("Users")]
[ApiController]
[Authorize] 
public class UsersController : BaseController
{
    private readonly UserService _userService;
    private readonly EmailService _emailService;

    public UsersController(UserService userService, EmailService emailService, ILogger<UsersController> logger)
        : base(logger)
    {
        _userService = userService;
        _emailService = emailService;
    }

    [HttpGet("all", Name = "GetAllUsers")]
    [RequirePermission(Permissions.ViewChats)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IEnumerable<UserDetailsDto>>> GetAllUsers()
        => await HandleResponse(()=>_userService.GetAllUsersAsync(), "Users retrieved successfully");



    [HttpGet("findUserByUserId/{id:int}", Name = "FindUserByUserId")]
    [RequirePermission(Permissions.View)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UserDetailsDto?>> FindUserByUserId(int id)
        => await HandleResponse(()=>_userService.GetUserByIdAsync(id), "User retrieved successfully");
    
  
    [HttpGet("findByUserName/{UserName}", Name = "FindUserByUserName")]
    [RequirePermission(Permissions.View)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UserDetailsDto?>> FindUserByUserName(string UserName)
        => await HandleResponse(() => _userService.GetUserByUserNameAsync(UserName), "User retrieved successfully");

   
    [HttpPost("", Name = "CreateUser")]
    [AllowAnonymous] 
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<CreateUserDto>> CreateUser([FromForm] CreateUserDto newUserDto, IFormFile? photo)
    {
        try
        {
            string ImageUrl = "/uploads/users/78edb029-8743-4ca2-8195-5e49ee419cf3_User.png"; 

            if (photo != null && photo.Length > 0)
            {
                ImageUrl = await HelperClass.SaveImageAsync(photo, "users");

                if (ImageUrl == null)
                    return BadRequest("Failed to save the image.");
            }

            newUserDto.ProfilePictureUrl = ImageUrl;

            Console.WriteLine(newUserDto.ProfilePictureUrl);
            var result = await _userService.AddUserAsync(newUserDto);

            if (result == null)
            {
                _logger.LogWarning("HandleResponse: No data found.");
                return NotFound(new { message = "No data found." });
            }

            _logger.LogInformation("User created successfully");

            await SendVerificationEmailAsync(result.Email);

            return Ok(new
            {
                message = "Confirmation email sent! and User Created Successfully",
                user = result
            });
        }
        
        catch (ValidationException ex)
        {
            _logger.LogWarning("Validation failed: {Errors}",
                string.Join(", ", ex.Errors.Select(e => e.ErrorMessage)));

            return BadRequest(new
            {
                message = "Validation failed.",
                errors = ex.Errors.Select(e => e.ErrorMessage)
            });
        }
    }

    
    
    [HttpPost("restorePassword/{Email}", Name = "RestorePassword")]
    [AllowAnonymous] 
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RestorePassword(string Email)
    {
        if (string.IsNullOrWhiteSpace(Email))
            return BadRequest("Invalid email format.");

        var token = await _userService.CreatePasswordResetTokenAsync(Email);
        if (token != null)
        {
            var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            var baseUrl = config["FrontendUrl"] ?? "http://localhost:5174";
            var link = $"{baseUrl}/reset-password?token={Uri.EscapeDataString(token)}";
            await _emailService.SendConfirmationEmail(Email, link, true);
        }

        // Same answer whether or not the account exists.
        return Ok(new { message = "If the account exists, an email has been sent." });
    }

    [HttpPost("reset-password", Name = "ResetPassword")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        var ok = await _userService.ResetPasswordAsync(request.Token, request.NewPassword);
        return ok
            ? Ok(new { message = "Password updated." })
            : BadRequest(new { message = "Invalid or expired link." });
    }




    [HttpPut("updateUser/{id:int}", Name = "UpdateUser")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<UserDetailsDto?>> Update(
        [FromRoute] int id,
        [FromForm] UserDetailsDto updatedUserDto,
        IFormFile? photo)
    {
        if (id < 1 || updatedUserDto == null)
            return BadRequest("Invalid User Data");

        if (!IsCurrentUser(id))
            return NotOwner();

        var existingUser = await _userService.GetUserByIdAsync(id);
        if (existingUser == null)
            return NotFound($"User with ID {id} not found.");

        if (photo != null)
        {
            var imageUrl = await HelperClass.SaveImageAsync(photo, "users");
            if (imageUrl == null)
            {
                _logger.LogError("Failed to save image for user {Id}", id);
                return BadRequest(new { message = "Failed to save the image." });
            }
            updatedUserDto.ProfilePictureUrl = imageUrl;
        }
        else
        {
            updatedUserDto.ProfilePictureUrl = existingUser.ProfilePictureUrl;
        }

        var result = await _userService.UpdateUserAsync(id, updatedUserDto);
        if (result == null)
        {
            _logger.LogWarning("Update failed for User ID: {Id}", id);
            return NotFound(new { message = "No data found." });
        }

        _logger.LogInformation("User {Id} updated successfully.", id);
        return Ok(result);
    }


    [HttpPut("changePassword", Name = "changePassword")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<bool>> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        // The user id comes from the token, never from the URL.
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idClaim, out var userId)) return Unauthorized();

        if (string.IsNullOrWhiteSpace(request?.NewPassword) || request.NewPassword.Length < 8)
            return BadRequest(new { message = "Password must be at least 8 characters long." });

        return await HandleResponse(() => _userService.ChangePassword(userId, request.NewPassword),
            "User Password changed successfully");
    }


    [HttpDelete("{id:int}", Name = "SoftDeleteUser")]
    [RequirePermission(Permissions.AuthenticateUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> SoftDeleteUser([FromRoute] int id)
    {
        if (!IsCurrentUser(id))
            return NotOwner();

        return await HandleResponse(() => _userService.SoftDeleteUserAsync(id), "User deleting  successfully");
    }


    [HttpDelete("deleteUser/{id:int}", Name = "HardDeleteUser")]
    [RequirePermission(Permissions.ManageUsers)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> HardDeleteUser([FromRoute] int id)
        => await HandleResponse(()=>_userService.HardDeleteUserAsync(id), "User deleting  successfully");
 
    
    [HttpGet("userExists/{id:int}", Name = "UserExists")]
    [RequirePermission(Permissions.View)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<bool>> UserExistsAsync([FromRoute] int id)
        => await HandleResponse(()=>_userService.UserExistsAsync(id), "User Founded  successfully");

    private async Task SendVerificationEmailAsync(string email)
    {
        var token = await _userService.CreateEmailConfirmationTokenAsync(email);
        if (token == null) return;

        var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var baseUrl = config["FrontendUrl"] ?? "http://localhost:5174";
        var link = $"{baseUrl}/confirm-email?token={Uri.EscapeDataString(token)}";

        await _emailService.SendConfirmationEmail(email, link);
    }

    private bool IsCurrentUser(int id)
    => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var currentId) && currentId == id;

    private ObjectResult NotOwner()
        => StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only modify your own account." });

    [HttpPost("send-confirmation", Name = "SendConfirmation")]
    [AllowAnonymous]
    public async Task<IActionResult> SendConfirmation([FromQuery] string email)
    {
        await SendVerificationEmailAsync(email);
        return Ok("Confirmation email sent!");
    }

    [HttpPost("confirm-email", Name = "ConfirmEmail")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail([FromQuery] string token)
    {
        var ok = await _userService.ConfirmEmailAsync(token);
        return ok
            ? Ok(new { message = "Email confirmed." })
            : BadRequest(new { message = "Invalid or expired link." });
    }

}

public record ChangePasswordRequest(string NewPassword);
public record ResetPasswordRequest(string Token, string NewPassword);