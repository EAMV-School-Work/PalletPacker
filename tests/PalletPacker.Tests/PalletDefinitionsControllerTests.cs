using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Entities;
using PalletPacker.Web.Controllers;
using PalletPacker.Web.Models.PalletDefinitions;

namespace PalletPacker.Tests;

public class PalletDefinitionsControllerTests
{
    [Fact]
    public async Task Index_HidesArchivedDefinitionsByDefault()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        database.Context.PalletDefinitions.AddRange(
            TestDataFactory.PalletDefinition(name: "Active"),
            ArchivedPalletDefinition("Archived"));
        await database.Context.SaveChangesAsync();

        var result = await new PalletDefinitionsController(database.Context).Index();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<PalletDefinitionIndexViewModel>(view.Model);
        Assert.False(model.ShowArchived);
        Assert.Equal("Active", Assert.Single(model.Definitions).Name);
    }

    [Fact]
    public async Task Index_IncludesArchivedDefinitionsWhenRequested()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        database.Context.PalletDefinitions.AddRange(
            TestDataFactory.PalletDefinition(name: "Zulu"),
            ArchivedPalletDefinition("Alpha"));
        await database.Context.SaveChangesAsync();

        var result = await new PalletDefinitionsController(database.Context)
            .Index(showArchived: true);

        var model = Assert.IsType<PalletDefinitionIndexViewModel>(
            Assert.IsType<ViewResult>(result).Model);
        Assert.True(model.ShowArchived);
        Assert.Equal(["Alpha", "Zulu"], model.Definitions.Select(item => item.Name));
    }

    [Fact]
    public async Task Create_RejectsUnknownPalletType()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var input = ValidInput();
        input.PalletTypeCode = "unknown-type";

        var controller = new PalletDefinitionsController(database.Context);
        var result = await controller.Create(input);

        Assert.IsType<ViewResult>(result);
        Assert.NotEmpty(controller.ModelState[nameof(input.PalletTypeCode)]!.Errors);
        Assert.Empty(await database.Context.PalletDefinitions.ToListAsync());
        Assert.NotEmpty(input.PalletTypeOptions);
    }

    [Fact]
    public async Task Create_SavesValidDefinitionAsNotArchived()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var input = ValidInput();

        var result = await new PalletDefinitionsController(database.Context).Create(input);

        Assert.Equal(nameof(PalletDefinitionsController.Index),
            Assert.IsType<RedirectToActionResult>(result).ActionName);
        var definition = await database.Context.PalletDefinitions.SingleAsync();
        Assert.Equal(input.Name, definition.Name);
        Assert.Equal(input.PalletTypeCode, definition.PalletTypeCode);
        Assert.False(definition.IsArchived);
        Assert.Equal(input.IsActive, definition.IsActive);
    }

    [Fact]
    public async Task Edit_ReturnsBadRequestWhenRouteIdDoesNotMatchFormId()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var input = ValidInput();
        input.Id = 2;

        var result = await new PalletDefinitionsController(database.Context)
            .Edit(id: 1, input);

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task Edit_RejectsUnknownPalletTypeAndKeepsDefinitionUnchanged()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var definition = TestDataFactory.PalletDefinition();
        database.Context.PalletDefinitions.Add(definition);
        await database.Context.SaveChangesAsync();
        var input = ValidInput();
        input.Id = definition.Id;
        input.PalletTypeCode = "unknown-type";
        var controller = new PalletDefinitionsController(database.Context);

        var result = await controller.Edit(definition.Id, input);

        Assert.IsType<ViewResult>(result);
        Assert.NotEmpty(controller.ModelState[nameof(input.PalletTypeCode)]!.Errors);
        Assert.NotEmpty(input.PalletTypeOptions);
        Assert.Equal(PalletTypeCatalog.StandardWood, definition.PalletTypeCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edit_ReturnsNotFoundForMissingOrArchivedDefinition(bool archived)
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var definition = archived
            ? ArchivedPalletDefinition()
            : TestDataFactory.PalletDefinition();
        database.Context.PalletDefinitions.Add(definition);
        await database.Context.SaveChangesAsync();
        var id = definition.Id;

        var requestedId = archived ? id : id + 1;
        var result = await new PalletDefinitionsController(database.Context)
            .Edit(requestedId);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_UpdatesDefinitionWithoutChangingArchiveStatus()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var definition = TestDataFactory.PalletDefinition();
        database.Context.PalletDefinitions.Add(definition);
        await database.Context.SaveChangesAsync();

        var input = ValidInput();
        input.Id = definition.Id;
        input.Name = "Updated name";
        input.LengthMm = 1400;
        input.IsActive = false;

        var result = await new PalletDefinitionsController(database.Context)
            .Edit(definition.Id, input);

        Assert.IsType<RedirectToActionResult>(result);
        var saved = await database.Context.PalletDefinitions
            .SingleAsync(item => item.Id == definition.Id);
        Assert.Equal("Updated name", saved.Name);
        Assert.Equal(1400, saved.LengthMm);
        Assert.False(saved.IsActive);
        Assert.False(saved.IsArchived);
    }

    [Fact]
    public async Task ArchiveAndUnarchive_UpdateStatusAndPreserveFilter()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();
        var definition = TestDataFactory.PalletDefinition();
        database.Context.PalletDefinitions.Add(definition);
        await database.Context.SaveChangesAsync();
        var controller = new PalletDefinitionsController(database.Context);

        var archiveResult = await controller.Archive(definition.Id, showArchived: true);

        var archived = Assert.IsType<RedirectToActionResult>(archiveResult);
        Assert.Equal(nameof(PalletDefinitionsController.Index), archived.ActionName);
        Assert.Equal(true, archived.RouteValues!["showArchived"]);
        Assert.True(definition.IsArchived);

        var unarchiveResult = await controller.Unarchive(definition.Id, showArchived: true);

        Assert.IsType<RedirectToActionResult>(unarchiveResult);
        Assert.False(definition.IsArchived);
    }

    [Fact]
    public async Task Archive_ReturnsNotFoundForMissingDefinition()
    {
        await using var database = await SqliteTestDatabase.CreateAsync();

        var result = await new PalletDefinitionsController(database.Context)
            .Archive(999, showArchived: false);

        Assert.IsType<NotFoundResult>(result);
    }

    private static PalletDefinition ArchivedPalletDefinition(string name = "Archived pallet")
    {
        var definition = TestDataFactory.PalletDefinition(name);
        definition.IsArchived = true;
        return definition;
    }

    private static PalletDefinitionFormViewModel ValidInput()
    {
        return new PalletDefinitionFormViewModel
        {
            Name = "Controller test pallet",
            PalletTypeCode = PalletTypeCatalog.StandardWood,
            LengthMm = 1200,
            WidthMm = 800,
            HeightMm = 144,
            OwnWeightKg = 25m,
            MaxWeightKg = 500m,
            MaxHeightMm = 2000,
            AllowedOverhangMm = 0,
            SelectionWeight = 1m,
            IsActive = true
        };
    }
}
