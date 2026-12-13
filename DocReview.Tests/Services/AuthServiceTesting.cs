using DocReview.DataModels;
using DocReview.Infrastructure;
using DocReview.Infrastructure.Auth;
using DocReview.Infrastructure.Security;
using DocReview.Models.Auth;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DocTesting.Auth;

public class AuthServiceTesting: IDisposable, IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DatabaseContext _db;
    private readonly JwtService _tokenService;
    private readonly AuthService _auth;
    
    public AuthServiceTesting()
    {
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
 
            var options = new DbContextOptionsBuilder<DatabaseContext>()
                .UseSqlite(_connection)
                .Options;
 
            _db = new DatabaseContext(options);
            _db.Database.EnsureCreated();
            
            _tokenService = new JwtService(
                "test-issuer",
                "secretkeythatisatleast32characterslong!",
                "test-audience",
                60);

            _auth = new AuthService(_db, _tokenService);
        }
    }
   
    public void Dispose()
    {
        _db.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _db.DisposeAsync();
    }
    
    [Fact]
    public void PasswordHasherHashesPassword()
    {
        var result = PasswordHasher.Hash("mypassword");

        Assert.NotEmpty(result.Hash);
        Assert.NotEmpty(result.Salt);
    }

    [Fact]
    public void PasswordHasherVerifiesCorrectPassword()
    {
        var result = PasswordHasher.Hash("mypassword");
        var isValid = PasswordHasher.Verify("mypassword", result.Hash, result.Salt);

        Assert.True(isValid);
    }

    [Fact]
    public void PasswordHasherRejectsWrongPassword()
    {
        var result = PasswordHasher.Hash("mypassword");
        var isValid = PasswordHasher.Verify("wrongpassword", result.Hash, result.Salt);

        Assert.False(isValid);
    }

    [Fact]
    public void JwtServiceCreatesTokenWithClaims()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        var token = _tokenService.GenerateToken(user);

        Assert.NotEmpty(token);
    }

    [Fact]
    public void JwtServiceValidatesToken()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "testuser",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        var token = _tokenService.GenerateToken(user);

        var principal = _tokenService.ValidateToken(token);

        Assert.NotNull(principal);
        Assert.Equal("testuser", principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value);
        Assert.Equal("Author", principal.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value);
    }

    [Fact]
    public void JwtServiceRejectsInvalidToken()
    {
        var principal = _tokenService.ValidateToken("invalidtoken");

        Assert.Null(principal);
    }

    [Fact]
    public void AuthServiceRegistersNewUser()
    {
        var user = _auth.Register(new RegisterRequest
        {
            Username = "newuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        Assert.Equal("newuser", user.Username);
        Assert.Equal(UserRole.Author, user.Role);
    }

    [Fact]
    public void AuthServiceRejectsDuplicateUsername()
    {
        _auth.Register(new RegisterRequest
        {
            Username = "newuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });
        _auth.Register(new RegisterRequest
        {
            Username = "duplicateuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        Assert.Throws<InfrastructureConflictException>(() =>
            _auth.Register(new RegisterRequest
            {
                Username = "duplicateuser",
                Password = "StrongPass1!",
                Role = UserRole.Author
            }));
    }

    [Fact]
    public void AuthServiceRejectsWeakPassword()
    {
        Assert.Throws<InfrastructureForbiddenException>(() =>
            _auth.Register(new RegisterRequest
            {
                Username = "weakuser",
                Password = "weak",
                Role = UserRole.Author
            }));
    }

    [Fact]
    public void AuthServiceLoginReturnsToken()
    {
        _auth.Register(new RegisterRequest
        {
            Username = "loginuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        var response = _auth.Login(new LoginRequest
        {
            Username = "loginuser",
            Password = "StrongPass1!"
        });

        Assert.NotEmpty(response.Token);
        Assert.Equal("loginuser", response.User.Username);
    }

    [Fact]
    public void AuthServiceLoginRejectsWrongPassword()
    {
        _auth.Register(new RegisterRequest
        {
            Username = "loginuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        Assert.Throws<InfrastructureForbiddenException>(() =>
            _auth.Login(new LoginRequest
            {
                Username = "loginuser",
                Password = "WrongPass1!"
            }));
    }

    [Fact]
    public void AuthServiceGetCurrentUserReturnsUser()
    {
        var registered = _auth.Register(new RegisterRequest
        {
            Username = "currentuser",
            Password = "StrongPass1!",
            Role = UserRole.Author
        });

        var user = _auth.GetCurrentUser(registered.Id);

        Assert.Equal("currentuser", user.Username);
        Assert.Equal(UserRole.Author, user.Role);
    }

    [Fact]
    public void AuthServiceGetCurrentUserReturnsNullForUnknownUser()
    {
        Assert.Throws<InfrastructureNotFoundException>(() =>
            _auth.GetCurrentUser(Guid.NewGuid()));
    }
}