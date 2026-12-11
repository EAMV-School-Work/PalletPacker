using PalletPacker.Core.Entities;
using PalletPacker.Core.Optimization;

namespace PalletPacker.Tests;

public class PalletOptimizationTests
{
    [Fact]
    public void ElementPackingGroupBuilder_CreatesOneUnitPerElementAndRetainsNormalizedMarks()
    {
        var groups = ElementPackingGroupBuilder.Build(
        [
            Element("d", mark: " Batch-1 "),
            Element("c", mark: "batch-1"),
            Element("b", mark: "Batch-1"),
            Element("a"),
            Element("e", mark: "   ")
        ]);

        Assert.Equal(5, groups.Count);
        Assert.Equal(["a", "e", "b", "d", "c"],
            groups.Select(group => Assert.Single(group.Elements).Id));
        Assert.Equal([null, null, "Batch-1", "Batch-1", "batch-1"],
            groups.Select(group => group.Mark));
    }

    [Fact]
    public void ElementPackingGroupBuilder_RejectsNullElement()
    {
        Assert.Throws<ArgumentException>(() =>
            ElementPackingGroupBuilder.Build([Element("one"), null!]));
    }

    [Fact]
    public void OrderPackingPreprocessor_FindsEligiblePalletsPerElementInsteadOfPerMark()
    {
        var aFrame = Pallet(1, "a-frame");
        var wood = Pallet(2, "wood");
        var order = new Order
        {
            Id = "order-1",
            Elements =
            [
                Element("marked-1", mark: "A", allowedTypes: ["a-frame", "wood"]),
                Element("marked-2", mark: "A", allowedTypes: ["a-frame"]),
                Element("unmarked", allowedTypes: ["wood"])
            ]
        };

        var preparation = OrderPackingPreprocessor.Prepare(order, [aFrame, wood]);

        Assert.Equal(3, preparation.Units.Count);
        var firstMarkedUnit = Assert.Single(preparation.Units, unit => unit.Elements[0].Id == "marked-1");
        Assert.Equal([aFrame.Id, wood.Id], firstMarkedUnit.EligiblePalletDefinitions.Select(definition => definition.Id));
        var secondMarkedUnit = Assert.Single(preparation.Units, unit => unit.Elements[0].Id == "marked-2");
        Assert.Equal([aFrame.Id], secondMarkedUnit.EligiblePalletDefinitions.Select(definition => definition.Id));
        Assert.All(preparation.Units, unit => Assert.Single(unit.Elements));
        Assert.Empty(preparation.UnplaceableUnits);
    }

    [Fact]
    public void OrderPackingPreprocessor_DoesNotApplySoloConstraintToOtherElementsWithSameMark()
    {
        var order = new Order
        {
            Id = "order-1",
            Elements =
            [
                Element("one", mark: "same", maxOtherElementsOnPallet: 0),
                Element("two", mark: "same", maxOtherElementsOnPallet: 5)
            ]
        };

        var preparation = OrderPackingPreprocessor.Prepare(order, [Pallet(1, "wood")]);

        Assert.Empty(preparation.UnplaceableUnits);
        var soloUnit = Assert.Single(preparation.Units, unit => unit.Elements[0].Id == "one");
        var shareableUnit = Assert.Single(preparation.Units, unit => unit.Elements[0].Id == "two");
        Assert.True(soloUnit.MustBeAlone);
        Assert.False(shareableUnit.MustBeAlone);
    }

    [Fact]
    public void OrderPackingPreprocessor_DescribesAnUnmarkedSingletonAsAnElement()
    {
        var preparation = OrderPackingPreprocessor.Prepare(
            new Order { Id = "order-1", Elements = [Element("single", allowedTypes: ["steel"])] },
            [Pallet(1, "wood")]);

        var issue = Assert.Single(Assert.Single(preparation.UnplaceableUnits).Issues);
        Assert.Contains("for element 'single'", issue);
        Assert.DoesNotContain("packing group", issue);
    }

    [Fact]
    public void PalletLoadCandidateBuilder_RejectsCombiningUnitsWhenOneMustBeAlone()
    {
        var definition = Pallet(1, "wood");
        var units = new[]
        {
            PrepareUnit(Element("solo", maxOtherElementsOnPallet: 0), definition),
            PrepareUnit(Element("other", maxOtherElementsOnPallet: 5), definition)
        };

        var result = PalletLoadCandidateBuilder.TryCreate(units, definition);

        Assert.False(result.IsValid);
        Assert.Null(result.Candidate);
        Assert.Contains("allows at most 0 other", result.Reason);
    }

    [Fact]
    public void PalletLoadCandidateBuilder_PassesOnlyHardCompatibleElementsToColumnPlanning()
    {
        var definition = Pallet(1, "wood");
        var preparation = OrderPackingPreprocessor.Prepare(
            new Order
            {
                Id = "order-1",
                Elements =
                [
                    Element("one", mark: "same", maxOtherElementsOnPallet: 2),
                    Element("two", mark: "same", maxOtherElementsOnPallet: 2),
                    Element("three", maxOtherElementsOnPallet: 2)
                ]
            },
            [definition]);

        var units = preparation.Units;
        var load = PalletLoadCandidateBuilder.TryCreate(units, definition);
        Assert.True(load.IsValid);
        Assert.Equal(3, load.Candidate!.Elements.Count);

        var columns = new PalletColumnCandidatePlanner().CreateCandidates(
            load.Candidate,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings());

        Assert.NotEmpty(columns);
        Assert.All(columns, candidate => Assert.Equal(3, candidate.ElementCount));
    }

    [Fact]
    public void PalletLoadCandidateBuilder_RejectsUnitsWithoutSharedPalletDefinition()
    {
        var woodDefinition = Pallet(1, "wood");
        var aFrameDefinition = Pallet(2, "a-frame");
        var units = new[]
        {
            PrepareUnit(Element("wood-only", maxOtherElementsOnPallet: 5, allowedTypes: ["wood"]), woodDefinition),
            PrepareUnit(Element("a-frame-only", maxOtherElementsOnPallet: 5, allowedTypes: ["a-frame"]), aFrameDefinition)
        };

        var result = PalletLoadCandidateBuilder.TryCreate(units, woodDefinition);

        Assert.False(result.IsValid);
        Assert.Contains("not allowed for every element", result.Reason);
    }

    [Fact]
    public void OrderPalletPartitionPlanner_CombinesCompatibleUnitsBeforeColumnPlanning()
    {
        var wood = Pallet(1, "wood", selectionWeight: 1m);
        var steel = Pallet(2, "steel", selectionWeight: 2m);
        var order = new Order
        {
            Id = "order-1",
            Elements =
            [
                Element("a", maxOtherElementsOnPallet: 5, allowedTypes: ["wood", "steel"]),
                Element("b", maxOtherElementsOnPallet: 5, allowedTypes: ["steel"]),
                Element("c", maxOtherElementsOnPallet: 5, allowedTypes: ["wood", "steel"])
            ]
        };
        var prepared = OrderPackingPreprocessor.Prepare(order, [wood, steel]);

        var partition = new OrderPalletPartitionPlanner().Plan(prepared);

        var load = Assert.Single(partition.Loads);
        Assert.Equal(3, load.Elements.Count);
        Assert.Equal(steel.Id, load.PalletDefinition.Id);
        Assert.Empty(partition.UnplaceableUnits);

        var columnCandidates = new PalletColumnCandidatePlanner().CreateCandidates(
            load,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings());
        Assert.NotEmpty(columnCandidates);
        Assert.All(columnCandidates, candidate => Assert.Equal(3, candidate.ElementCount));
    }

    [Fact]
    public void OrderPalletPartitionPlanner_SeparatesSoloElementAndKeepsOtherUnitsTogether()
    {
        var definition = Pallet(1, "wood");
        var order = new Order
        {
            Id = "order-1",
            Elements =
            [
                Element("solo", maxOtherElementsOnPallet: 0),
                Element("other-1", maxOtherElementsOnPallet: 5),
                Element("other-2", maxOtherElementsOnPallet: 5)
            ]
        };

        var partition = new OrderPalletPartitionPlanner().Plan(
            OrderPackingPreprocessor.Prepare(order, [definition]));

        Assert.Equal(2, partition.Loads.Count);
        var soloLoad = Assert.Single(partition.Loads, load => load.Elements.Any(element => element.Id == "solo"));
        Assert.Equal("solo", Assert.Single(soloLoad.Elements).Id);
        var sharedLoad = Assert.Single(partition.Loads, load => load.Elements.Count == 2);
        Assert.Equal(2, sharedLoad.Elements.Count);
    }

    [Fact]
    public void OrderPalletPartitionPlanner_SeparatesUnitsWithDisjointPalletTypeRequirements()
    {
        var wood = Pallet(1, "wood");
        var aFrame = Pallet(2, "a-frame");
        var order = new Order
        {
            Id = "order-1",
            Elements =
            [
                Element("wood-only", allowedTypes: ["wood"]),
                Element("a-frame-only", allowedTypes: ["a-frame"])
            ]
        };

        var partition = new OrderPalletPartitionPlanner().Plan(
            OrderPackingPreprocessor.Prepare(order, [wood, aFrame]));

        Assert.Equal(2, partition.Loads.Count);
        Assert.Contains(partition.Loads, load => load.PalletDefinition.Id == wood.Id);
        Assert.Contains(partition.Loads, load => load.PalletDefinition.Id == aFrame.Id);
        Assert.Empty(partition.UnplaceableUnits);
    }

    [Fact]
    public void OrderPackingPlanGenerator_ReturnsCoordinatesForEveryElementInACompletePlan()
    {
        var definition = Pallet(1, "wood");
        definition.Name = "Wood standard";
        var order = new Order
        {
            Id = "order-plan",
            Elements =
            [
                Element("a", heightMm: 300, widthMm: 100, lengthMm: 300),
                Element("b", heightMm: 200, widthMm: 100, lengthMm: 300)
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [definition],
            new PalletOptimizationSettings());

        Assert.True(result.IsComplete);
        var pallet = Assert.Single(result.Pallets);
        Assert.Equal("order-plan", result.OrderId);
        Assert.Equal("Wood standard", pallet.PalletDefinitionName);
        Assert.Equal(2, pallet.Elements.Count);
        Assert.Equal(["a", "b"], pallet.Elements.Select(element => element.ElementId).OrderBy(id => id));
        Assert.All(pallet.Elements, element => Assert.True(element.Ymm >= definition.HeightMm));
        Assert.Empty(result.UnpackedElements);
    }

    [Fact]
    public void OrderPackingPlanGenerator_UsesMultiplePalletsForDisjointTypeRequirements()
    {
        var definitions = new[] { Pallet(1, "wood"), Pallet(2, "a-frame") };
        var order = new Order
        {
            Id = "order-mixed-types",
            Elements =
            [
                Element("wood-part", allowedTypes: ["wood"]),
                Element("frame-part", allowedTypes: ["a-frame"])
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            definitions,
            new PalletOptimizationSettings());

        Assert.True(result.IsComplete);
        Assert.Equal(2, result.Pallets.Count);
        Assert.Contains(result.Pallets, pallet => pallet.PalletTypeCode == "wood");
        Assert.Contains(result.Pallets, pallet => pallet.PalletTypeCode == "a-frame");
    }

    [Fact]
    public void OrderPackingPlanGenerator_SplitsMatchingMarksAcrossDisjointPalletTypes()
    {
        var wood = Pallet(1, "wood");
        var aFrame = Pallet(2, "a-frame");
        var order = new Order
        {
            Id = "order-marked-types",
            Elements =
            [
                Element("wood-part", mark: "location-1", allowedTypes: ["wood"]),
                Element("frame-part-1", mark: "location-1", allowedTypes: ["a-frame"]),
                Element("frame-part-2", mark: "location-1", allowedTypes: ["a-frame"])
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [wood, aFrame],
            new PalletOptimizationSettings());

        Assert.True(result.IsComplete);
        Assert.Single(result.Pallets, pallet => pallet.PalletTypeCode == "wood");
        var manualFrame = Assert.Single(result.Pallets, pallet =>
            pallet.PalletTypeCode == "a-frame" && pallet.RequiresManualPlacement);
        Assert.Equal(["frame-part-1", "frame-part-2"], manualFrame.ManualElementIds);
        Assert.Empty(result.UnpackedElements);
    }

    [Fact]
    public void OrderPackingPlanGenerator_RecommendsSpecialPalletTypeWithoutAssumingElementsSharePhysicalPallet()
    {
        var aFrame = Pallet(1, "a-frame");
        aFrame.MaxWeightKg = 10m;
        var order = new Order
        {
            Id = "order-manual-type-recommendation",
            Elements =
            [
                Element("frame-1", weightKg: 20m, mark: "same", maxOtherElementsOnPallet: 0, allowedTypes: ["a-frame"]),
                Element("frame-2", weightKg: 20m, mark: "same", maxOtherElementsOnPallet: 0, allowedTypes: ["a-frame"])
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [aFrame],
            new PalletOptimizationSettings());

        Assert.True(result.IsComplete);
        var recommendation = Assert.Single(result.Pallets);
        Assert.True(recommendation.RequiresManualPlacement);
        Assert.Equal(["frame-1", "frame-2"], recommendation.ManualElementIds);
        Assert.Empty(recommendation.Elements);
    }

    [Fact]
    public void OrderPackingPlanGenerator_PrefersAnExistingLoadWithTheSameMark()
    {
        var wood = Pallet(1, "wood", selectionWeight: 1m);
        var steel = Pallet(2, "steel", selectionWeight: 10m);
        var order = new Order
        {
            Id = "order-mark-affinity",
            Elements =
            [
                Element("a-mark-a-wood", mark: "A", allowedTypes: ["wood"]),
                Element("b-mark-b-steel", mark: "B", allowedTypes: ["steel"]),
                Element("c-mark-a-either", mark: "A", allowedTypes: ["wood", "steel"])
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [wood, steel],
            new PalletOptimizationSettings());

        Assert.True(result.IsComplete);
        Assert.Equal(2, result.Pallets.Count);
        var woodPallet = Assert.Single(result.Pallets, pallet => pallet.PalletTypeCode == "wood");
        var steelPallet = Assert.Single(result.Pallets, pallet => pallet.PalletTypeCode == "steel");
        Assert.Equal(["a-mark-a-wood", "c-mark-a-either"],
            woodPallet.Elements.Select(element => element.ElementId).OrderBy(id => id, StringComparer.Ordinal));
        Assert.Equal(["b-mark-b-steel"], steelPallet.Elements.Select(element => element.ElementId));
    }

    [Fact]
    public void OrderPackingPlanGenerator_SplitsSameMarkWhenPalletElementLimitIsReached()
    {
        var definition = Pallet(1, "wood");
        var order = new Order
        {
            Id = "order-mark-count-limit",
            Elements =
            [
                Element("first", mark: "same", maxOtherElementsOnPallet: 1),
                Element("second", mark: "same", maxOtherElementsOnPallet: 1),
                Element("third", mark: "same", maxOtherElementsOnPallet: 1)
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [definition],
            new PalletOptimizationSettings());

        Assert.True(result.IsComplete);
        Assert.Equal(2, result.Pallets.Count);
        Assert.Equal(3, result.Pallets.Sum(pallet => pallet.Elements.Count));
        Assert.All(result.Pallets, pallet => Assert.InRange(pallet.Elements.Count, 1, 2));
    }

    [Fact]
    public void OrderPackingPlanGenerator_OpensAnotherPalletWhenSameMarkElementsCannotShareLayout()
    {
        var definition = Pallet(1, "wood");
        var order = new Order
        {
            Id = "order-mark-layout-limit",
            Elements =
            [
                Element("wide-1", mark: "same", heightMm: 100, widthMm: 700, lengthMm: 700),
                Element("wide-2", mark: "same", heightMm: 100, widthMm: 700, lengthMm: 700)
            ]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [definition],
            new PalletOptimizationSettings { MaxLayers = 1 });

        Assert.True(result.IsComplete);
        Assert.Equal(2, result.Pallets.Count);
        Assert.All(result.Pallets, pallet => Assert.Single(pallet.Elements));
        Assert.Empty(result.UnpackedElements);
    }

    [Fact]
    public void OrderPackingPlanGenerator_ReturnsPartialPlanWhenAnElementDoesNotFitAnyPallet()
    {
        var definition = Pallet(1, "wood");
        definition.LengthMm = 250;
        definition.WidthMm = 250;
        var order = new Order
        {
            Id = "order-partial",
            Elements = [Element("too-large", heightMm: 100, widthMm: 100, lengthMm: 400)]
        };

        var result = new OrderPackingPlanGenerator().Generate(
            order,
            [definition],
            new PalletOptimizationSettings());

        Assert.False(result.IsComplete);
        Assert.Empty(result.Pallets);
        var failure = Assert.Single(result.UnpackedElements);
        Assert.Equal("too-large", failure.ElementId);
        Assert.Equal(PackingFailureKind.ColumnLength, failure.Kind);
    }

    [Fact]
    public void OrderPackingPlanGenerator_UsesRotationSettingsAndAllowsLayingDownASingleton()
    {
        var definition = Pallet(1, "wood");
        definition.MaxHeightMm = 400;
        var order = new Order
        {
            Id = "order-rotation",
            Elements =
            [
                Element("heavy-tall-1", weightKg: 80m, heightMm: 500, widthMm: 100, lengthMm: 100, canRotate: true, mark: "pair"),
                Element("heavy-tall-2", weightKg: 80m, heightMm: 500, widthMm: 100, lengthMm: 100, canRotate: true, mark: "pair")
            ]
        };
        var generator = new OrderPackingPlanGenerator();

        var rotationNotAllowed = generator.Generate(
            order,
            [definition],
            new PalletOptimizationSettings
            {
                MaxRotationWeightKg = 50m,
                AllowRotationAboveMaxHeight = true
            });
        var rotationAllowed = generator.Generate(
            order,
            [definition],
            new PalletOptimizationSettings
            {
                MaxRotationWeightKg = 100m,
                AllowRotationAboveMaxHeight = true
            });
        var aboveHeightRotationDisabled = generator.Generate(
            order,
            [definition],
            new PalletOptimizationSettings
            {
                MaxRotationWeightKg = 100m,
                AllowRotationAboveMaxHeight = false
            });

        var placed = Assert.Single(rotationAllowed.Pallets).Elements;
        Assert.Equal(2, placed.Count);
        Assert.All(placed, element => Assert.True(element.IsTurned));

        Assert.True(rotationNotAllowed.IsComplete);
        Assert.Equal(2, rotationNotAllowed.Pallets.Count);
        Assert.All(rotationNotAllowed.Pallets.SelectMany(pallet => pallet.Elements), element =>
        {
            Assert.False(element.IsTurned);
            Assert.True(element.IsLaidDown);
        });

        Assert.True(aboveHeightRotationDisabled.IsComplete);
        Assert.Equal(2, aboveHeightRotationDisabled.Pallets.Count);
        var laidDown = aboveHeightRotationDisabled.Pallets.SelectMany(pallet => pallet.Elements);
        Assert.All(laidDown, element =>
        {
            Assert.False(element.IsTurned);
            Assert.True(element.IsLaidDown);
        });
    }

    [Fact]
    public void PalletEligibility_RequiresActiveUnarchivedDefinitionAllowedForEveryElement()
    {
        var group = new ElementPackingGroup(
            "same-load",
            [
                Element("one", allowedTypes: ["wood", "steel"]),
                Element("two", allowedTypes: ["wood"])
            ]);

        var definitions = new[]
        {
            Pallet(1, "wood", selectionWeight: 1m),
            Pallet(2, "wood", selectionWeight: 3m),
            Pallet(3, "steel", selectionWeight: 10m),
            Pallet(4, "wood", isActive: false),
            Pallet(5, "wood", isArchived: true)
        };

        var eligible = PalletEligibility.GetCompatibleDefinitions(group, definitions);

        Assert.Equal([1, 2], eligible.Select(definition => definition.Id));
    }

    [Theory]
    [InlineData(104, 100, 100, 100, 5, true)]
    [InlineData(102, 102, 100, 100, 5, true)]
    [InlineData(104, 96, 100, 100, 4, true)]
    [InlineData(104, 96, 100, 100, 3, false)]
    [InlineData(100, 100, 100, 100, 0, true)]
    [InlineData(101, 100, 100, 100, 0, false)]
    [InlineData(98, 97, 100, 100, -5, true)]
    [InlineData(102, 99, 100, 100, -5, false)]
    public void StackedElementFootprintRule_AppliesCombinedAxisDifference(
        int upperLength,
        int upperWidth,
        int supportLength,
        int supportWidth,
        decimal limitPercent,
        bool expected)
    {
        Assert.Equal(
            expected,
            StackedElementFootprintRule.IsAllowed(
                upperLength,
                upperWidth,
                supportLength,
                supportWidth,
                limitPercent));
    }

    [Fact]
    public void StackedElementFootprintRule_RejectsNonPositiveDimensions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            StackedElementFootprintRule.IsAllowed(0, 100, 100, 100, 5m));
    }

    [Fact]
    public void CenteredColumnLayoutPlanner_ReturnsCenteredPositionsWithEqualGaps()
    {
        var planned = CenteredColumnLayoutPlanner.TryPlan(
            [100, 200],
            availableAxisMm: 500,
            minimumSpacingMm: 50,
            out var offsets);

        Assert.True(planned);
        Assert.Equal([67, 233], offsets);
    }

    [Fact]
    public void CenteredColumnLayoutPlanner_ReturnsFalseWhenColumnsDoNotFit()
    {
        var planned = CenteredColumnLayoutPlanner.TryPlan(
            [200, 200],
            availableAxisMm: 450,
            minimumSpacingMm: 30,
            out var offsets);

        Assert.False(planned);
        Assert.Empty(offsets);
    }

    [Fact]
    public void CenteredColumnLayoutPlanner_EnforcesMinimumGapBetweenMultipleColumns()
    {
        var planned = CenteredColumnLayoutPlanner.TryPlan(
            [100, 100],
            availableAxisMm: 240,
            minimumSpacingMm: 20,
            out var offsets);

        Assert.False(planned);
        Assert.Empty(offsets);
    }

    [Fact]
    public void CenteredColumnLayoutPlanner_AcceptsNoColumns()
    {
        var planned = CenteredColumnLayoutPlanner.TryPlan(
            [],
            availableAxisMm: 100,
            minimumSpacingMm: 0,
            out var offsets);

        Assert.True(planned);
        Assert.Empty(offsets);
    }

    [Fact]
    public void PalletColumnPlanner_BalancesAddedElementsAcrossTheShortestColumns()
    {
        var elements = Enumerable.Range(1, 4)
            .Select(index => Element($"e{index}", weightKg: 20m, heightMm: 100))
            .ToArray();

        var planned = new PalletColumnPlanner().TryPlan(
            elements,
            targetColumnCount: 2,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings(),
            out var columns);

        Assert.True(planned);
        Assert.Equal([200, 200], columns.Select(column => column.HeightMm));
        Assert.All(columns, column => Assert.Equal(2, column.Elements.Count));
    }

    [Fact]
    public void PalletColumnPlanner_UsesTurnedOrientationWhenNeededForSupport()
    {
        var baseElement = Element("base", weightKg: 100m, heightMm: 100, widthMm: 100, lengthMm: 100);
        var upperElement = Element("upper", weightKg: 20m, heightMm: 100, widthMm: 100, lengthMm: 120, canRotate: true);

        var planned = new PalletColumnPlanner().TryPlan(
            [baseElement, upperElement],
            targetColumnCount: 1,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings(),
            out var columns);

        Assert.True(planned);
        Assert.True(columns[0].Elements[1].IsTurned);
    }

    [Fact]
    public void PalletColumnPlanner_RejectsStackedElementOverMaximumWeight()
    {
        var elements = new[]
        {
            Element("base", weightKg: 100m),
            Element("upper", weightKg: 51m)
        };

        var planned = new PalletColumnPlanner().TryPlan(
            elements,
            targetColumnCount: 1,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings { MaxStackedElementWeightKg = 50m },
            out var columns);

        Assert.False(planned);
        Assert.Empty(columns);
    }

    [Fact]
    public void PalletColumnPlanner_AppliesCumulativeWeightLimitToEverySupportingElement()
    {
        var elements = new[]
        {
            Element("base", weightKg: 10m),
            Element("middle", weightKg: 4m),
            Element("top", weightKg: 3m)
        };

        var planned = new PalletColumnPlanner().TryPlan(
            elements,
            targetColumnCount: 1,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings { MaxStackWeightPercentOfElementOwnWeight = 50m },
            out var columns);

        Assert.False(planned);
        Assert.Empty(columns);
    }

    [Fact]
    public void PalletColumnPlanner_EnforcesLayerAndStackHeightLimits()
    {
        var elements = new[]
        {
            Element("base", weightKg: 100m, heightMm: 100),
            Element("upper", weightKg: 10m, heightMm: 100)
        };
        var planner = new PalletColumnPlanner();

        var tooManyLayers = planner.TryPlan(
            elements,
            1,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings { MaxLayers = 1 },
            out _);
        var stackWithinLimit = planner.TryPlan(
            elements,
            1,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings { MaxStackingHeightMm = 150 },
            out _);

        Assert.False(tooManyLayers);
        Assert.True(stackWithinLimit);
    }

    [Fact]
    public void PalletColumnPlanner_DoesNotApplyStackingHeightToAnElementOnThePallet()
    {
        var element = Element("solo", heightMm: 100, widthMm: 80, lengthMm: 20);
        var planner = new PalletColumnPlanner();

        var settings = new PalletOptimizationSettings { MaxStackingHeightMm = 90 };
        var planned = planner.TryPlan(
            [element],
            1,
            PalletPlacementDirection.AlongLength,
            settings,
            out var columns);

        Assert.True(planned);
        Assert.False(Assert.Single(columns[0].Elements).IsLaidDown);
        Assert.False(planner.TryPlan(
            [element, Element("other", heightMm: 80)],
            2,
            PalletPlacementDirection.AlongLength,
            settings,
            out _));
    }

    [Fact]
    public void PalletColumnPlanner_RejectsInvalidColumnCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PalletColumnPlanner().TryPlan(
                [Element("one")],
                targetColumnCount: 2,
                PalletPlacementDirection.AlongLength,
                new PalletOptimizationSettings(),
                out _));
    }

    [Fact]
    public void PalletColumnCandidatePlanner_TriesPreferredCountsAndExposesBalanceMetrics()
    {
        var heights = new[] { 300, 250, 200, 160, 120, 100, 80, 60 };
        var elements = heights
            .Select((height, index) => Element($"e{index + 1}", weightKg: 20m, heightMm: height))
            .ToArray();

        var candidates = new PalletColumnCandidatePlanner().CreateCandidates(
            elements,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings
            {
                MaxStackWeightPercentOfElementOwnWeight = null,
                MaxLayers = null,
                MaxStackingHeightMm = null
            });

        Assert.Equal([5, 4, 6, 3, 7, 2, 8, 1], candidates.Select(candidate => candidate.TargetColumnCount));

        var fiveColumns = candidates[0];
        var fourColumns = candidates[1];

        Assert.Equal(8, fiveColumns.ElementCount);
        Assert.Equal(8, fourColumns.ElementCount);
        Assert.Equal([300, 250, 260, 240, 220], fiveColumns.Columns.Select(column => column.HeightMm));
        Assert.Equal([300, 330, 300, 340], fourColumns.Columns.Select(column => column.HeightMm));
        Assert.Equal(80, fiveColumns.ColumnHeightRangeMm);
        Assert.Equal(40, fourColumns.ColumnHeightRangeMm);
        Assert.Equal(8 * 20m, fiveColumns.TotalWeightKg);
    }

    [Fact]
    public void PalletColumnCandidatePlanner_CanUseMoreThanFiveColumnsWhenStackingIsForbidden()
    {
        var elements = Enumerable.Range(1, 7)
            .Select(index => Element($"e{index}", weightKg: 10m))
            .ToArray();

        var candidates = new PalletColumnCandidatePlanner().CreateCandidates(
            elements,
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings { MaxStackedElementWeightKg = 0m });

        var onlyCandidate = Assert.Single(candidates);
        Assert.Equal(7, onlyCandidate.TargetColumnCount);
        Assert.All(onlyCandidate.Columns, column => Assert.Single(column.Elements));
    }

    [Fact]
    public void PalletColumnCandidatePlanner_ReturnsNoCandidatesForAnEmptyOrder()
    {
        var candidates = new PalletColumnCandidatePlanner().CreateCandidates(
            [],
            PalletPlacementDirection.AlongLength,
            new PalletOptimizationSettings());

        Assert.Empty(candidates);
    }

    [Fact]
    public void PalletLayoutCandidatePlanner_CentersColumnsAndIncludesPalletInTotalHeightAndWeight()
    {
        var definition = Pallet(1, "wood");
        var elements = new[]
        {
            Element("one", weightKg: 20m, heightMm: 300, widthMm: 100, lengthMm: 300),
            Element("two", weightKg: 25m, heightMm: 400, widthMm: 100, lengthMm: 200)
        };
        var load = CreateLoadCandidate(elements, definition);
        var columns = new PalletColumnCandidate(
            2,
            [
                new PalletColumn([new OrientedElement(elements[0], 300, 300, 100, false, false)]),
                new PalletColumn([new OrientedElement(elements[1], 400, 200, 100, false, false)])
            ]);

        var result = new PalletLayoutCandidatePlanner().TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columns,
            new PalletOptimizationSettings());

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(550, result.Candidate!.TotalHeightMm);
        Assert.Equal(60m, result.Candidate.TotalWeightKg);
        Assert.Equal([267, 633], result.Candidate.Placements.Select(placement => placement.Zmm));
        Assert.Equal([450, 500], result.Candidate.Placements.Select(placement => placement.Xmm));
    }

    [Fact]
    public void PalletLayoutCandidatePlanner_PlacesTallestColumnsTowardTheSides()
    {
        var definition = Pallet(1, "wood");
        var heights = new[] { 100, 500, 300, 400, 200 };
        var elements = heights
            .Select((height, index) => Element($"e{index}", heightMm: height, widthMm: 100, lengthMm: 300))
            .ToArray();
        var load = CreateLoadCandidate(elements, definition);
        var columns = new PalletColumnCandidate(
            5,
            elements.Select(element => new PalletColumn(
                [new OrientedElement(element, element.HeightMm, element.LengthMm, element.WidthMm, false, false)])).ToArray());

        var result = new PalletLayoutCandidatePlanner().TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columns,
            new PalletOptimizationSettings());

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal([500, 300, 100, 200, 400],
            result.Candidate!.Placements.Select(placement => placement.Column.HeightMm));
    }

    [Fact]
    public void PalletLayoutCandidatePlanner_RejectsPalletHeightWeightAndHeightWidthLimitViolations()
    {
        var definition = Pallet(1, "wood");
        definition.MaxHeightMm = 700;
        definition.MaxWeightKg = 100m;
        var element = Element("one", weightKg: 60m, heightMm: 600, widthMm: 100, lengthMm: 300);
        var load = CreateLoadCandidate([element], definition);
        var columnCandidate = new PalletColumnCandidate(
            1,
            [new PalletColumn([new OrientedElement(element, 600, 300, 100, false, false)])]);
        var planner = new PalletLayoutCandidatePlanner();

        var heightResult = planner.TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columnCandidate,
            new PalletOptimizationSettings { MaxPackedPalletHeightMm = 700 });
        var weightResult = planner.TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columnCandidate,
            new PalletOptimizationSettings { MaxPackedPalletWeightKg = 65m });
        var factorResult = planner.TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columnCandidate,
            new PalletOptimizationSettings { MaxHeightWidthFactor = 0.5m });
        var palletDefinitionHeightResult = planner.TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columnCandidate,
            new PalletOptimizationSettings { MaxPackedPalletHeightMm = 1000 });

        Assert.False(heightResult.IsValid);
        Assert.Contains("højde", heightResult.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.False(palletDefinitionHeightResult.IsValid);
        Assert.Contains("højde", palletDefinitionHeightResult.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.False(weightResult.IsValid);
        Assert.Contains("vægt", weightResult.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.False(factorResult.IsValid);
        Assert.Contains("højde/bredde", factorResult.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PalletLayoutCandidatePlanner_AppliesOverhangAndMinimumSpacingWhenCheckingFit()
    {
        var definition = Pallet(1, "wood");
        definition.AllowedOverhangMm = 20;
        var elements = new[]
        {
            Element("one", heightMm: 100, widthMm: 520, lengthMm: 300),
            Element("two", heightMm: 100, widthMm: 520, lengthMm: 300)
        };
        var load = CreateLoadCandidate(elements, definition);
        var columns = new PalletColumnCandidate(
            2,
            elements.Select(element => new PalletColumn(
                [new OrientedElement(element, element.HeightMm, element.LengthMm, element.WidthMm, false, false)])).ToArray());
        var planner = new PalletLayoutCandidatePlanner();

        var tooMuchSpacing = planner.TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columns,
            new PalletOptimizationSettings { MinElementSpacingMm = 10 });
        var withOverhang = planner.TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columns,
            new PalletOptimizationSettings());

        Assert.False(tooMuchSpacing.IsValid);
        Assert.Equal(PackingFailureKind.ColumnSpacing, tooMuchSpacing.FailureKind);
        Assert.True(withOverhang.IsValid, withOverhang.Reason);
        Assert.Contains(withOverhang.Candidate!.Placements, placement => placement.Zmm < 0);
    }

    [Theory]
    [InlineData(600, 1, PackingFailureKind.ColumnWidth)]
    [InlineData(400, 2, PackingFailureKind.ColumnRowWidth)]
    public void PalletLayoutCandidatePlanner_DistinguishesWideColumnsFromInsufficientSpacing(
        int elementWidth, int count, PackingFailureKind expected)
    {
        var definition = Pallet(1, "wood");
        definition.WidthMm = 500;
        var elements = Enumerable.Range(1, count)
            .Select(index => Element($"element-{index}", widthMm: elementWidth))
            .ToArray();
        var load = CreateLoadCandidate(elements, definition);
        var columns = new PalletColumnCandidate(count, elements.Select(element =>
            new PalletColumn([new OrientedElement(element, 100, 100, elementWidth, false, false)])).ToArray());

        var result = new PalletLayoutCandidatePlanner().TryCreate(
            load,
            PalletPlacementDirection.AlongLength,
            columns,
            new PalletOptimizationSettings { MinElementSpacingMm = 10 });

        Assert.False(result.IsValid);
        Assert.Equal(expected, result.FailureKind);
    }

    private static Element Element(
        string id,
        decimal weightKg = 10m,
        int heightMm = 100,
        int widthMm = 100,
        int lengthMm = 100,
        string? mark = null,
        bool canRotate = false,
        int maxOtherElementsOnPallet = 10,
        string[]? allowedTypes = null)
    {
        return new Element
        {
            Id = id,
            WeightKg = weightKg,
            HeightMm = heightMm,
            WidthMm = widthMm,
            LengthMm = lengthMm,
            Mark = mark,
            CanRotate = canRotate,
            MaxOtherElementsOnPallet = maxOtherElementsOnPallet,
            AllowedPalletTypes = (allowedTypes ?? ["wood"])
                .Select(code => new PalletType { Code = code })
                .ToList()
        };
    }

    private static PalletDefinition Pallet(
        int id,
        string typeCode,
        decimal selectionWeight = 1m,
        bool isActive = true,
        bool isArchived = false)
    {
        return new PalletDefinition
        {
            Id = id,
            PalletTypeCode = typeCode,
            LengthMm = 1200,
            WidthMm = 1000,
            HeightMm = 150,
            MaxHeightMm = 2000,
            OwnWeightKg = 15m,
            MaxWeightKg = 1000m,
            AllowedOverhangMm = 0,
            SelectionWeight = selectionWeight,
            IsActive = isActive,
            IsArchived = isArchived
        };
    }

    private static PalletLoadCandidate CreateLoadCandidate(
        IReadOnlyList<Element> elements,
        PalletDefinition definition)
    {
        var prepared = OrderPackingPreprocessor.Prepare(
            new Order { Id = "layout-test-order", Elements = elements.ToList() },
            [definition]);
        var result = PalletLoadCandidateBuilder.TryCreate(prepared.Units, definition);

        Assert.True(result.IsValid, result.Reason);
        return result.Candidate!;
    }

    private static PalletPackingUnit PrepareUnit(Element element, PalletDefinition definition)
    {
        var order = new Order
        {
            Id = $"order-{element.Id}",
            Elements = [element]
        };

        return Assert.Single(OrderPackingPreprocessor.Prepare(order, [definition]).Units);
    }
}
