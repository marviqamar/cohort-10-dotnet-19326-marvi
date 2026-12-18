
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TaskManagement.API.Controllers;
using TaskManagement.API.DTOs.Auth;
using TaskManagement.API.Interfaces;
using TaskManagement.API.Models;

namespace TaskManagement.Tests.Controllers;

public class AuthControllerTests
{
    private readonly Mock<UserManager<ApplicationUser>> _userManager;
    private readonly Mock<SignInManager<ApplicationUser>> _signInManager;
    private readonly Mock<IJwtService> _jwtService;
    private readonly AuthController _controller;

    private readonly ApplicationUser _user = new()
    {
        Id = "test-user-123",
        FullName = "Test User",
        Email = "user@gmail.com",
        UserName = "user@gmail.com"
    };

    public AuthControllerTests()
    {
        var userStore = new Mock<IUserStore<ApplicationUser>>();

        _userManager = new Mock<UserManager<ApplicationUser>>(
            userStore.Object,
            Options.Create(new IdentityOptions()),
            Mock.Of<IPasswordHasher<ApplicationUser>>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            Mock.Of<ILookupNormalizer>(),
            new IdentityErrorDescriber(),
            Mock.Of<IServiceProvider>(),
            Mock.Of<ILogger<UserManager<ApplicationUser>>>()
        );

        _signInManager = new Mock<SignInManager<ApplicationUser>>(
            _userManager.Object,
            Mock.Of<Microsoft.AspNetCore.Http.IHttpContextAccessor>(),
            Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Options.Create(new IdentityOptions()),
            Mock.Of<ILogger<SignInManager<ApplicationUser>>>(),
            Mock.Of<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>(),
            Mock.Of<IUserConfirmation<ApplicationUser>>()
        );

        _jwtService = new Mock<IJwtService>();

        _controller = new AuthController(
            _userManager.Object,
            _signInManager.Object,
            _jwtService.Object
        );
    }

    [Fact]
    public async Task Register_WithValidData_ShouldReturnOk()
    {
        var dto = new RegisterDto
        {
            Email = "user@gmail.com",
            FullName = "Test User",
            Password = "Password@123"
        };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync((ApplicationUser?)null);

        _userManager
            .Setup(x => x.CreateAsync(
                It.IsAny<ApplicationUser>(), dto.Password))
            .ReturnsAsync(IdentityResult.Success);

        _userManager
            .Setup(x => x.AddToRoleAsync(
                It.IsAny<ApplicationUser>(), "Regular User"))
            .ReturnsAsync(IdentityResult.Success);

        _userManager
            .Setup(x => x.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync((IList<string>)new List<string> { "Regular User" });

        _jwtService
            .Setup(x => x.GenerateToken(
                It.IsAny<ApplicationUser>(),
                It.IsAny<IList<string>>()))
            .Returns("test-jwt-token");

        var result = await _controller.Register(dto);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<AuthResponseDto>(okResult.Value);

        Assert.Equal("test-jwt-token", response.Token);
        Assert.Equal("user@gmail.com", response.Email);
        Assert.Equal("Test User", response.FullName);
        Assert.Contains("Regular User", response.Roles);

        _userManager.Verify(
            x => x.AddToRoleAsync(
                It.IsAny<ApplicationUser>(), "Regular User"),
            Times.Once
        );
    }

    [Fact]
    public async Task Register_WithExistingEmail_ShouldReturnBadRequest()
    {
        var dto = new RegisterDto
        {
            Email = _user.Email!,
            FullName = "Test User",
            Password = "Password@123"
        };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync(_user);

        var result = await _controller.Register(dto);

        Assert.IsType<BadRequestObjectResult>(result);

        _userManager.Verify(
            x => x.CreateAsync(
                It.IsAny<ApplicationUser>(),
                It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Register_WhenUserCreationFails_ShouldReturnBadRequest()
    {
        var dto = new RegisterDto
        {
            Email = "user@gmail.com",
            FullName = "Test User",
            Password = "Password@123"
        };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync((ApplicationUser?)null);

        _userManager
            .Setup(x => x.CreateAsync(
                It.IsAny<ApplicationUser>(), dto.Password))
            .ReturnsAsync(IdentityResult.Failed(
                new IdentityError { Description = "Creation failed." }
            ));

        var result = await _controller.Register(dto);

        Assert.IsType<BadRequestObjectResult>(result);

        _userManager.Verify(
            x => x.AddToRoleAsync(
                It.IsAny<ApplicationUser>(),
                It.IsAny<string>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Register_WhenRoleAssignmentFails_ShouldDeleteCreatedUser()
    {
        var dto = new RegisterDto
        {
            Email = "user@gmail.com",
            FullName = "Test User",
            Password = "Password@123"
        };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync((ApplicationUser?)null);

        _userManager
            .Setup(x => x.CreateAsync(
                It.IsAny<ApplicationUser>(), dto.Password))
            .ReturnsAsync(IdentityResult.Success);

        _userManager
            .Setup(x => x.AddToRoleAsync(
                It.IsAny<ApplicationUser>(), "Regular User"))
            .ReturnsAsync(IdentityResult.Failed(
                new IdentityError { Description = "Role assignment failed." }
            ));

        _userManager
            .Setup(x => x.DeleteAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _controller.Register(dto);

        Assert.IsType<BadRequestObjectResult>(result);

        _userManager.Verify(
            x => x.DeleteAsync(It.IsAny<ApplicationUser>()),
            Times.Once
        );
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnOk()
    {
        var dto = new LoginDto
        {
            Email = _user.Email!,
            Password = "Password@123"
        };

        var roles = new List<string> { "Regular User" };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync(_user);

        _signInManager
            .Setup(x => x.CheckPasswordSignInAsync(
                _user, dto.Password, true))
            .ReturnsAsync(
                Microsoft.AspNetCore.Identity.SignInResult.Success
            );

        _userManager
            .Setup(x => x.GetRolesAsync(_user))
            .ReturnsAsync((IList<string>)roles);

        _jwtService
            .Setup(x => x.GenerateToken(_user, roles))
            .Returns("test-jwt-token");

        var result = await _controller.Login(dto);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<AuthResponseDto>(okResult.Value);

        Assert.Equal("test-jwt-token", response.Token);
        Assert.Equal(_user.Id, response.UserId);
        Assert.Equal(_user.Email, response.Email);

        _signInManager.Verify(
            x => x.CheckPasswordSignInAsync(
                _user, dto.Password, true),
            Times.Once
        );
    }

    [Fact]
    public async Task Login_WithUnknownEmail_ShouldReturnUnauthorized()
    {
        var dto = new LoginDto
        {
            Email = "unknown@gmail.com",
            Password = "Password@123"
        };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _controller.Login(dto);

        Assert.IsType<UnauthorizedObjectResult>(result);

        _signInManager.Verify(
            x => x.CheckPasswordSignInAsync(
                It.IsAny<ApplicationUser>(),
                It.IsAny<string>(),
                It.IsAny<bool>()),
            Times.Never
        );
    }

    [Fact]
    public async Task Login_WithIncorrectPassword_ShouldReturnUnauthorized()
    {
        var dto = new LoginDto
        {
            Email = _user.Email!,
            Password = "WrongPassword@123"
        };

        _userManager
            .Setup(x => x.FindByEmailAsync(dto.Email))
            .ReturnsAsync(_user);

        _signInManager
            .Setup(x => x.CheckPasswordSignInAsync(
                _user, dto.Password, true))
            .ReturnsAsync(
                Microsoft.AspNetCore.Identity.SignInResult.Failed
            );

        var result = await _controller.Login(dto);

        Assert.IsType<UnauthorizedObjectResult>(result);

        _jwtService.Verify(
            x => x.GenerateToken(
                It.IsAny<ApplicationUser>(),
                It.IsAny<IList<string>>()),
            Times.Never
        );
    }
}
