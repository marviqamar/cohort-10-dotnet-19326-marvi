
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using TaskManagement.API.Controllers;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs.Notifications;
using TaskManagement.API.Models;

namespace TaskManagement.Tests.Controllers;

public class NotificationControllerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _context;
    private readonly Mock<UserManager<ApplicationUser>> _userManagerMock;

    public NotificationControllerTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new ApplicationDbContext(options);
        _context.Database.EnsureCreated();

        _userManagerMock = new Mock<UserManager<ApplicationUser>>(
            Mock.Of<IUserStore<ApplicationUser>>(),
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            null!
        );
    }

    private async Task SeedUsersAsync(params string[] userIds)
    {
        foreach (var userId in userIds)
        {
            _context.Users.Add(new ApplicationUser
            {
                Id = userId,
                UserName = userId,
                NormalizedUserName = userId.ToUpperInvariant(),
                Email = $"{userId}@gmail.com",
                NormalizedEmail = $"{userId}@GMAIL.COM",
                FullName = userId,
                EmailConfirmed = true
            });
        }

        await _context.SaveChangesAsync();
    }

    private NotificationController CreateController(string? userId)
    {
        _userManagerMock
            .Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>()))
            .Returns(userId);

        return new NotificationController(
            _context,
            _userManagerMock.Object
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            new[]
                            {
                                new Claim(
                                    ClaimTypes.NameIdentifier,
                                    userId ?? string.Empty
                                )
                            },
                            "TestAuthentication"
                        )
                    )
                }
            }
        };
    }

    private static Notification CreateNotification(
        string userId,
        string title,
        bool isRead,
        DateTime createdAt)
    {
        return new Notification
        {
            UserId = userId,
            Title = title,
            Message = $"Message for {title}",
            IsRead = isRead,
            CreatedAt = createdAt
        };
    }

    [Fact]
    public async Task GetNotifications_ShouldReturnOnlyCurrentUsersNotificationsSortedByDate()
    {
        // Arrange
        await SeedUsersAsync("user-1", "user-2");

        var now = DateTime.UtcNow;

        _context.Notifications.AddRange(
            CreateNotification("user-1", "Older notification", false, now.AddHours(-2)),
            CreateNotification("user-1", "Newer notification", true, now),
            CreateNotification("user-2", "Other user's notification", false, now.AddHours(1))
        );

        await _context.SaveChangesAsync();

        var controller = CreateController("user-1");

        // Act
        var result = await controller.GetNotifications();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        var notifications = Assert.IsAssignableFrom<
            IEnumerable<NotificationResponseDto>
        >(okResult.Value).ToList();

        Assert.Equal(2, notifications.Count);
        Assert.Equal("Newer notification", notifications[0].Title);
        Assert.Equal("Older notification", notifications[1].Title);
    }

    [Fact]
    public async Task GetUnreadCount_ShouldReturnOnlyCurrentUsersUnreadCount()
    {
        // Arrange
        await SeedUsersAsync("user-1", "user-2");

        _context.Notifications.AddRange(
            CreateNotification("user-1", "Unread 1", false, DateTime.UtcNow),
            CreateNotification("user-1", "Unread 2", false, DateTime.UtcNow),
            CreateNotification("user-1", "Read notification", true, DateTime.UtcNow),
            CreateNotification("user-2", "Other user's notification", false, DateTime.UtcNow)
        );

        await _context.SaveChangesAsync();

        var controller = CreateController("user-1");

        // Act
        var result = await controller.GetUnreadCount();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<UnreadNotificationCountDto>(okResult.Value);

        Assert.Equal(2, response.UnreadCount);
    }

    [Fact]
    public async Task MarkAsRead_WithOwnNotification_ShouldMarkNotificationAsRead()
    {
        // Arrange
        await SeedUsersAsync("user-1");

        var notification = CreateNotification(
            "user-1",
            "Task assigned",
            false,
            DateTime.UtcNow
        );

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();

        var controller = CreateController("user-1");

        // Act
        var result = await controller.MarkAsRead(notification.Id);

        // Assert
        Assert.IsType<OkObjectResult>(result);

        var updatedNotification = await _context.Notifications
            .AsNoTracking()
            .FirstAsync(n => n.Id == notification.Id);

        Assert.True(updatedNotification.IsRead);
    }

    [Fact]
    public async Task MarkAsRead_WithAnotherUsersNotification_ShouldReturnNotFound()
    {
        // Arrange
        await SeedUsersAsync("user-1", "user-2");

        var notification = CreateNotification(
            "user-2",
            "Private notification",
            false,
            DateTime.UtcNow
        );

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();

        var controller = CreateController("user-1");

        // Act
        var result = await controller.MarkAsRead(notification.Id);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);

        var unchangedNotification = await _context.Notifications
            .AsNoTracking()
            .FirstAsync(n => n.Id == notification.Id);

        Assert.False(unchangedNotification.IsRead);
    }

    [Fact]
    public async Task MarkAllAsRead_ShouldOnlyUpdateCurrentUsersNotifications()
    {
        // Arrange
        await SeedUsersAsync("user-1", "user-2");

        _context.Notifications.AddRange(
            CreateNotification("user-1", "Unread 1", false, DateTime.UtcNow),
            CreateNotification("user-1", "Unread 2", false, DateTime.UtcNow),
            CreateNotification("user-2", "Other user's unread notification", false, DateTime.UtcNow)
        );

        await _context.SaveChangesAsync();

        var controller = CreateController("user-1");

        // Act
        var result = await controller.MarkAllAsRead();

        // Assert
        Assert.IsType<OkObjectResult>(result);

        var notifications = await _context.Notifications
            .AsNoTracking()
            .OrderBy(n => n.UserId)
            .ToListAsync();

        Assert.All(
            notifications.Where(n => n.UserId == "user-1"),
            notification => Assert.True(notification.IsRead)
        );

        var otherUserNotification = notifications
            .Single(n => n.UserId == "user-2");

        Assert.False(otherUserNotification.IsRead);
    }

    [Fact]
    public async Task NotificationActions_WhenUserIdIsMissing_ShouldReturnUnauthorized()
    {
        // Arrange
        var controller = CreateController(null);

        // Act & Assert
        Assert.IsType<UnauthorizedResult>(
            await controller.GetNotifications()
        );

        Assert.IsType<UnauthorizedResult>(
            await controller.GetUnreadCount()
        );

        Assert.IsType<UnauthorizedResult>(
            await controller.MarkAsRead(1)
        );

        Assert.IsType<UnauthorizedResult>(
            await controller.MarkAllAsRead()
        );
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }
}
