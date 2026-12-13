using DocReview.DataModels;
using DocReview.Infrastructure;
using DocReview.Infrastructure.RequestManagement;
using DocReview.Infrastructure.UserManagement;
using DocReview.Models.RequestManagement;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DocTesting;

public class RequestManagementServiceTesting : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DatabaseContext _db;
    private readonly RequestManagementService _requests;

    public RequestManagementServiceTesting()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DatabaseContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new DatabaseContext(options);
        _db.Database.EnsureCreated();

        _requests = new RequestManagementService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public void CreateRequestSetsSubmittedStatus()
    {
        var author = new User
        {
            Id = Guid.NewGuid(),
            Username = "author1",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = UserRole.Author,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(author);
        _db.SaveChanges();

        var requestCreation = new RequestCreationRequest("Test request", "Description", "ref://file");

        var request = _requests.Create(author.Id, requestCreation);

        Assert.Equal(RequestStatus.Submitted, request.Status);
    }

    private User CreateUser(UserRole role, string usernamePrefix = "user")
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = $"{usernamePrefix}-{Guid.NewGuid()}",
            PasswordHash = "hash",
            PasswordSalt = "salt",
            Role = role,
            CreatedAt = DateTime.UtcNow
        };

        _db.Users.Add(user);
        _db.SaveChanges();

        return user;
    }

    [Fact]
    public void ReviewerCanTakeAvailableRequest()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer = CreateUser(UserRole.Reviewer);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer.Id);

        var updated = _requests.GetById(request.Id, reviewer.Id);

        Assert.Equal(RequestStatus.InReview, updated.Status);
        Assert.Equal(reviewer.Id, updated.AssignedReviewerId);
    }

    [Fact]
    public void ReviewerCanCommentOnTakenRequest()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer = CreateUser(UserRole.Reviewer);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer.Id);
        _requests.AddComment(request.Id, reviewer.Id, "Please fix the title", sendToRework: false);

        var updated = _requests.GetById(request.Id, reviewer.Id);

        Assert.Single(updated.Comments);
        Assert.Equal("Please fix the title", updated.Comments[0].Text);
    }

    [Fact]
    public void ReviewerCanReturnRequestForRework()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer = CreateUser(UserRole.Reviewer);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer.Id);
        _requests.AddComment(request.Id, reviewer.Id, "Please fix the title", sendToRework: true);

        var updated = _requests.GetById(request.Id, reviewer.Id);

        Assert.Equal(RequestStatus.InRework, updated.Status);
    }

    [Fact]
    public void AuthorCanUploadNewVersionAfterRework()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer = CreateUser(UserRole.Reviewer);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer.Id);
        _requests.AddComment(request.Id, reviewer.Id, "Please fix the title", sendToRework: true);
        _requests.AddVersion(request.Id, author.Id, "ref://v2", "file2.txt", 200, "text/plain");

        var updated = _requests.GetById(request.Id, author.Id);

        Assert.Equal(RequestStatus.InReview, updated.Status);
        Assert.Single(updated.Versions);
        Assert.Equal("ref://v2", updated.Versions[0].FileReference);
    }

    [Fact]
    public void ReviewerCanApproveTakenRequest()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer = CreateUser(UserRole.Reviewer);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer.Id);
        _requests.Approve(request.Id, reviewer.Id);

        var updated = _requests.GetById(request.Id, reviewer.Id);

        Assert.Equal(RequestStatus.Approved, updated.Status);
    }

    [Fact]
    public void ReviewerCannotTakeAlreadyTakenRequest()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer1 = CreateUser(UserRole.Reviewer);
        var reviewer2 = CreateUser(UserRole.Reviewer);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer1.Id);

        Assert.Throws<InfrastructureConflictException>(() =>
            _requests.TakeIntoWork(request.Id, reviewer2.Id));
    }

    [Fact]
    public void AdminCanTakeAnyRequest()
    {
        var author = CreateUser(UserRole.Author);
        var admin = CreateUser(UserRole.Admin);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, admin.Id);

        var updated = _requests.GetById(request.Id, admin.Id);

        Assert.Equal(RequestStatus.InReview, updated.Status);
        Assert.Equal(admin.Id, updated.AssignedReviewerId);
    }

    [Fact]
    public void AdminCanReassignReviewer()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer1 = CreateUser(UserRole.Reviewer);
        var reviewer2 = CreateUser(UserRole.Reviewer);
        var admin = CreateUser(UserRole.Admin);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.TakeIntoWork(request.Id, reviewer1.Id);
        _requests.ReassignReviewer(request.Id, admin.Id, reviewer2.Id);

        var updated = _requests.GetById(request.Id, admin.Id);

        Assert.Equal(reviewer2.Id, updated.AssignedReviewerId);
    }

    [Fact]
    public void AdminCanDeleteRequest()
    {
        var author = CreateUser(UserRole.Author);
        var admin = CreateUser(UserRole.Admin);

        var request = _requests.Create(author.Id, new RequestCreationRequest
        (
            "Test request",
            "Description",
            "ref://file"
        ));

        _requests.Delete(request.Id, admin.Id);

        Assert.Throws<InfrastructureNotFoundException>(() =>
            _requests.GetById(request.Id, admin.Id));
    }

    [Fact]
    public void AuthorCanListOwnRequests()
    {
        var author = CreateUser(UserRole.Author);

        _requests.Create(author.Id, new RequestCreationRequest
        (
            "Request 1",
            "Description 1",
            "ref://file1"
        ));

        _requests.Create(author.Id, new RequestCreationRequest
        (
            "Request 2",
            "Description 2",
            "ref://file2"
        ));

        var list = _requests.ListByAuthor(author.Id);

        Assert.Equal(2, list.Count);
        Assert.All(list, r => Assert.Equal(author.Id, r.AuthorId));
    }

    [Fact]
    public void ReviewerCanListAvailableRequests()
    {
        var author = CreateUser(UserRole.Author);
        var reviewer = CreateUser(UserRole.Reviewer);

        _requests.Create(author.Id, new RequestCreationRequest
        (
            "Request 1",
            "Description 1",
            "ref://file1"
        ));

        _requests.Create(author.Id, new RequestCreationRequest
        (
            "Request 2",
            "Description 2",
            "ref://file2"
        ));

        var list = _requests.ListAvailableToReviewer(reviewer.Id);

        Assert.Equal(2, list.Count);
        Assert.All(list, r => Assert.Equal(RequestStatus.Submitted, r.Status));
    }
}