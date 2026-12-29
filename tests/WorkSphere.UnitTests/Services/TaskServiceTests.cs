using Microsoft.EntityFrameworkCore;
using Moq;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Application.Features.Tasks;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;
using WorkSphere.Infrastructure.Persistence;

namespace WorkSphere.UnitTests.Services;

public class TaskServiceTests
{
    private static WorkSphereDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<WorkSphereDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new WorkSphereDbContext(options);
    }

    private static TaskService CreateTaskService(WorkSphereDbContext context, Guid userId)
    {
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.UserId).Returns(userId);
        currentUser.Setup(x => x.Email).Returns("pm@worksphere.local");
        var audit = new Mock<IAuditService>();
        return new TaskService(context, currentUser.Object, audit.Object);
    }

    [Fact]
    public async Task ChangeStatusAsync_ToDoneWithIncompleteSubtask_ThrowsBadRequest()
    {
        await using var context = CreateDbContext();
        var userId = Guid.NewGuid();
        var project = new Project { Name = "P1", Code = "P1", StartDate = DateTime.UtcNow };
        var task = new WorkTask { ProjectId = project.Id, Title = "T1", Status = WorkTaskStatus.InProgress };
        task.Subtasks.Add(new Subtask { TaskId = task.Id, Title = "S1", IsCompleted = false });
        context.Projects.Add(project);
        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        var sut = CreateTaskService(context, userId);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            sut.ChangeStatusAsync(task.Id, new ChangeTaskStatusRequest(WorkTaskStatus.Done)));
    }

    [Fact]
    public async Task AddDependencyAsync_CreatingCycle_ThrowsBadRequest()
    {
        await using var context = CreateDbContext();
        var project = new Project { Name = "P1", Code = "P1", StartDate = DateTime.UtcNow };
        var taskA = new WorkTask { ProjectId = project.Id, Title = "Task A" };
        var taskB = new WorkTask { ProjectId = project.Id, Title = "Task B" };
        context.Projects.Add(project);
        context.Tasks.AddRange(taskA, taskB);
        context.TaskDependencies.Add(new TaskDependency { TaskId = taskA.Id, DependsOnTaskId = taskB.Id });
        await context.SaveChangesAsync();

        var sut = CreateTaskService(context, Guid.NewGuid());

        // B depending on A creates A -> B -> A cycle
        await Assert.ThrowsAsync<BadRequestException>(() =>
            sut.AddDependencyAsync(taskB.Id, new AddTaskDependencyRequest(taskA.Id)));
    }

    [Fact]
    public async Task UpdateTaskAsync_WithStaleRowVersion_ThrowsConflictException()
    {
        await using var context = CreateDbContext();
        var project = new Project { Name = "P1", Code = "P1", StartDate = DateTime.UtcNow };
        var task = new WorkTask { ProjectId = project.Id, Title = "Original" };
        context.Projects.Add(project);
        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        var sut = CreateTaskService(context, Guid.NewGuid());
        var staleRowVersion = Convert.ToBase64String(Guid.NewGuid().ToByteArray());

        await Assert.ThrowsAsync<ConflictException>(() =>
            sut.UpdateTaskAsync(task.Id, new UpdateTaskRequest("Updated", null, TaskPriority.High, 5, null, staleRowVersion)));
    }
}
