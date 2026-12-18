
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using TaskManagement.API.Models;
using TaskManagement.API.Services;

namespace TaskManagement.Tests.Services;

public class JwtServiceTests
{
    private readonly JwtService _jwtService;

    private readonly ApplicationUser _user;

    private readonly JwtSettings _settings;

    public JwtServiceTests()
    {
        _settings = new JwtSettings
        {
            Key = "ThisIsATestSecretKeyForJwtGeneration123!",
            Issuer = "TaskManagement.API",
            Audience = "TaskManagement.Client",
            ExpirationInMinutes = 60
        };

        _jwtService = new JwtService(
            Options.Create(_settings)
        );

        _user = new ApplicationUser
        {
            Id = "test-user-123",
            FullName = "Test User",
            Email = "test@gmail.com"
        };
    }

    [Fact]
    public void GenerateToken_ShouldReturnValidJwtToken()
    {
        // Act
        var tokenString = _jwtService.GenerateToken(
            _user,
            new List<string> { "Regular User" }
        );

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(tokenString));

        var handler = new JwtSecurityTokenHandler();

        Assert.True(handler.CanReadToken(tokenString));

        var token = handler.ReadJwtToken(tokenString);

        Assert.NotNull(token);
    }

    [Fact]
    public void GenerateToken_ShouldContainUserId()
    {
        // Act
        var token = GenerateAndReadToken();

        // Assert
        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.NameIdentifier
                && claim.Value == _user.Id
        );
    }

    [Fact]
    public void GenerateToken_ShouldContainUserNameAndEmail()
    {
        // Act
        var token = GenerateAndReadToken();

        // Assert
        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Name
                && claim.Value == _user.FullName
        );

        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Email
                && claim.Value == _user.Email
        );
    }

    [Fact]
    public void GenerateToken_ShouldContainUserRoles()
    {
        // Act
        var token = GenerateAndReadToken(
            new List<string> { "Admin", "Regular User" }
        );

        // Assert
        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Role
                && claim.Value == "Admin"
        );

        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Role
                && claim.Value == "Regular User"
        );
    }

    [Fact]
    public void GenerateToken_ShouldContainCorrectIssuerAndAudience()
    {
        // Act
        var token = GenerateAndReadToken();

        // Assert
        Assert.Equal(_settings.Issuer, token.Issuer);

        Assert.Contains(_settings.Audience, token.Audiences);
    }

    [Fact]
    public void GenerateToken_ShouldHaveCorrectExpiration()
    {
        // Arrange
        var beforeGeneration = DateTime.UtcNow;

        // Act
        var token = GenerateAndReadToken();

        var afterGeneration = DateTime.UtcNow;

        // Assert
        var expectedExpiration = TimeSpan.FromMinutes(
            _settings.ExpirationInMinutes
        );

        Assert.InRange(
            token.ValidTo,
            beforeGeneration.Add(expectedExpiration).AddSeconds(-2),
            afterGeneration.Add(expectedExpiration).AddSeconds(2)
        );
    }

    private JwtSecurityToken GenerateAndReadToken(
        IList<string>? roles = null)
    {
        var tokenString = _jwtService.GenerateToken(
            _user,
            roles ?? new List<string> { "Regular User" }
        );

        return new JwtSecurityTokenHandler()
            .ReadJwtToken(tokenString);
    }
}
