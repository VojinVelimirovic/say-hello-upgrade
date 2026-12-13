using Microsoft.EntityFrameworkCore;
using sayHello.DataAccess;
using sayHello.Entities;

namespace sayHello.Tests;

// One throw-away SQL Server LocalDB database per test class (the model is SQL Server specific).
public class TestDb : IDisposable
{
    private readonly string _connectionString =
        $"Server=(localdb)\\MSSQLLocalDB;Database=sayHelloTests_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True;";

    public TestDb()
    {
        using var ctx = CreateContext();
        ctx.Database.EnsureCreated();
    }

    public AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking) // same as Program.cs
            .Options;
        return new AppDbContext(options);
    }

    public User AddUser(string password, bool emailConfirmed = true, bool isDeleted = false)
    {
        var id = Guid.NewGuid().ToString("N");
        var user = new User
        {
            Username = "u" + id[..10],
            Email = $"{id}@test.local",
            Password = password,
            ProfilePictureUrl = "/x.png",
            Status = "Offline",
            DateJoined = DateTime.UtcNow,
            Role = "User",
            EmailConfirmed = emailConfirmed,
            IsDeleted = isDeleted
        };

        using var ctx = CreateContext();
        ctx.Users.Add(user);
        ctx.SaveChanges();
        return user;
    }

    public User GetUser(int userId)
    {
        using var ctx = CreateContext();
        return ctx.Users.Single(u => u.UserId == userId);
    }

    public void MarkDeleted(int userId)
    {
        using var ctx = CreateContext();
        ctx.Users.Where(u => u.UserId == userId)
            .ExecuteUpdate(s => s.SetProperty(u => u.IsDeleted, true));
    }

    public void Dispose()
    {
        using var ctx = CreateContext();
        ctx.Database.EnsureDeleted();
    }

    public User GetUserByEmail(string email)
    {
        using var ctx = CreateContext();
        return ctx.Users.Single(u => u.Email == email);
    }

    public void Modify(int userId, Action<User> change)
    {
        using var ctx = CreateContext();
        var user = ctx.Users.AsTracking().Single(u => u.UserId == userId);
        change(user);
        ctx.SaveChanges();
    }
    public int AddGroup(params int[] memberIds)
    {
        using var ctx = CreateContext();
        var group = new Group { Name = "g" + Guid.NewGuid().ToString("N")[..6], CreatedAt = DateTime.UtcNow };
        ctx.Groups.Add(group);
        ctx.SaveChanges();
        foreach (var id in memberIds)
            ctx.GroupMembers.Add(new GroupMember { GroupId = group.GroupId, UserId = id });
        ctx.SaveChanges();
        return group.GroupId;
    }

    public void Block(int blockerId, int blockedId)
    {
        using var ctx = CreateContext();
        ctx.BlockedUsers.Add(new BlockedUser
        {
            UserId = blockerId,
            BlockedByUserId = blockedId,
            DateBlocked = DateTime.UtcNow
        });
        ctx.SaveChanges();
    }

    public int CountMessagesFrom(int senderId)
    {
        using var ctx = CreateContext();
        return ctx.Messages.Count(m => m.SenderId == senderId);
    }
}