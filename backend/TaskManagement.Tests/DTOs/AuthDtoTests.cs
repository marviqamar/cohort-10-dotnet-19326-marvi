
using System.ComponentModel.DataAnnotations;
using TaskManagement.API.DTOs.Auth;

namespace TaskManagement.Tests.DTOs;

public class AuthDtoTests
{
    private static List<ValidationResult> ValidateModel(object model)
    {
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(
            model,
            new ValidationContext(model),
            results,
            validateAllProperties: true
        );

        return results;
    }

    // Registration DTO tests

    [Fact]
    public void RegisterDto_WithValidGmail_ShouldPassValidation()
    {
        var dto = new RegisterDto
        {
            Email = "user@gmail.com",
            FullName = "Test User",
            Password = "Password@123"
        };

        Assert.Empty(ValidateModel(dto));
    }

    [Theory]
    [InlineData("user@yahoo.com")]
    [InlineData("user@hotmail.com")]
    [InlineData("invalid-email")]
    public void RegisterDto_WithInvalidEmail_ShouldFailValidation(string email)
    {
        var dto = new RegisterDto
        {
            Email = email,
            FullName = "Test User",
            Password = "Password@123"
        };

        Assert.NotEmpty(ValidateModel(dto));
    }

    [Fact]
    public void RegisterDto_WithMissingRequiredFields_ShouldFailValidation()
    {
        var dto = new RegisterDto();

        Assert.NotEmpty(ValidateModel(dto));
    }

    [Fact]
    public void RegisterDto_WithShortPassword_ShouldFailValidation()
    {
        var dto = new RegisterDto
        {
            Email = "user@gmail.com",
            FullName = "Test User",
            Password = "Pass1!"
        };

        Assert.NotEmpty(ValidateModel(dto));
    }

    [Fact]
    public void RegisterDto_WithNameExceedingMaxLength_ShouldFailValidation()
    {
        var dto = new RegisterDto
        {
            Email = "user@gmail.com",
            FullName = new string('A', 101),
            Password = "Password@123"
        };

        Assert.NotEmpty(ValidateModel(dto));
    }

    // Login DTO tests

    [Fact]
    public void LoginDto_WithValidCredentials_ShouldPassValidation()
    {
        var dto = new LoginDto
        {
            Email = "user@gmail.com",
            Password = "Password@123"
        };

        Assert.Empty(ValidateModel(dto));
    }

    [Fact]
    public void LoginDto_WithInvalidEmail_ShouldFailValidation()
    {
        var dto = new LoginDto
        {
            Email = "invalid-email",
            Password = "Password@123"
        };

        Assert.NotEmpty(ValidateModel(dto));
    }

    [Fact]
    public void LoginDto_WithMissingCredentials_ShouldFailValidation()
    {
        var dto = new LoginDto();

        Assert.NotEmpty(ValidateModel(dto));
    }
}
