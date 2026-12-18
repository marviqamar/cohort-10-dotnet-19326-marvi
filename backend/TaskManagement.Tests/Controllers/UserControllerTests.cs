
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskManagement.API.Controllers;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs.Users;
using TaskManagement.API.Models;
using Microsoft.Extensions.DependencyInjection;

namespace TaskManagement.Tests.Controllers;

public class UserControllerTests
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public UserControllerTests()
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
            MockLogger<UserManager<ApplicationUser>>()
        );
    }

    [Fact]
    public async Task GetUsers_ShouldReturnUsersSortedByName()
    {
        await CreateUserAsync("Zara", "zara@gmail.com", "Regular User");
        await CreateUserAsync("Ali", "ali@gmail.com", "Regular User");

        var controller = CreateController();

        var result = await controller.GetUsers();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var users = Assert.IsType<List<UserResponseDto>>(okResult.Value);

        Assert.Equal(2, users.Count);
        Assert.Equal("Ali", users[0].FullName);
        Assert.Equal("Zara", users[1].FullName);
    }

    [Fact]
    public async Task GetUser_WithExistingId_ShouldReturnUser()
    {
        var user = await CreateUserAsync(
            "Test User", "test@gmail.com", "Regular User");

        var controller = CreateController();

        var result = await controller.GetUser(user.Id);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<UserResponseDto>(okResult.Value);

        Assert.Equal(user.Id, response.Id);
        Assert.Equal("Test User", response.FullName);
        Assert.Equal("test@gmail.com", response.Email);
        Assert.Contains("Regular User", response.Roles);
    }

    [Fact]
    public async Task GetUser_WithNonExistingId_ShouldReturnNotFound()
    {
        var controller = CreateController();

        var result = await controller.GetUser("unknown-id");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetMyProfile_ShouldReturnCurrentUserProfile()
    {
        var user = await CreateUserAsync(
            "Current User", "current@gmail.com", "Regular User");

        var controller = CreateController(user.Id);

        var result = await controller.GetMyProfile();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<UserResponseDto>(okResult.Value);

        Assert.Equal(user.Id, response.Id);
        Assert.Equal("Current User", response.FullName);
        Assert.Equal("current@gmail.com", response.Email);
        Assert.Contains("Regular User", response.Roles);
    }

    [Fact]
    public async Task GetMyProfile_WhenUserDoesNotExist_ShouldReturnNotFound()
    {
        var controller = CreateController("unknown-id");

        var result = await controller.GetMyProfile();

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task UpdateMyProfile_WithValidData_ShouldUpdateProfile()
    {
        var user = await CreateUserAsync(
            "Old Name", "user@gmail.com", "Regular User");

        var controller = CreateController(user.Id);

        var dto = new UpdateProfileDto
        {
            FullName = "  Updated Name  ",
            PhoneNumber = "1234567890"
        };

        var result = await controller.UpdateMyProfile(dto);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<UserResponseDto>(okResult.Value);

        var updatedUser = await _userManager.FindByIdAsync(user.Id);

        Assert.NotNull(updatedUser);
        Assert.Equal("Updated Name", updatedUser.FullName);
        Assert.Equal("1234567890", updatedUser.PhoneNumber);

        // Profile updates must not change the user's email or role.
        Assert.Equal("user@gmail.com", updatedUser.Email);
        Assert.True(await _userManager.IsInRoleAsync(
            updatedUser, "Regular User"));

        // Verify the response contains the updated profile information.
        Assert.Equal("Updated Name", response.FullName);
        Assert.Equal("user@gmail.com", response.Email);
        Assert.Contains("Regular User", response.Roles);
    }

    [Fact]
    public async Task UpdateMyProfile_WhenUserDoesNotExist_ShouldReturnNotFound()
    {
        var controller = CreateController("unknown-id");

        var dto = new UpdateProfileDto
        {
            FullName = "Updated Name",
            PhoneNumber = "1234567890"
        };

        var result = await controller.UpdateMyProfile(dto);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    private async Task<ApplicationUser> CreateUserAsync(
        string fullName,
        string email,
        string role)
    {
        var user = new ApplicationUser
        {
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

    private UserController CreateController(string? userId = null)
    {
        var controller = new UserController(_userManager);

        var claims = userId == null
            ? new List<Claim>()
            : new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, userId)
            };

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

    private static ILogger<T> MockLogger<T>()
    {
        return Moq.Mock.Of<ILogger<T>>();
    }
}
