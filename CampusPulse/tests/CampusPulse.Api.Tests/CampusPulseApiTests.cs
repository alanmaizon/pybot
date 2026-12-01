using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusPulse.Api.Contracts;
using CampusPulse.Api.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CampusPulse.Api.Tests;

public sealed class CampusPulseApiTests
{
    [Fact]
    public async Task CreateStudent_ReturnsCreatedResourceThatCanBeRetrieved()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = "SYN-001",
            FirstName = "Alex",
            LastName = "Example"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var createdStudent = await response.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.NotNull(createdStudent);

        var retrievedStudent = await client.GetFromJsonAsync<StudentResponse>(response.Headers.Location);

        Assert.Equal(createdStudent, retrievedStudent);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/students/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task CreateStudent_RejectsInvalidInputAndDuplicateStudentNumbers()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var invalidResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = string.Empty,
            FirstName = "Alex",
            LastName = "Example"
        });

        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);

        var validRequest = new CreateStudentRequest
        {
            StudentNumber = "SYN-002",
            FirstName = "Jordan",
            LastName = "Example"
        };
        var firstResponse = await client.PostAsJsonAsync("/api/students", validRequest);
        var duplicateResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = $" {validRequest.StudentNumber.ToLowerInvariant()} ",
            FirstName = "Another",
            LastName = "Example"
        });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task CreateCourse_ReturnsCreatedResourceThatCanBeRetrieved()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-SYN-101",
            Title = "Introduction to Computing"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdCourse = await response.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(createdCourse);

        var retrievedCourse = await client.GetFromJsonAsync<CourseResponse>(response.Headers.Location);
        var duplicateResponse = await client.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = " cs-syn-101 ",
            Title = "Duplicate Course"
        });

        Assert.Equal(createdCourse, retrievedCourse);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task EnrollStudent_PersistsRelationshipAndRejectsDuplicateEnrollment()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var studentResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = "SYN-003",
            FirstName = "Casey",
            LastName = "Example"
        });
        var courseResponse = await client.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-SYN-102",
            Title = "Data Foundations"
        });
        var student = await studentResponse.Content.ReadFromJsonAsync<StudentResponse>();
        var course = await courseResponse.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(student);
        Assert.NotNull(course);

        var enrollResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/students/{student.Id}",
            content: null);
        var roster = await client.GetFromJsonAsync<StudentResponse[]>($"/api/courses/{course.Id}/students");
        var duplicateResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/students/{student.Id}",
            content: null);
        var missingCourseResponse = await client.PostAsync(
            $"/api/courses/{Guid.NewGuid()}/students/{student.Id}",
            content: null);

        Assert.Equal(HttpStatusCode.Created, enrollResponse.StatusCode);
        Assert.NotNull(enrollResponse.Headers.Location);
        Assert.Equal(new[] { student }, roster);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingCourseResponse.StatusCode);
    }

    [Fact]
    public async Task Attendance_RequiresEnrollmentAndRejectsInvalidOrDuplicateRecords()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var studentResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = "SYN-004",
            FirstName = "Taylor",
            LastName = "Example"
        });
        var courseResponse = await client.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-SYN-103",
            Title = "Learning Analytics"
        });
        var student = await studentResponse.Content.ReadFromJsonAsync<StudentResponse>();
        var course = await courseResponse.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(student);
        Assert.NotNull(course);

        var attendancePath = $"/api/courses/{course.Id}/attendance";
        var request = new CreateAttendanceRequest
        {
            StudentId = student.Id,
            SessionDate = new DateOnly(2026, 11, 30),
            Status = "late"
        };
        var notEnrolledResponse = await client.PostAsJsonAsync(attendancePath, request);
        var enrollResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/students/{student.Id}",
            content: null);
        var attendanceResponse = await client.PostAsJsonAsync(attendancePath, request);
        var record = await attendanceResponse.Content.ReadFromJsonAsync<AttendanceResponse>();
        var attendanceRecords = await client.GetFromJsonAsync<AttendanceResponse[]>(attendancePath);
        var duplicateResponse = await client.PostAsJsonAsync(attendancePath, request);
        var invalidResponse = await client.PostAsJsonAsync(attendancePath, new CreateAttendanceRequest
        {
            StudentId = student.Id,
            SessionDate = new DateOnly(2026, 11, 30),
            Status = "unknown"
        });
        var emptyStudentIdResponse = await client.PostAsJsonAsync(attendancePath, new CreateAttendanceRequest
        {
            StudentId = Guid.Empty,
            SessionDate = new DateOnly(2026, 11, 30),
            Status = "Present"
        });

        Assert.Equal(HttpStatusCode.Conflict, notEnrolledResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, enrollResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, attendanceResponse.StatusCode);
        Assert.NotNull(record);
        Assert.Equal("Late", record.Status);
        Assert.Equal(new[] { record }, attendanceRecords);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, emptyStudentIdResponse.StatusCode);
    }

    [Fact]
    public async Task SimulatedCanvasImport_IsIdempotentAndRejectsUnenrolledStudentsAtomically()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var studentResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = "SYN-005",
            FirstName = "Morgan",
            LastName = "Example"
        });
        var outsiderResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = "SYN-006",
            FirstName = "Riley",
            LastName = "Example"
        });
        var courseResponse = await client.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-SYN-104",
            Title = "Digital Learning"
        });
        var student = await studentResponse.Content.ReadFromJsonAsync<StudentResponse>();
        var outsider = await outsiderResponse.Content.ReadFromJsonAsync<StudentResponse>();
        var course = await courseResponse.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(student);
        Assert.NotNull(outsider);
        Assert.NotNull(course);
        await client.PostAsync($"/api/courses/{course.Id}/students/{student.Id}", content: null);

        var importPath = $"/api/courses/{course.Id}/activities/import/simulated-canvas";
        var request = new SimulatedCanvasImportRequest
        {
            Events =
            [
                new SimulatedCanvasActivityRequest
                {
                    StudentId = student.Id,
                    ExternalEventId = "synthetic-event-001",
                    ActivityType = "page_view",
                    ResourceTitle = "Week 1 notes",
                    OccurredAtUtc = DateTimeOffset.UtcNow.AddDays(-2)
                },
                new SimulatedCanvasActivityRequest
                {
                    StudentId = student.Id,
                    ExternalEventId = "synthetic-event-002",
                    ActivityType = "assignment_submission",
                    ResourceTitle = "Practice task",
                    OccurredAtUtc = DateTimeOffset.UtcNow.AddDays(-1)
                }
            ]
        };
        var importResponse = await client.PostAsJsonAsync(importPath, request);
        var importSummary = await importResponse.Content.ReadFromJsonAsync<SimulatedCanvasImportResponse>();
        var repeatedResponse = await client.PostAsJsonAsync(importPath, request);
        var repeatedSummary = await repeatedResponse.Content.ReadFromJsonAsync<SimulatedCanvasImportResponse>();
        var invalidBatchResponse = await client.PostAsJsonAsync(importPath, new SimulatedCanvasImportRequest
        {
            Events =
            [
                new SimulatedCanvasActivityRequest
                {
                    StudentId = student.Id,
                    ExternalEventId = "synthetic-event-003",
                    ActivityType = "page_view",
                    OccurredAtUtc = DateTimeOffset.UtcNow
                },
                new SimulatedCanvasActivityRequest
                {
                    StudentId = outsider.Id,
                    ExternalEventId = "synthetic-event-004",
                    ActivityType = "page_view",
                    OccurredAtUtc = DateTimeOffset.UtcNow
                }
            ]
        });
        var activities = await client.GetFromJsonAsync<LearningActivityResponse[]>(
            $"/api/courses/{course.Id}/activities");

        Assert.Equal(HttpStatusCode.OK, importResponse.StatusCode);
        Assert.NotNull(importSummary);
        Assert.Equal("canvas-simulation", importSummary.Source);
        Assert.Equal(2, importSummary.ImportedCount);
        Assert.Equal(0, importSummary.SkippedCount);
        Assert.Equal(HttpStatusCode.OK, repeatedResponse.StatusCode);
        Assert.NotNull(repeatedSummary);
        Assert.Equal(0, repeatedSummary.ImportedCount);
        Assert.Equal(2, repeatedSummary.SkippedCount);
        Assert.Equal(HttpStatusCode.Conflict, invalidBatchResponse.StatusCode);
        Assert.Equal(2, activities?.Length);
        Assert.All(activities!, activity => Assert.Equal("canvas-simulation", activity.Source));
    }

    [Fact]
    public async Task EngagementEvaluation_CreatesResolvesAndReusesRuleAlerts()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var (student, course, alerts) = await CreateTriggeredAlertsAsync(factory, client);

        Assert.Equal(2, alerts.Length);
        Assert.All(alerts, alert => Assert.Equal("Open", alert.Status));
        Assert.Contains(alerts, alert => alert.RuleCode == "low-attendance");
        Assert.Contains(alerts, alert => alert.RuleCode == "learning-inactivity");

        var repeatedEvaluation = await client.PostAsync(
            $"/api/courses/{course.Id}/engagement/evaluate",
            content: null);
        var repeatedSummary = await repeatedEvaluation.Content.ReadFromJsonAsync<EngagementEvaluationResponse>();

        Assert.Equal(HttpStatusCode.OK, repeatedEvaluation.StatusCode);
        Assert.NotNull(repeatedSummary);
        Assert.Equal(0, repeatedSummary.CreatedAlertCount);
        Assert.Equal(2, repeatedSummary.OpenAlertCount);

        var attendancePath = $"/api/courses/{course.Id}/attendance";
        var today = DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime);
        for (var daysAgo = 0; daysAgo < 9; daysAgo++)
        {
            var attendanceResponse = await client.PostAsJsonAsync(attendancePath, new CreateAttendanceRequest
            {
                StudentId = student.Id,
                SessionDate = today.AddDays(-daysAgo),
                Status = "Present"
            });
            Assert.Equal(HttpStatusCode.Created, attendanceResponse.StatusCode);
        }

        var importResponse = await client.PostAsJsonAsync(
            $"/api/courses/{course.Id}/activities/import/simulated-canvas",
            new SimulatedCanvasImportRequest
            {
                Events =
                [
                    new SimulatedCanvasActivityRequest
                    {
                        StudentId = student.Id,
                        ExternalEventId = "synthetic-recent-activity",
                        ActivityType = "page_view",
                        OccurredAtUtc = factory.Clock.GetUtcNow()
                    }
                ]
            });
        Assert.Equal(HttpStatusCode.OK, importResponse.StatusCode);

        var resolutionResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/engagement/evaluate",
            content: null);
        var resolutionSummary = await resolutionResponse.Content.ReadFromJsonAsync<EngagementEvaluationResponse>();
        var currentAlerts = await client.GetFromJsonAsync<EngagementAlertResponse[]>(
            $"/api/courses/{course.Id}/alerts");
        var currentAlertSummary = await client.GetFromJsonAsync<EngagementAlertSummaryResponse>(
            $"/api/courses/{course.Id}/alerts/summary");

        Assert.Equal(HttpStatusCode.OK, resolutionResponse.StatusCode);
        Assert.NotNull(resolutionSummary);
        Assert.Equal(2, resolutionSummary.ResolvedAlertCount);
        Assert.Equal(0, resolutionSummary.OpenAlertCount);
        Assert.NotNull(currentAlerts);
        Assert.All(currentAlerts, alert => Assert.Equal("Resolved", alert.Status));
        Assert.NotNull(currentAlertSummary);
        Assert.Equal(2, currentAlertSummary.Counts.Sum(count => count.Count));
        Assert.All(currentAlertSummary.Counts, count => Assert.Equal("Resolved", count.Status));

        var inactivityAlertId = Assert.Single(alerts, alert => alert.RuleCode == "learning-inactivity").Id;
        factory.Clock.Advance(TimeSpan.FromDays(15));
        var recurrenceResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/engagement/evaluate",
            content: null);
        var recurrenceSummary = await recurrenceResponse.Content.ReadFromJsonAsync<EngagementEvaluationResponse>();
        var afterRecurrence = await client.GetFromJsonAsync<EngagementAlertResponse[]>(
            $"/api/courses/{course.Id}/alerts");

        Assert.Equal(HttpStatusCode.OK, recurrenceResponse.StatusCode);
        Assert.NotNull(recurrenceSummary);
        Assert.Equal(0, recurrenceSummary.CreatedAlertCount);
        Assert.Equal(1, recurrenceSummary.ReopenedAlertCount);
        Assert.Equal(1, recurrenceSummary.OpenAlertCount);
        Assert.NotNull(afterRecurrence);
        Assert.Equal(
            inactivityAlertId,
            Assert.Single(afterRecurrence, alert => alert.RuleCode == "learning-inactivity").Id);
    }

    [Fact]
    public async Task AlertSummary_ReturnsOnlyCountsByRuleAndStatus()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var (student, course, alerts) = await CreateTriggeredAlertsAsync(factory, client);

        var response = await client.GetAsync($"/api/courses/{course.Id}/alerts/summary");
        var responseBody = await response.Content.ReadAsStringAsync();
        var summary = JsonSerializer.Deserialize<EngagementAlertSummaryResponse>(
            responseBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var json = JsonDocument.Parse(responseBody);
        var root = json.RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(summary);
        Assert.Equal(2, summary.Counts.Count);
        Assert.Contains(summary.Counts, count =>
            count.RuleCode == "low-attendance" && count.Status == "Open" && count.Count == 1);
        Assert.Contains(summary.Counts, count =>
            count.RuleCode == "learning-inactivity" && count.Status == "Open" && count.Count == 1);
        Assert.Equal(new[] { "counts" }, root.EnumerateObject().Select(property => property.Name));
        foreach (var count in root.GetProperty("counts").EnumerateArray())
        {
            Assert.Equal(
                new[] { "ruleCode", "status", "count" },
                count.EnumerateObject().Select(property => property.Name));
        }

        Assert.DoesNotContain(student.Id.ToString(), responseBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(alerts[0].Id.ToString(), responseBody, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/courses/{Guid.NewGuid()}/alerts/summary")).StatusCode);
    }

    [Fact]
    public async Task ScheduledEvaluation_EvaluatesCoursesAndCreatesAlerts()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var anonymousLivenessRequest = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        anonymousLivenessRequest.Headers.Add("X-Test-Anonymous", "true");
        var livenessResponse = await client.SendAsync(anonymousLivenessRequest);
        using var anonymousReadinessRequest = new HttpRequestMessage(HttpMethod.Get, "/health/ready");
        anonymousReadinessRequest.Headers.Add("X-Test-Anonymous", "true");
        var readinessResponse = await client.SendAsync(anonymousReadinessRequest);
        var readiness = await readinessResponse.Content.ReadFromJsonAsync<ReadinessResponse>();
        Assert.Equal(HttpStatusCode.OK, livenessResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, readinessResponse.StatusCode);
        Assert.NotNull(readiness);
        Assert.Equal("Healthy", readiness.Checks["database"]);

        using var staffStatusRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/operations/engagement-evaluation");
        staffStatusRequest.Headers.Add("X-Test-Role", "Staff");
        var staffStatusResponse = await client.SendAsync(staffStatusRequest);
        Assert.Equal(HttpStatusCode.Forbidden, staffStatusResponse.StatusCode);
        using var administratorRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/operations/engagement-evaluation");
        administratorRequest.Headers.Add("X-Test-Role", "Administrator");
        var initialStatusResponse = await client.SendAsync(administratorRequest);
        var initialStatus = await initialStatusResponse.Content
            .ReadFromJsonAsync<EngagementEvaluationStatusResponse>();
        Assert.Equal(HttpStatusCode.OK, initialStatusResponse.StatusCode);
        Assert.NotNull(initialStatus);
        Assert.Equal("NotStarted", initialStatus.LastRunStatus);

        var (_, course, existingAlerts) = await CreateTriggeredAlertsAsync(
            factory,
            client,
            evaluateManually: false);
        Assert.Empty(existingAlerts);

        var worker = factory.Services.GetRequiredService<EngagementEvaluationWorker>();
        await worker.EvaluateAllCoursesAsync(CancellationToken.None);
        var alerts = await client.GetFromJsonAsync<EngagementAlertResponse[]>(
            $"/api/courses/{course.Id}/alerts");

        Assert.NotNull(alerts);
        Assert.Equal(2, alerts.Length);
        Assert.Contains(alerts, alert => alert.RuleCode == "low-attendance");
        Assert.Contains(alerts, alert => alert.RuleCode == "learning-inactivity");

        using var updatedAdministratorRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/operations/engagement-evaluation");
        updatedAdministratorRequest.Headers.Add("X-Test-Role", "Administrator");
        var updatedStatusResponse = await client.SendAsync(updatedAdministratorRequest);
        var updatedStatus = await updatedStatusResponse.Content
            .ReadFromJsonAsync<EngagementEvaluationStatusResponse>();
        Assert.Equal(HttpStatusCode.OK, updatedStatusResponse.StatusCode);
        Assert.NotNull(updatedStatus);
        Assert.Equal("Healthy", updatedStatus.LastRunStatus);
        Assert.NotNull(updatedStatus.LastRunAtUtc);
        Assert.NotNull(updatedStatus.LastSuccessfulRunAtUtc);
        Assert.Equal(0, updatedStatus.LastFailedCourseCount);
        Assert.Equal(1, updatedStatus.LastCourseCount);
    }

    [Fact]
    public async Task SupportCase_TracksFollowUpAndDoesNotAllowChangesAfterClosing()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var (_, course, alerts) = await CreateTriggeredAlertsAsync(factory, client);
        var alert = Assert.Single(alerts, item => item.RuleCode == "low-attendance");

        var createResponse = await client.PostAsJsonAsync(
            $"/api/alerts/{alert.Id}/support-cases",
            new CreateSupportCaseRequest { Summary = "Offer an adviser meeting." });
        var createdCase = await createResponse.Content.ReadFromJsonAsync<SupportCaseResponse>();
        var duplicateResponse = await client.PostAsJsonAsync(
            $"/api/alerts/{alert.Id}/support-cases",
            new CreateSupportCaseRequest { Summary = "Duplicate case." });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createdCase);
        Assert.Equal(alert.Id, createdCase.AlertId);
        Assert.Empty(createdCase.Actions);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        using var missingSubjectRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/support-cases/{createdCase.Id}/actions")
        {
            Content = JsonContent.Create(new AddSupportActionRequest { Note = "No subject claim." })
        };
        missingSubjectRequest.Headers.Add("X-Test-No-Subject", "true");
        var missingSubjectResponse = await client.SendAsync(missingSubjectRequest);
        Assert.Equal(HttpStatusCode.Forbidden, missingSubjectResponse.StatusCode);

        var actionResponse = await client.PostAsJsonAsync(
            $"/api/support-cases/{createdCase.Id}/actions",
            new
            {
                note = "Sent a meeting invitation.",
                recordedBySubject = "forged-adviser"
            });
        Assert.True(actionResponse.IsSuccessStatusCode, await actionResponse.Content.ReadAsStringAsync());
        var caseWithAction = await actionResponse.Content.ReadFromJsonAsync<SupportCaseResponse>();
        Assert.Equal(HttpStatusCode.OK, actionResponse.StatusCode);
        Assert.NotNull(caseWithAction);
        Assert.Single(caseWithAction.Actions);
        Assert.Equal("Sent a meeting invitation.", caseWithAction.Actions.Single().Note);
        Assert.Equal("test-adviser", caseWithAction.Actions.Single().RecordedBySubject);

        var inProgressResponse = await client.PatchAsJsonAsync(
            $"/api/support-cases/{createdCase.Id}/status",
            new UpdateSupportCaseStatusRequest { Status = "InProgress" });
        var closeResponse = await client.PatchAsJsonAsync(
            $"/api/support-cases/{createdCase.Id}/status",
            new UpdateSupportCaseStatusRequest { Status = "Closed" });
        var closedActionResponse = await client.PostAsJsonAsync(
            $"/api/support-cases/{createdCase.Id}/actions",
            new AddSupportActionRequest { Note = "This should not be recorded." });
        var reopenResponse = await client.PatchAsJsonAsync(
            $"/api/support-cases/{createdCase.Id}/status",
            new UpdateSupportCaseStatusRequest { Status = "Open" });
        var listedCases = await client.GetFromJsonAsync<SupportCaseResponse[]>(
            $"/api/courses/{course.Id}/support-cases");

        Assert.Equal(HttpStatusCode.OK, inProgressResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, closedActionResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, reopenResponse.StatusCode);
        Assert.NotNull(listedCases);
        var listedCase = Assert.Single(listedCases);
        Assert.Equal("Closed", listedCase.Status);
        Assert.Single(listedCase.Actions);
    }

    [Fact]
    public async Task Api_RequiresAuthenticatedCampusRole()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var anonymousRequest = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        anonymousRequest.Headers.Add("X-Test-Anonymous", "true");
        var anonymousResponse = await client.SendAsync(anonymousRequest);

        using var wrongRoleRequest = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        wrongRoleRequest.Headers.Add("X-Test-Role", "Student");
        var wrongRoleResponse = await client.SendAsync(wrongRoleRequest);
        using var administratorRequest = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        administratorRequest.Headers.Add("X-Test-Role", "Administrator");
        var administratorResponse = await client.SendAsync(administratorRequest);
        using var staffRequest = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        staffRequest.Headers.Add("X-Test-Role", "Staff");
        var staffResponse = await client.SendAsync(staffRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, wrongRoleResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, administratorResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, staffResponse.StatusCode);
    }

    [Fact]
    public async Task Staff_CanAccessOnlyAssignedCoursesAndCannotManageGlobalStudentRecords()
    {
        using var factory = CreateFactory();
        using var administrator = factory.CreateClient();
        var firstCourseResponse = await administrator.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-ASSIGN-101",
            Title = "Assigned course"
        });
        var secondCourseResponse = await administrator.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-ASSIGN-102",
            Title = "Unassigned course"
        });
        var firstCourse = await firstCourseResponse.Content.ReadFromJsonAsync<CourseResponse>();
        var secondCourse = await secondCourseResponse.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(firstCourse);
        Assert.NotNull(secondCourse);

        using var staff = factory.CreateClient();
        staff.DefaultRequestHeaders.Add("X-Test-Role", "Staff");
        staff.DefaultRequestHeaders.Add("X-Test-Subject", "adviser-one");
        var unassignedCourses = await staff.GetFromJsonAsync<CourseResponse[]>("/api/courses");
        var unassignedCourseResponse = await staff.GetAsync($"/api/courses/{firstCourse.Id}");
        var globalStudentsResponse = await staff.GetAsync("/api/students");
        var forbiddenAssignmentResponse = await staff.PutAsync(
            $"/api/courses/{firstCourse.Id}/staff-assignments/adviser-two",
            content: null);

        Assert.Empty(unassignedCourses!);
        Assert.Equal(HttpStatusCode.NotFound, unassignedCourseResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, globalStudentsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAssignmentResponse.StatusCode);

        var assignmentResponse = await administrator.PutAsync(
            $"/api/courses/{firstCourse.Id}/staff-assignments/adviser-one",
            content: null);
        Assert.Equal(HttpStatusCode.NoContent, assignmentResponse.StatusCode);

        var assignedCourses = await staff.GetFromJsonAsync<CourseResponse[]>("/api/courses");
        var assignedCourseResponse = await staff.GetAsync($"/api/courses/{firstCourse.Id}");
        var otherCourseAttendanceResponse = await staff.GetAsync(
            $"/api/courses/{secondCourse.Id}/attendance");
        Assert.Equal(new[] { firstCourse }, assignedCourses);
        Assert.Equal(HttpStatusCode.OK, assignedCourseResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherCourseAttendanceResponse.StatusCode);

        using var otherStaff = factory.CreateClient();
        otherStaff.DefaultRequestHeaders.Add("X-Test-Role", "Staff");
        otherStaff.DefaultRequestHeaders.Add("X-Test-Subject", "adviser-two");
        var otherStaffCourseResponse = await otherStaff.GetAsync($"/api/courses/{firstCourse.Id}");
        Assert.Equal(HttpStatusCode.NotFound, otherStaffCourseResponse.StatusCode);

        var revokeResponse = await administrator.DeleteAsync(
            $"/api/courses/{firstCourse.Id}/staff-assignments/adviser-one");
        var revokedCourseResponse = await staff.GetAsync($"/api/courses/{firstCourse.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revokeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, revokedCourseResponse.StatusCode);
    }

    [Fact]
    public async Task Staff_CannotAccessAlertsOrSupportCasesByIdWithoutCourseAssignment()
    {
        using var factory = CreateFactory();
        using var administrator = factory.CreateClient();
        var (_, course, alerts) = await CreateTriggeredAlertsAsync(factory, administrator);
        var alert = Assert.Single(alerts, item => item.RuleCode == "low-attendance");
        var supportCaseResponse = await administrator.PostAsJsonAsync(
            $"/api/alerts/{alert.Id}/support-cases",
            new CreateSupportCaseRequest { Summary = "Synthetic support case." });
        var supportCase = await supportCaseResponse.Content.ReadFromJsonAsync<SupportCaseResponse>();
        Assert.Equal(HttpStatusCode.Created, supportCaseResponse.StatusCode);
        Assert.NotNull(supportCase);

        using var staff = factory.CreateClient();
        staff.DefaultRequestHeaders.Add("X-Test-Role", "Staff");
        staff.DefaultRequestHeaders.Add("X-Test-Subject", "unassigned-adviser");
        var alertsResponse = await staff.GetAsync($"/api/courses/{course.Id}/alerts");
        var courseCasesResponse = await staff.GetAsync($"/api/courses/{course.Id}/support-cases");
        var alertSupportCaseResponse = await staff.PostAsJsonAsync(
            $"/api/alerts/{alert.Id}/support-cases",
            new CreateSupportCaseRequest { Summary = "Unauthorized attempt." });
        var supportCaseResponseById = await staff.GetAsync($"/api/support-cases/{supportCase.Id}");
        var supportActionResponse = await staff.PostAsJsonAsync(
            $"/api/support-cases/{supportCase.Id}/actions",
            new AddSupportActionRequest { Note = "Unauthorized attempt." });
        var statusResponse = await staff.PatchAsJsonAsync(
            $"/api/support-cases/{supportCase.Id}/status",
            new UpdateSupportCaseStatusRequest { Status = "Closed" });

        Assert.Equal(HttpStatusCode.NotFound, alertsResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, courseCasesResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, alertSupportCaseResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, supportCaseResponseById.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, supportActionResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, statusResponse.StatusCode);
    }

    [Fact]
    public async Task Api_RejectsIdTokensAndTokensWithoutTheRequiredApiScope()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var idTokenRequest = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        idTokenRequest.Headers.Add("X-Test-Token-Use", "id");
        var idTokenResponse = await client.SendAsync(idTokenRequest);

        using var wrongScopeRequest = new HttpRequestMessage(HttpMethod.Get, "/api/courses");
        wrongScopeRequest.Headers.Add("X-Test-Scope", "openid email");
        var wrongScopeResponse = await client.SendAsync(wrongScopeRequest);

        Assert.Equal(HttpStatusCode.Forbidden, idTokenResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, wrongScopeResponse.StatusCode);
    }

    private static async Task<(
        StudentResponse Student,
        CourseResponse Course,
        EngagementAlertResponse[] Alerts)> CreateTriggeredAlertsAsync(
            CampusPulseApiFactory factory,
            HttpClient client,
            bool evaluateManually = true)
    {
        var studentResponse = await client.PostAsJsonAsync("/api/students", new CreateStudentRequest
        {
            StudentNumber = "SYN-ENG-001",
            FirstName = "Avery",
            LastName = "Example"
        });
        var courseResponse = await client.PostAsJsonAsync("/api/courses", new CreateCourseRequest
        {
            Code = "CS-ENG-101",
            Title = "Engagement Rules"
        });
        var student = await studentResponse.Content.ReadFromJsonAsync<StudentResponse>();
        var course = await courseResponse.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(student);
        Assert.NotNull(course);

        var enrollmentResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/students/{student.Id}",
            content: null);
        Assert.Equal(HttpStatusCode.Created, enrollmentResponse.StatusCode);

        var attendancePath = $"/api/courses/{course.Id}/attendance";
        var today = DateOnly.FromDateTime(factory.Clock.GetUtcNow().UtcDateTime);
        for (var daysAgo = 5; daysAgo >= 3; daysAgo--)
        {
            var response = await client.PostAsJsonAsync(attendancePath, new CreateAttendanceRequest
            {
                StudentId = student.Id,
                SessionDate = today.AddDays(-daysAgo),
                Status = "Absent"
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        factory.Clock.Advance(TimeSpan.FromDays(15));
        if (!evaluateManually)
        {
            return (student, course, []);
        }

        var evaluateResponse = await client.PostAsync(
            $"/api/courses/{course.Id}/engagement/evaluate",
            content: null);
        Assert.True(
            evaluateResponse.IsSuccessStatusCode,
            await evaluateResponse.Content.ReadAsStringAsync());
        var alerts = await client.GetFromJsonAsync<EngagementAlertResponse[]>(
            $"/api/courses/{course.Id}/alerts");
        Assert.NotNull(alerts);
        return (student, course, alerts);
    }

    private static CampusPulseApiFactory CreateFactory()
    {
        var factory = new CampusPulseApiFactory();
        try
        {
            factory.EnsureDatabaseCreated();
            return factory;
        }
        catch
        {
            factory.Dispose();
            throw;
        }
    }
}
