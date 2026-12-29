using WorkSphere.Application.Features.Projects;
using WorkSphere.Application.Features.Tasks;

namespace WorkSphere.UnitTests.Validators;

public class ValidatorTests
{
    [Fact]
    public void CreateProjectValidator_WhenNameMissing_FailsValidation()
    {
        var validator = new CreateProjectRequestValidator();
        var request = new CreateProjectRequest("", "PRJ-1", null, DateTime.UtcNow, null, 1000);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProjectRequest.Name));
    }

    [Fact]
    public void CreateProjectValidator_WhenEndDateBeforeStartDate_FailsValidation()
    {
        var validator = new CreateProjectRequestValidator();
        var start = DateTime.UtcNow;
        var request = new CreateProjectRequest("Valid Name", "PRJ-1", null, start, start.AddDays(-1), 1000);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateProjectRequest.EndDate));
    }

    [Fact]
    public void CreateTaskValidator_WhenEstimatedHoursNegative_FailsValidation()
    {
        var validator = new CreateTaskRequestValidator();
        var request = new CreateTaskRequest(Guid.NewGuid(), "Valid Task", null, EstimatedHours: -2);

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTaskRequest.EstimatedHours));
    }
}
