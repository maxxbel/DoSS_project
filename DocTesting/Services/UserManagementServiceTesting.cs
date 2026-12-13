using DocReview.DataModels;
using DocReview.Infrastructure;
using DocReview.Infrastructure.RequestManagement;
using DocReview.Infrastructure.UserManagement;
using DocReview.Models.Auth;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DocTesting;

public class UserManagementServiceTesting
{
    private readonly SqliteConnection _connection;
    private readonly DatabaseContext _db;
    private readonly UserManagementService _users;

    public UserManagementServiceTesting()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new DatabaseContext(options);
        _db.Database.EnsureCreated();

        _users = new UserManagementService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
    }
    
    [Fact]
    public void CreateUserCreatesUser()
    {
        var result = _users.CreateUser(new RegisterRequest
        {
            Username = "newuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        Assert.Equal("newuser", result.Username);
        Assert.Equal(UserRole.Author, result.Role);

        var saved = _db.Users.Single(u => u.Username == "newuser");
        Assert.NotEmpty(saved.PasswordHash);
        Assert.NotEmpty(saved.PasswordSalt);
    }
    
    [Fact]
    public void CreateUserRejectsDuplicateUsername()
    {
        _users.CreateUser(new RegisterRequest
        {
            Username = "dupuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        Assert.Throws<InfrastructureConflictException>(() =>
            _users.CreateUser(new RegisterRequest
            {
                Username = "dupuser",
                Password = "AnotherPass1!",
                Role = UserRole.Reviewer
            }));
    }
    
    [Fact]
    public void CreateUserPersistsRole()
    {
        var result = _users.CreateUser(new RegisterRequest
        {
            Username = "reviewer",
            Password = "StrongPass1!",
            Role = UserRole.Reviewer
        });

        Assert.Equal(UserRole.Reviewer, result.Role);
        Assert.Equal(UserRole.Reviewer, _db.Users.Single(u => u.Username == "reviewer").Role);
    }
    
    [Fact]
    public void CreateUserSetsCreatedAt()
    {
        var before = DateTime.UtcNow;

        var result = _users.CreateUser(new RegisterRequest
        {
            Username = "timeuser",
            Password = "StrongPass1!",
            Role = UserRole.Admin
        });

        Assert.True(result.CreatedAt >= before);
    }
}