using DocReview.DataModels;
using DocReview.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DocTesting;

public class PersistenceTesting: IDisposable, IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DatabaseContext _db;

    public PersistenceTesting()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
 
        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseSqlite(_connection)
            .Options;
 
        _db = new DatabaseContext(options);
        _db.Database.EnsureCreated();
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
    public void CreateAndReadUser()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "user1",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };
        
        _db.Users.Add(user);
        _db.SaveChanges();
        
        var loaded = _db.Users.Find(user.Id);
        Assert.NotNull(loaded);
        Assert.Equal(user.Username, loaded!.Username);
        Assert.Equal(user.Role, loaded.Role);
        Assert.Equal(user.PasswordHash, loaded.PasswordHash);
        Assert.Equal(user.PasswordSalt, loaded.PasswordSalt);
    }

    [Fact]
    public void DuplicateUsernameFails()
    {
        var user1 = new User
        {
            Id = Guid.NewGuid(),
            Username = "sameuser",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        var user2 = new User
        {
            Id = Guid.NewGuid(),
            Username = "sameuser",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        }; 
        _db.Users.Add(user1);
        _db.SaveChanges();
        _db.Users.Add(user2);
        
        _db.Users.Add(user2);

        Assert.Throws<DbUpdateException>(() => _db.SaveChanges());
    }
    
    
    [Fact]
    public void CreateAndReadReviewRequest()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "author1",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        var request = new ReviewRequest
        {
            Id = Guid.NewGuid(),
            AuthorId = user.Id,
            Author = user,
            Title = "Test request",
            Description = "Description",
            DocumentReference = "ref://file",
            Status = RequestStatus.Submitted,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.ReviewRequests.Add(request);
        _db.SaveChanges();

        var loaded = _db.ReviewRequests.Find(request.Id);
        Assert.NotNull(loaded);
        Assert.Equal(request.Title, loaded!.Title);
        Assert.Equal(RequestStatus.Submitted, loaded.Status);
        Assert.Equal(user.Id, loaded.AuthorId);
        Assert.Equal(user.Username, loaded.Author.Username);
    }
       [Fact]
    public void ReviewRequestHasVersions()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "author1",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        var request = new ReviewRequest
        {
            Id = Guid.NewGuid(),
            AuthorId = user.Id,
            Author = user,
            Title = "Test request",
            Description = "Description",
            DocumentReference = "ref://file",
            Status = RequestStatus.Submitted,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.ReviewRequests.Add(request);
        _db.SaveChanges();

        var version1 = new DocumentVersion
        {
            Id = Guid.NewGuid(),
            ReviewRequestId = request.Id,
            ReviewRequest = request,
            FileReference = "ref://v1",
            FileName = "file1.txt",
            FileSize = 100,
            MediaType = "text/plain",
            UploadedById = user.Id,
            UploadedBy = user,
            UploadedAt = DateTime.UtcNow.AddMinutes(-5)
        };

        var version2 = new DocumentVersion
        {
            Id = Guid.NewGuid(),
            ReviewRequestId = request.Id,
            ReviewRequest = request,
            FileReference = "ref://v2",
            FileName = "file2.txt",
            FileSize = 200,
            MediaType = "text/plain",
            UploadedById = user.Id,
            UploadedBy = user,
            UploadedAt = DateTime.UtcNow
        };

        _db.DocumentVersions.AddRange(version1, version2);
        _db.SaveChanges();

        var loaded = _db.ReviewRequests
            .Include(r => r.Versions)
            .FirstOrDefault(r => r.Id == request.Id);

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Versions.Count);
        Assert.Contains(loaded.Versions, v => v.FileReference == "ref://v1");
        Assert.Contains(loaded.Versions, v => v.FileReference == "ref://v2");
    }

    [Fact]
    public void ReviewRequestHasComments()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "reviewer1",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Reviewer,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        var request = new ReviewRequest
        {
            Id = Guid.NewGuid(),
            AuthorId = user.Id,
            Title = "Test request",
            Description = "Description",
            DocumentReference = "ref://file",
            Status = RequestStatus.InReview,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.ReviewRequests.Add(request);
        _db.SaveChanges();

        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            ReviewRequestId = request.Id,
            ReviewRequest = request,
            AuthorId = user.Id,
            Author = user,
            Text = "Please fix the title",
            CreatedAt = DateTime.UtcNow
        };

        _db.Comments.Add(comment);
        _db.SaveChanges();

        var loaded = _db.ReviewRequests
            .Include(r => r.Comments)
            .FirstOrDefault(r => r.Id == request.Id);

        Assert.NotNull(loaded);
        Assert.Single(loaded!.Comments);
        Assert.Equal("Please fix the title", loaded.Comments.First().Text);
        Assert.Equal(user.Id, loaded.Comments.First().AuthorId);
    }

    [Fact]
    public void LatestVersionIsAmongVersions()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "author1",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        var request = new ReviewRequest
        {
            Id = Guid.NewGuid(),
            AuthorId = user.Id,
            Author = user,
            Title = "Test request",
            Description = "Description",
            DocumentReference = "ref://file",
            Status = RequestStatus.InReview,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.ReviewRequests.Add(request);
        _db.SaveChanges();

        var older = new DocumentVersion
        {
            Id = Guid.NewGuid(),
            ReviewRequestId = request.Id,
            ReviewRequest = request,
            FileReference = "ref://old",
            FileName = "old.txt",
            FileSize = 100,
            MediaType = "text/plain",
            UploadedById = user.Id,
            UploadedBy = user,
            UploadedAt = DateTime.UtcNow.AddMinutes(-10)
        };

        var newer = new DocumentVersion
        {
            Id = Guid.NewGuid(),
            ReviewRequestId = request.Id,
            ReviewRequest = request,
            FileReference = "ref://new",
            FileName = "new.txt",
            FileSize = 150,
            MediaType = "text/plain",
            UploadedById = user.Id,
            UploadedBy = user,
            UploadedAt = DateTime.UtcNow
        };

        _db.DocumentVersions.AddRange(older, newer);
        _db.SaveChanges();

        var loaded = _db.ReviewRequests
            .Include(r => r.Versions)
            .FirstOrDefault(r => r.Id == request.Id);

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Versions.Count);
        Assert.Contains(loaded.Versions, v => v.FileReference == "ref://old");
        Assert.Contains(loaded.Versions, v => v.FileReference == "ref://new");
    }
}