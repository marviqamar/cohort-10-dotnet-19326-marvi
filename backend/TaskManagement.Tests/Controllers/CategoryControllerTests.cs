
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManagement.API.Controllers;
using TaskManagement.API.Data;
using TaskManagement.API.DTOs.Categories;
using TaskManagement.API.Models;

namespace TaskManagement.Tests.Controllers;

public class CategoryControllerTests
{
    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task GetCategories_ShouldReturnCategoriesSortedByName()
    {
        using var context = CreateContext();

        context.Categories.AddRange(
            new Category { Name = "Work" },
            new Category { Name = "Personal" },
            new Category { Name = "Study" }
        );

        await context.SaveChangesAsync();

        var controller = new CategoryController(context);

        var result = await controller.GetCategories();

        var okResult = Assert.IsType<OkObjectResult>(result);
        var categories = Assert.IsType<List<CategoryResponseDto>>(
            okResult.Value
        );

        Assert.Equal(3, categories.Count);
        Assert.Equal(
            new[] { "Personal", "Study", "Work" },
            categories.Select(c => c.Name).ToArray()
        );
    }

    [Fact]
    public async Task GetCategory_WithExistingId_ShouldReturnCategory()
    {
        using var context = CreateContext();

        var category = new Category
        {
            Name = "Work",
            Description = "Work-related tasks"
        };

        context.Categories.Add(category);
        await context.SaveChangesAsync();

        var controller = new CategoryController(context);

        var result = await controller.GetCategory(category.Id);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CategoryResponseDto>(okResult.Value);

        Assert.Equal(category.Id, response.Id);
        Assert.Equal("Work", response.Name);
        Assert.Equal("Work-related tasks", response.Description);
    }

    [Fact]
    public async Task GetCategory_WithNonExistingId_ShouldReturnNotFound()
    {
        using var context = CreateContext();

        var controller = new CategoryController(context);

        var result = await controller.GetCategory(999);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task CreateCategory_WithValidData_ShouldCreateCategory()
    {
        using var context = CreateContext();

        var controller = new CategoryController(context);

        var dto = new CreateCategoryDto
        {
            Name = "  Work  ",
            Description = "  Work-related tasks  "
        };

        var result = await controller.CreateCategory(dto);

        var createdResult = Assert.IsType<CreatedAtActionResult>(result);
        var response = Assert.IsType<CategoryResponseDto>(
            createdResult.Value
        );

        Assert.Equal("Work", response.Name);
        Assert.Equal("Work-related tasks", response.Description);

        var savedCategory = await context.Categories.FirstOrDefaultAsync();

        Assert.NotNull(savedCategory);
        Assert.Equal("Work", savedCategory.Name);
    }

    [Fact]
    public async Task CreateCategory_WithDuplicateName_ShouldReturnBadRequest()
    {
        using var context = CreateContext();

        context.Categories.Add(new Category
        {
            Name = "Work"
        });

        await context.SaveChangesAsync();

        var controller = new CategoryController(context);

        var dto = new CreateCategoryDto
        {
            Name = "work"
        };

        var result = await controller.CreateCategory(dto);

        Assert.IsType<BadRequestObjectResult>(result);

        Assert.Equal(1, await context.Categories.CountAsync());
    }

    [Fact]
    public async Task UpdateCategory_WithValidData_ShouldUpdateCategory()
    {
        using var context = CreateContext();

        var category = new Category
        {
            Name = "Work",
            Description = "Old description"
        };

        context.Categories.Add(category);
        await context.SaveChangesAsync();

        var controller = new CategoryController(context);

        var dto = new UpdateCategoryDto
        {
            Name = "  Professional  ",
            Description = "  Updated description  "
        };

        var result = await controller.UpdateCategory(category.Id, dto);

        Assert.IsType<OkObjectResult>(result);

        var updatedCategory = await context.Categories.FindAsync(category.Id);

        Assert.NotNull(updatedCategory);
        Assert.Equal("Professional", updatedCategory.Name);
        Assert.Equal("Updated description", updatedCategory.Description);
    }

    [Fact]
    public async Task UpdateCategory_WithNonExistingId_ShouldReturnNotFound()
    {
        using var context = CreateContext();

        var controller = new CategoryController(context);

        var dto = new UpdateCategoryDto
        {
            Name = "Work"
        };

        var result = await controller.UpdateCategory(999, dto);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task UpdateCategory_WithDuplicateName_ShouldReturnBadRequest()
    {
        using var context = CreateContext();

        var firstCategory = new Category { Name = "Work" };
        var secondCategory = new Category { Name = "Personal" };

        context.Categories.AddRange(firstCategory, secondCategory);
        await context.SaveChangesAsync();

        var controller = new CategoryController(context);

        var dto = new UpdateCategoryDto
        {
            Name = "work"
        };

        var result = await controller.UpdateCategory(
            secondCategory.Id,
            dto
        );

        Assert.IsType<BadRequestObjectResult>(result);

        var unchangedCategory = await context.Categories.FindAsync(
            secondCategory.Id
        );

        Assert.NotNull(unchangedCategory);
        Assert.Equal("Personal", unchangedCategory.Name);
    }

    [Fact]
    public async Task DeleteCategory_WithExistingId_ShouldDeleteCategory()
    {
        using var context = CreateContext();

        var category = new Category
        {
            Name = "Work"
        };

        context.Categories.Add(category);
        await context.SaveChangesAsync();

        var controller = new CategoryController(context);

        var result = await controller.DeleteCategory(category.Id);

        Assert.IsType<OkObjectResult>(result);

        var deletedCategory = await context.Categories.FindAsync(category.Id);

        Assert.Null(deletedCategory);
    }

    [Fact]
    public async Task DeleteCategory_WithNonExistingId_ShouldReturnNotFound()
    {
        using var context = CreateContext();

        var controller = new CategoryController(context);

        var result = await controller.DeleteCategory(999);

        Assert.IsType<NotFoundObjectResult>(result);
    }
}
