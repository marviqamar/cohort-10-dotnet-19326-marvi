
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TaskManagement.API.Controllers;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs.Tasks;
using TaskManagement.API.Interfaces;
using TaskManagement.API.Models;
using TaskManagement.API.Models.Enums;

namespace TaskManagement.Tests.Controllers;

public class TaskControllerTests
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly Mock<IRealTimeService> _realTimeService;
    private readonly string _adminId;
    private readonly string _userId;
    private readonly string _otherUserId;

    public TaskControllerTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new ApplicationDbContext(options);

        _context.Roles.AddRange(
            new IdentityRole("Admin") { NormalizedName = "ADMIN" },
            new IdentityRole("Regular User") { NormalizedName = "REGULAR USER" }
        );

        _context.SaveChanges();

        var userStore = new UserStore<ApplicationUser>(_context);

        _userManager = new UserManager<ApplicationUser>(
            userStore,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            new IUserValidator<ApplicationUser>[]
            {
                new UserValidator<ApplicationUser>()
            },
            new IPasswordValidator<ApplicationUser>[]
            {
                new PasswordValidator<ApplicationUser>()
            },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            new ServiceCollection().BuildServiceProvider(),
            Mock.Of<ILogger<UserManager<ApplicationUser>>>()
        );

        _realTimeService = new Mock<IRealTimeService>();

        _realTimeService
            .Setup(x => x.SendToUserAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        _realTimeService
            .Setup(x => x.SendToGroupAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<object>()))
            .Returns(Task.CompletedTask);

        _adminId = Guid.NewGuid().ToString();
        _userId = Guid.NewGuid().ToString();
        _otherUserId = Guid.NewGuid().ToString();
    }

    // GET TASKS

    [Fact]
    public async Task GetTasks_AdminShouldSeeAllTasks()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com");

        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        await CreateTaskAsync("Task One", user.Id);
        await CreateTaskAsync("Task Two", otherUser.Id);

        var controller = CreateController(admin.Id, "Admin");

        var result = await controller.GetTasks(null, null, null, null);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var tasks = Assert.IsType<List<TaskResponseDto>>(okResult.Value);

        Assert.Equal(2, tasks.Count);
    }

    [Fact]
    public async Task GetTasks_RegularUserShouldSeeCreatedAndAssignedTasks()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        await CreateTaskAsync("Created Task", user.Id);
        await CreateTaskAsync("Assigned Task", otherUser.Id, user.Id);
        await CreateTaskAsync("Private Task", otherUser.Id);

        var controller = CreateController(user.Id, "Regular User");

        var result = await controller.GetTasks(null, null, null, null);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var tasks = Assert.IsType<List<TaskResponseDto>>(okResult.Value);

        Assert.Equal(2, tasks.Count);
        Assert.Contains(tasks, t => t.Title == "Created Task");
        Assert.Contains(tasks, t => t.Title == "Assigned Task");
        Assert.DoesNotContain(tasks, t => t.Title == "Private Task");
    }

    [Fact]
    public async Task GetTasks_ShouldApplySearchAndFilters()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var category = new Category
        {
            Name = "Development"
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        await CreateTaskAsync(
            "API Development",
            user.Id,
            priority: TaskPriority.High,
            status: TaskItemStatus.InProgress,
            categoryId: category.Id);

        await CreateTaskAsync(
            "Design Work",
            user.Id,
            priority: TaskPriority.Low);

        var controller = CreateController(user.Id, "Regular User");

        var result = await controller.GetTasks(
            "API",
            TaskItemStatus.InProgress,
            TaskPriority.High,
            category.Id);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var tasks = Assert.IsType<List<TaskResponseDto>>(okResult.Value);

        var task = Assert.Single(tasks);

        Assert.Equal("API Development", task.Title);
        Assert.Equal(TaskPriority.High, task.Priority);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
        Assert.Equal(category.Id, task.CategoryId);
    }

    // GET TASK BY ID

    [Fact]
    public async Task GetTask_WithExistingId_ShouldReturnTask()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var task = await CreateTaskAsync("Test Task", user.Id);

        var controller = CreateController(user.Id, "Regular User");

        var result = await controller.GetTask(task.Id);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<TaskResponseDto>(okResult.Value);

        Assert.Equal(task.Id, response.Id);
        Assert.Equal("Test Task", response.Title);
    }

    [Fact]
    public async Task GetTask_WithNonExistingId_ShouldReturnNotFound()
    {
        var controller = CreateController(_userId, "Regular User");

        var result = await controller.GetTask(999);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetTask_WhenUserIsNotRelatedToTask_ShouldForbid()
    {
        var creator = await CreateUserAsync(
            _userId, "Creator", "creator@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        var task = await CreateTaskAsync("Private Task", creator.Id);

        var controller = CreateController(otherUser.Id, "Regular User");

        var result = await controller.GetTask(task.Id);

        Assert.IsType<ForbidResult>(result);
    }

    // CREATE TASK

    [Fact]
    public async Task CreateTask_RegularUserWithValidData_ShouldCreateTask()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var controller = CreateController(user.Id, "Regular User");

        var dto = new CreateTaskDto
        {
            Title = "  New Task  ",
            Description = "Task description",
            Priority = TaskPriority.High
        };

        var result = await controller.CreateTask(dto);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result);

        var savedTask = await _context.Tasks.SingleAsync();

        Assert.Equal("New Task", savedTask.Title);
        Assert.Equal("Task description", savedTask.Description);
        Assert.Equal(TaskPriority.High, savedTask.Priority);
        Assert.Equal(user.Id, savedTask.CreatedByUserId);
        Assert.Null(savedTask.AssignedToUserId);

        Assert.NotNull(createdResult.Value);

        _realTimeService.Verify(
            x => x.SendToUserAsync(
                user.Id,
                "TaskCreated",
                It.IsAny<object>()),
            Times.Once);

        _realTimeService.Verify(
            x => x.SendToGroupAsync(
                "Admins",
                "TaskCreated",
                It.IsAny<object>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateTask_RegularUserAssigningAnotherUser_ShouldForbid()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        var controller = CreateController(user.Id, "Regular User");

        var dto = new CreateTaskDto
        {
            Title = "New Task",
            AssignedToUserId = otherUser.Id
        };

        var result = await controller.CreateTask(dto);

        Assert.IsType<ForbidResult>(result);
        Assert.Empty(await _context.Tasks.ToListAsync());
    }

    [Fact]
    public async Task CreateTask_AdminAssigningRegularUser_ShouldCreateNotification()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var controller = CreateController(admin.Id, "Admin");

        var dto = new CreateTaskDto
        {
            Title = "Assigned Task",
            AssignedToUserId = user.Id,
            Priority = TaskPriority.High
        };

        var result = await controller.CreateTask(dto);

        Assert.IsType<CreatedAtActionResult>(result);

        var savedTask = await _context.Tasks.SingleAsync();
        var notification = await _context.Notifications.SingleAsync();

        Assert.Equal(user.Id, savedTask.AssignedToUserId);
        Assert.Equal(user.Id, notification.UserId);
        Assert.Equal("New Task Assigned", notification.Title);
        Assert.Equal(savedTask.Id, notification.TaskId);
        Assert.False(notification.IsRead);

        _realTimeService.Verify(
            x => x.SendToUserAsync(
                user.Id,
                "ReceiveNotification",
                It.IsAny<object>()),
            Times.Once);

        _realTimeService.Verify(
            x => x.SendToUserAsync(
                user.Id,
                "TaskCreated",
                It.IsAny<object>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateTask_WithInvalidCategory_ShouldReturnBadRequest()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var controller = CreateController(admin.Id, "Admin");

        var dto = new CreateTaskDto
        {
            Title = "New Task",
            CategoryId = 999
        };

        var result = await controller.CreateTask(dto);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(await _context.Tasks.ToListAsync());
    }

    [Fact]
    public async Task CreateTask_WithInvalidPriority_ShouldReturnBadRequest()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var controller = CreateController(admin.Id, "Admin");

        var dto = new CreateTaskDto
        {
            Title = "New Task",
            Priority = (TaskPriority)999
        };

        var result = await controller.CreateTask(dto);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(await _context.Tasks.ToListAsync());
    }

    [Fact]
    public async Task CreateTask_AdminAssigningAnotherAdmin_ShouldReturnBadRequest()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var otherAdmin = await CreateUserAsync(
            _otherUserId, "Other Admin", "other@gmail.com", "Admin");

        var controller = CreateController(admin.Id, "Admin");

        var dto = new CreateTaskDto
        {
            Title = "New Task",
            AssignedToUserId = otherAdmin.Id
        };

        var result = await controller.CreateTask(dto);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(await _context.Tasks.ToListAsync());
    }

    // UPDATE TASK

    [Fact]
    public async Task UpdateTask_CreatorShouldUpdateTaskDetails()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var task = await CreateTaskAsync("Old Title", user.Id);

        var controller = CreateController(user.Id, "Regular User");

        var dto = new UpdateTaskDto
        {
            Title = "  Updated Title  ",
            Description = "Updated description",
            Priority = TaskPriority.High,
            Status = TaskItemStatus.Completed
        };

        var result = await controller.UpdateTask(task.Id, dto);

        Assert.IsType<OkObjectResult>(result);

        var updatedTask = await _context.Tasks.FindAsync(task.Id);

        Assert.NotNull(updatedTask);
        Assert.Equal("Updated Title", updatedTask.Title);
        Assert.Equal("Updated description", updatedTask.Description);
        Assert.Equal(TaskPriority.High, updatedTask.Priority);

        // Regular users cannot change status through this endpoint.
        Assert.Equal(TaskItemStatus.Pending, updatedTask.Status);
    }

    [Fact]
    public async Task UpdateTask_UnrelatedRegularUserShouldForbid()
    {
        var creator = await CreateUserAsync(
            _userId, "Creator", "creator@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        var task = await CreateTaskAsync("Task", creator.Id);

        var controller = CreateController(otherUser.Id, "Regular User");

        var dto = new UpdateTaskDto
        {
            Title = "Updated Task",
            Priority = TaskPriority.Medium
        };

        var result = await controller.UpdateTask(task.Id, dto);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task UpdateTask_AdminReassigningTask_ShouldCreateNotification()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var task = await CreateTaskAsync("Task", admin.Id);

        var controller = CreateController(admin.Id, "Admin");

        var dto = new UpdateTaskDto
        {
            Title = "Updated Task",
            Priority = TaskPriority.High,
            Status = TaskItemStatus.InProgress,
            AssignedToUserId = user.Id
        };

        var result = await controller.UpdateTask(task.Id, dto);

        Assert.IsType<OkObjectResult>(result);

        var updatedTask = await _context.Tasks.FindAsync(task.Id);
        var notification = await _context.Notifications.SingleAsync();

        Assert.NotNull(updatedTask);
        Assert.Equal(user.Id, updatedTask.AssignedToUserId);
        Assert.Equal(TaskItemStatus.InProgress, updatedTask.Status);
        Assert.Equal(user.Id, notification.UserId);
        Assert.Equal(task.Id, notification.TaskId);
        Assert.Equal("Task Assigned to You", notification.Title);
    }

    [Fact]
    public async Task UpdateTask_WithNonExistingId_ShouldReturnNotFound()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var controller = CreateController(admin.Id, "Admin");

        var dto = new UpdateTaskDto
        {
            Title = "Updated Task",
            Priority = TaskPriority.Medium
        };

        var result = await controller.UpdateTask(999, dto);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    // DELETE TASK

    [Fact]
    public async Task DeleteTask_CreatorShouldDeleteTask()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var task = await CreateTaskAsync("Task to Delete", user.Id);

        var controller = CreateController(user.Id, "Regular User");

        var result = await controller.DeleteTask(task.Id);

        Assert.IsType<OkObjectResult>(result);
        Assert.Empty(await _context.Tasks.ToListAsync());

        _realTimeService.Verify(
            x => x.SendToUserAsync(
                user.Id,
                "TaskDeleted",
                It.IsAny<object>()),
            Times.Once);

        _realTimeService.Verify(
            x => x.SendToGroupAsync(
                "Admins",
                "TaskDeleted",
                It.IsAny<object>()),
            Times.Once);
    }

    [Fact]
    public async Task DeleteTask_UnrelatedRegularUserShouldForbid()
    {
        var creator = await CreateUserAsync(
            _userId, "Creator", "creator@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        var task = await CreateTaskAsync("Task", creator.Id);

        var controller = CreateController(otherUser.Id, "Regular User");

        var result = await controller.DeleteTask(task.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Single(await _context.Tasks.ToListAsync());
    }

    [Fact]
    public async Task DeleteTask_WithNonExistingId_ShouldReturnNotFound()
    {
        var admin = await CreateUserAsync(
            _adminId, "Admin", "admin@gmail.com", "Admin");

        var controller = CreateController(admin.Id, "Admin");

        var result = await controller.DeleteTask(999);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    // UPDATE TASK STATUS

    [Fact]
    public async Task UpdateStatus_AssigneeShouldUpdateTaskStatus()
    {
        var creator = await CreateUserAsync(
            _userId, "Creator", "creator@gmail.com");

        var assignee = await CreateUserAsync(
            _otherUserId, "Assignee", "assignee@gmail.com");

        var task = await CreateTaskAsync(
            "Assigned Task", creator.Id, assignee.Id);

        var controller = CreateController(
            assignee.Id, "Regular User");

        var dto = new UpdateTaskStatusDto
        {
            Status = TaskItemStatus.Completed
        };

        var result = await controller.UpdateStatus(task.Id, dto);

        Assert.IsType<OkObjectResult>(result);

        var updatedTask = await _context.Tasks.FindAsync(task.Id);

        Assert.NotNull(updatedTask);
        Assert.Equal(TaskItemStatus.Completed, updatedTask.Status);

        _realTimeService.Verify(
            x => x.SendToUserAsync(
                creator.Id,
                "TaskStatusUpdated",
                It.IsAny<object>()),
            Times.Once);

        _realTimeService.Verify(
            x => x.SendToUserAsync(
                assignee.Id,
                "TaskStatusUpdated",
                It.IsAny<object>()),
            Times.Once);

        _realTimeService.Verify(
            x => x.SendToGroupAsync(
                "Admins",
                "TaskStatusUpdated",
                It.IsAny<object>()),
            Times.Once);
    }

    [Fact]
    public async Task UpdateStatus_UnrelatedUserShouldForbid()
    {
        var creator = await CreateUserAsync(
            _userId, "Creator", "creator@gmail.com");

        var otherUser = await CreateUserAsync(
            _otherUserId, "Other User", "other@gmail.com");

        var task = await CreateTaskAsync("Task", creator.Id);

        var controller = CreateController(otherUser.Id, "Regular User");

        var dto = new UpdateTaskStatusDto
        {
            Status = TaskItemStatus.Completed
        };

        var result = await controller.UpdateStatus(task.Id, dto);

        Assert.IsType<ForbidResult>(result);

        var unchangedTask = await _context.Tasks.FindAsync(task.Id);

        Assert.NotNull(unchangedTask);
        Assert.Equal(TaskItemStatus.Pending, unchangedTask.Status);
    }

    [Fact]
    public async Task UpdateStatus_WithInvalidStatusShouldReturnBadRequest()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var task = await CreateTaskAsync("Task", user.Id);

        var controller = CreateController(user.Id, "Regular User");

        var dto = new UpdateTaskStatusDto
        {
            Status = (TaskItemStatus)999
        };

        var result = await controller.UpdateStatus(task.Id, dto);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task UpdateStatus_WithNonExistingIdShouldReturnNotFound()
    {
        var user = await CreateUserAsync(
            _userId, "User", "user@gmail.com");

        var controller = CreateController(user.Id, "Regular User");

        var dto = new UpdateTaskStatusDto
        {
            Status = TaskItemStatus.Completed
        };

        var result = await controller.UpdateStatus(999, dto);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    // TEST HELPERS

    private async Task<ApplicationUser> CreateUserAsync(
        string id,
        string fullName,
        string email,
        string role = "Regular User")
    {
        var user = new ApplicationUser
        {
            Id = id,
            FullName = fullName,
            Email = email,
            UserName = email,
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(user);

        Assert.True(createResult.Succeeded);

        var roleResult = await _userManager.AddToRoleAsync(user, role);

        Assert.True(roleResult.Succeeded);

        return user;
    }

    private async Task<TaskItem> CreateTaskAsync(
        string title,
        string creatorId,
        string? assigneeId = null,
        TaskPriority priority = TaskPriority.Medium,
        TaskItemStatus status = TaskItemStatus.Pending,
        int? categoryId = null)
    {
        var task = new TaskItem
        {
            Title = title,
            CreatedByUserId = creatorId,
            AssignedToUserId = assigneeId,
            Priority = priority,
            Status = status,
            CategoryId = categoryId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Tasks.Add(task);
        await _context.SaveChangesAsync();

        return task;
    }

    private TaskController CreateController(
        string userId,
        string role)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Role, role)
        };

        var controller = new TaskController(
            _context,
            _userManager,
            _realTimeService.Object);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(claims, "Test"))
            }
        };

        return controller;
    }
}
