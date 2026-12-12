using AutoMapper;
using FluentValidation;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using sayHello.Business.Base;
using sayHello.DataAccess;
using sayHello.DTOs.User;
using sayHello.Entities;
using sayHello.Validation;
using System.Security.Cryptography;
using System.Text;

namespace sayHello.Business
{
    public class UserService : BaseService<User, UserDetailsDto>
    {
        private readonly IMapper _mapper;
        private readonly AppDbContext _context;
        private readonly DbSet<User> _dbSet;
        private readonly ILogger<UserService> _logger;
        private readonly UserValidator _userValidator;


        public UserService(
            AppDbContext context,
            ILogger<UserService> logger,
            IMapper mapper,
            UserValidator validator)
            : base(context, logger, mapper, validator)
        {
            _context = context;
            _dbSet = context.Set<User>();
            _mapper = mapper;
            _logger = logger;
            _userValidator = validator;
        }

        public async Task<string?> CreateEmailConfirmationTokenAsync(string email)
        {
            var user = await _dbSet.AsTracking().FirstOrDefaultAsync(u => u.Email == email && !u.EmailConfirmed);
            if (user == null) return null;

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            user.EmailConfirmationToken = token;
            user.EmailConfirmationTokenExpiry = DateTime.UtcNow.AddHours(24);
            await _context.SaveChangesAsync();
            return token;
        }

        public async Task<bool> ConfirmEmailAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return false;

            var user = await _dbSet.AsTracking().FirstOrDefaultAsync(u => u.EmailConfirmationToken == token);
            if (user == null || user.EmailConfirmationTokenExpiry < DateTime.UtcNow) return false;

            user.EmailConfirmed = true;
            user.EmailConfirmationToken = null;
            user.EmailConfirmationTokenExpiry = null;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<string?> CreatePasswordResetTokenAsync(string email)
        {
            var user = await _dbSet.AsTracking().FirstOrDefaultAsync(u => u.Email == email && !u.IsDeleted);
            if (user == null) return null;

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            user.PasswordResetTokenHash = HashToken(token); // only the hash is stored
            user.PasswordResetTokenExpiry = DateTime.UtcNow.AddHours(1);
            await _context.SaveChangesAsync();
            return token;
        }

        public async Task<bool> ResetPasswordAsync(string token, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 8)
                return false;

            var hash = HashToken(token);
            var user = await _dbSet.AsTracking().FirstOrDefaultAsync(u => u.PasswordResetTokenHash == hash);
            if (user == null || user.PasswordResetTokenExpiry == null || user.PasswordResetTokenExpiry < DateTime.UtcNow)
                return false;

            user.Password = PasswordHelper.Hash(newPassword);
            user.PasswordResetTokenHash = null;
            user.PasswordResetTokenExpiry = null;
            await _context.SaveChangesAsync();
            return true;
        }

        private static string HashToken(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        public async Task<UserDetailsDto> AddUserAsync(CreateUserDto createUserDto)
        {
            // Validate the plain password first (length rules), then store only its hash.
            var candidate = _mapper.Map<User>(createUserDto);
            var result = await _userValidator.ValidateAsync(candidate);
            if (!result.IsValid) throw new ValidationException(result.Errors);

            createUserDto.Password = PasswordHelper.Hash(createUserDto.Password);
            return await AddAsync(createUserDto, "User");
        }

        public async Task<UserDetailsDto?> UpdateUserAsync(int id, UserDetailsDto updatedUserDto)
        {
            try
            {
                var user = await _dbSet.FindAsync(id);
                if (user == null)
                {
                    _logger.LogWarning("User not found: {Id}", id);
                    throw new KeyNotFoundException($"User with ID {id} not found.");
                }

                user.Username = updatedUserDto.Username;
                user.ProfilePictureUrl = updatedUserDto.ProfilePictureUrl;
                user.Bio = updatedUserDto.Bio;
                
                _context.Users.Update(user);
                await _context.SaveChangesAsync();

                return _mapper.Map<UserDetailsDto>(user);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating User: {Id}", id);
                throw;
            }
        }


        public async Task<UserDetailsDto?> GetUserByIdAsync(int id)
            => await FindBy(e => EF.Property<int>(e, "UserId") == id);

        public async Task<UserDetailsDto?> GetUserByUserNameAsync(string Username)
            => await FindBy(e => EF.Property<string>(e, "Username") == Username);

        public async Task<UserDetailsDto?> GetUserByEmailAsync(string Email)
            => await FindBy(e => EF.Property<string>(e, "Email") == Email);

        public async Task<IEnumerable<UserDetailsDto>> GetAllUsersAsync()
        {
            var users = await _dbSet.Where(u => !u.IsDeleted).ToListAsync();
            return _mapper.Map<IEnumerable<UserDetailsDto>>(users);
        }

        public async Task<bool> SoftDeleteUserAsync(int userId)
        {
            // => await SoftDeleteAsync(userId, "IsDeleted");

            try
            {
                var affectedRows = await _context.Database.ExecuteSqlRawAsync(
                    "UPDATE Users SET IsDeleted = 1 WHERE UserId = @userId",
                    new[] 
                    {
                        new SqlParameter("@userId", userId)
                    });

                return affectedRows > 0;
            }

            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while soft-deleting entity: {EntityId}", userId);
                throw;
            }
        }

        public async Task<bool> HardDeleteUserAsync(int userId)
            => await HardDeleteAsync(userId, "UserId");

        public async Task<bool> UserExistsAsync(int userId)
            => await ExistsAsync(userId);

        public async Task<bool> ChangePassword(int userId, string newPassword)
        {try
            {
                var affectedRows = await _context.Database.ExecuteSqlRawAsync(
                    "UPDATE Users SET Password = @newPassword WHERE UserId = @userId",
                    new[] 
                    {
                        new SqlParameter("@newPassword", PasswordHelper.Hash(newPassword)),
                        new SqlParameter("@userId", userId)
                    });

                return affectedRows > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating User: {UserId}", userId);
                throw; 
            }
        }
    }
}
