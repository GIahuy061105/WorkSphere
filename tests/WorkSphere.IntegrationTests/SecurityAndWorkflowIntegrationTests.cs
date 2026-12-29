using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using WorkSphere.Application.Features.Auth;
using WorkSphere.Application.Features.Projects;
using WorkSphere.Application.Features.Tasks;
using WorkSphere.Domain.Enums;

namespace WorkSphere.IntegrationTests;

public class SecurityAndWorkflowIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public SecurityAndWorkflowIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private async Task<AuthResponse> LoginAsAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return auth;
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401Unauthorized()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("admin@worksphere.local", "WrongPassword123!"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AccessProtectedEndpoint_WithoutPermission_Returns403Forbidden()
    {
        using var client = _factory.CreateClient();
        await LoginAsAsync(client, "employee@worksphere.local", "Emp@1234");

        // Employee does not have audit_logs.view or projects.create
        var auditResponse = await client.GetAsync("/api/v1/audit-logs");
        Assert.Equal(HttpStatusCode.Forbidden, auditResponse.StatusCode);

        var createProjResponse = await client.PostAsJsonAsync("/api/v1/projects",
            new CreateProjectRequest("Unauthorized", "UNAUTH", null, DateTime.UtcNow, null, 100));
        Assert.Equal(HttpStatusCode.Forbidden, createProjResponse.StatusCode);
    }

    [Fact]
    public async Task CreateProject_MissingName_Returns400BadRequest()
    {
        using var client = _factory.CreateClient();
        await LoginAsAsync(client, "admin@worksphere.local", "Admin@123");

        var response = await client.PostAsJsonAsync("/api/v1/projects",
            new CreateProjectRequest("", "BAD-REQ", null, DateTime.UtcNow, null, 100));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AccessProject_OutsideMembershipScope_Returns403Forbidden()
    {
        using var adminClient = _factory.CreateClient();
        await LoginAsAsync(adminClient, "admin@worksphere.local", "Admin@123");

        var code = "SCOPE-" + Guid.NewGuid().ToString("N")[..6];
        var createResp = await adminClient.PostAsJsonAsync("/api/v1/projects",
            new CreateProjectRequest("Restricted Project", code, "Secret", DateTime.UtcNow, null, 5000));
        createResp.EnsureSuccessStatusCode();
        var project = await createResp.Content.ReadFromJsonAsync<ProjectDto>();

        using var empClient = _factory.CreateClient();
        await LoginAsAsync(empClient, "employee@worksphere.local", "Emp@1234");

        var getResp = await empClient.GetAsync($"/api/v1/projects/{project!.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, getResp.StatusCode);
    }

    [Fact]
    public async Task CreateTask_WithNonExistentProject_Returns404NotFound()
    {
        using var client = _factory.CreateClient();
        await LoginAsAsync(client, "admin@worksphere.local", "Admin@123");

        var response = await client.PostAsJsonAsync("/api/v1/tasks",
            new CreateTaskRequest(Guid.NewGuid(), "Orphan Task", null));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RefreshToken_WhenRevokedAndReused_Returns401Unauthorized()
    {
        using var client = _factory.CreateClient();
        var login = await LoginAsAsync(client, "pm@worksphere.local", "Pm@12345");

        var refresh1 = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(login.RefreshToken));
        refresh1.EnsureSuccessStatusCode();

        // Reuse the old rotated refresh token -> 401
        var refreshReuse = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(login.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshReuse.StatusCode);
    }

    [Fact]
    public async Task UpdateTask_ConcurrentUpdates_FirstSucceedsAndSecondReturns409Conflict()
    {
        using var client1 = _factory.CreateClient();
        await LoginAsAsync(client1, "admin@worksphere.local", "Admin@123");

        var code = "CONC-" + Guid.NewGuid().ToString("N")[..6];
        var projResp = await client1.PostAsJsonAsync("/api/v1/projects",
            new CreateProjectRequest("Concurrency Project", code, null, DateTime.UtcNow, null, 1000));
        projResp.EnsureSuccessStatusCode();
        var project = await projResp.Content.ReadFromJsonAsync<ProjectDto>();

        var taskResp = await client1.PostAsJsonAsync("/api/v1/tasks",
            new CreateTaskRequest(project!.Id, "Concurrent Task", "Initial", TaskPriority.Medium, 8));
        taskResp.EnsureSuccessStatusCode();
        var createdTask = await taskResp.Content.ReadFromJsonAsync<TaskDto>();

        // User 1 updates with original RowVersion -> 200 OK
        var update1 = await client1.PutAsJsonAsync($"/api/v1/tasks/{createdTask!.Id}",
            new UpdateTaskRequest("Updated by User 1", "First edit", TaskPriority.High, 10, null, createdTask.RowVersion));
        Assert.Equal(HttpStatusCode.OK, update1.StatusCode);

        // User 2 updates with stale RowVersion -> 409 Conflict
        var update2 = await client1.PutAsJsonAsync($"/api/v1/tasks/{createdTask.Id}",
            new UpdateTaskRequest("Updated by User 2", "Stale edit", TaskPriority.Low, 4, null, createdTask.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, update2.StatusCode);
    }

    [Fact]
    public async Task CreateProject_TransactionalWithDefaultTask_CreatesProjectAndOverview()
    {
        using var client = _factory.CreateClient();
        await LoginAsAsync(client, "pm@worksphere.local", "Pm@12345");

        var code = "TXN-" + Guid.NewGuid().ToString("N")[..6];
        var createResp = await client.PostAsJsonAsync("/api/v1/projects",
            new CreateProjectRequest("Transactional Project", code, "With default task", DateTime.UtcNow, DateTime.UtcNow.AddDays(30), 25000, CreateDefaultTask: true));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var project = await createResp.Content.ReadFromJsonAsync<ProjectDto>();

        var overviewResp = await client.GetAsync($"/api/v1/projects/{project!.Id}/overview");
        overviewResp.EnsureSuccessStatusCode();
        var overview = await overviewResp.Content.ReadFromJsonAsync<ProjectOverviewDto>();

        Assert.NotNull(overview);
        Assert.Equal(1, overview!.TotalTasks);
        Assert.Single(overview.Members);
    }
}
