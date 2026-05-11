using BullMonitor.Data.Abstractions.Commands;
using FluentAssertions;
using Xunit;

namespace BullMonitor.Data.EF.Tests;

public class QueryCommandTests
{
    private record TestEntity(int Id, string Name, DateOnly Date);
    private record TestProjection(string Name);

    [Fact]
    public void IdentityProjection_QueryCommandT_SetsProjectionToIdentity()
    {
        var command = new QueryCommand<TestEntity>();
        var entity = new TestEntity(1, "Apple", new DateOnly(2025, 1, 1));

        var projected = command.Projection.Compile()(entity);

        projected.Should().BeSameAs(entity);
    }

    [Fact]
    public void CustomProjection_QueryCommandTTProjection_ProjectsCorrectly()
    {
        var command = new QueryCommand<TestEntity, TestProjection>
        {
            Projection = e => new TestProjection(e.Name)
        };
        var entity = new TestEntity(1, "Apple", new DateOnly(2025, 1, 1));

        var projected = command.Projection.Compile()(entity);

        projected.Should().Be(new TestProjection("Apple"));
    }

    [Fact]
    public void AddCondition_AccumulatesMultipleConditions()
    {
        var command = new QueryCommand<TestEntity>();
        command.AddCondition(e => e.Id > 0);
        command.AddCondition(e => e.Name != "");

        command.Conditions.Should().HaveCount(2);
    }

    [Fact]
    public void AddOrder_AccumulatesMultipleOrders()
    {
        var command = new QueryCommand<TestEntity>();
        command.AddOrder(true, e => e.Date);
        command.AddOrder(false, e => e.Name);

        command.Orders.Should().HaveCount(2);
        command.Orders[0].descending.Should().BeTrue();
        command.Orders[1].descending.Should().BeFalse();
    }

    [Fact]
    public void AddIncludes_AccumulatesIncludes()
    {
        var command = new QueryCommand<TestEntity>();
        command.AddIncludes(e => e.Name);

        command.Includes.Should().HaveCount(1);
    }

    [Fact]
    public void SkipAndTake_AreSetViaInitializer()
    {
        var command = new QueryCommand<TestEntity> { Skip = 10, Take = 50 };

        command.Skip.Should().Be(10);
        command.Take.Should().Be(50);
    }

    [Fact]
    public void MutatingMethods_ModifyCommandInPlace()
    {
        var command = new QueryCommand<TestEntity>();

        command.AddCondition(e => e.Id > 0);
        command.AddOrder(true, e => e.Date);
        command.AddIncludes(e => e.Name);

        command.Conditions.Should().HaveCount(1);
        command.Orders.Should().HaveCount(1);
        command.Includes.Should().HaveCount(1);
    }

    [Fact]
    public void DefaultSkipAndTake_AreZero()
    {
        var command = new QueryCommand<TestEntity>();

        command.Skip.Should().Be(0);
        command.Take.Should().Be(0);
    }
}
