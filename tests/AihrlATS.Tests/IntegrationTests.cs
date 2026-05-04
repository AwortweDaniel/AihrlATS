using System.Net;
using System.Net.Http.Json;
using AihrlATS.Api.Data;
using AihrlATS.Api.DTOs;
using AihrlATS.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AihrlATS.Tests;

/// <summary>
/// Integration tests using WebApplicationFactory + EF InMemory database.
/// </summary>
public class IntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    // Seeded team member IDs (same as in AppDbContext.OnModelCreating)
    private static readonly Guid AliceId = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BobId   = new("22222222-2222-2222-2222-222222222222");

    public IntegrationTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Replace the real Postgres context with an in-memory one
                var descriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<AppDbContext>(opts =>
                    opts.UseInMemoryDatabase("TestDb_" + Guid.NewGuid()));

                // Migrate/seed the in-memory db
                var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Database.EnsureCreated();

                // Seed team members
                if (!db.TeamMembers.Any())
                {
                    db.TeamMembers.AddRange(
                        new TeamMember { Id = AliceId, Name = "Alice Recruiter", Email = "alice@aihrly.com", Role = "recruiter" },
                        new TeamMember { Id = BobId,   Name = "Bob Manager",    Email = "bob@aihrly.com",   Role = "hiring_manager" }
                    );
                    db.SaveChanges();
                }
            });
        }).CreateClient();
    }

    // ── Test 1: Create a note and confirm author name is resolved ────────────

    [Fact]
    public async Task AddNote_ThenGetNotes_ReturnsAuthorName()
    {
        // Arrange: create a job and an application
        var jobId = await CreateJobAsync();
        var appId = await ApplyAsync(jobId, "Dan Tester", "dan@test.com");

        // Act: add a note as Alice
        var noteResp = await _client.PostAsJsonAsync(
            $"/api/applications/{appId}/notes",
            new CreateNoteRequest("general", "Strong candidate"),
            headers: new() { ["X-Team-Member-Id"] = AliceId.ToString() }
        );

        noteResp.EnsureSuccessStatusCode();

        var notes = await _client.GetFromJsonAsync<List<NoteResponse>>(
            $"/api/applications/{appId}/notes");

        // Assert: author name should be "Alice Recruiter", not just a GUID
        Assert.NotNull(notes);
        Assert.Single(notes);
        Assert.Equal("Alice Recruiter", notes[0].AuthorName);
        Assert.Equal("general", notes[0].Type);
    }

    // ── Test 2: Duplicate application (same email + job) must be rejected ────

    [Fact]
    public async Task DuplicateApplication_SameEmailAndJob_Returns409()
    {
        var jobId = await CreateJobAsync();
        await ApplyAsync(jobId, "Jane Doe", "jane@test.com");

        // Same email, same job → should conflict
        var response = await _client.PostAsJsonAsync(
            $"/api/jobs/{jobId}/applications",
            new CreateApplicationRequest("Jane Doe Again", "jane@test.com", null)
        );

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ── Test 3: Submit a score twice — second value wins ─────────────────────

    [Fact]
    public async Task SetScore_TwiceOnSameDimension_SecondValueWins()
    {
        var jobId = await CreateJobAsync();
        var appId = await ApplyAsync(jobId, "Score Test", "score@test.com");

        // First score
        await PutScoreAsync(appId, "culture-fit", 3, AliceId);

        // Second score (overwrite)
        await PutScoreAsync(appId, "culture-fit", 5, BobId);

        // Get full profile and verify score = 5 and set by Bob
        var profile = await _client.GetFromJsonAsync<ApplicationProfileResponse>(
            $"/api/applications/{appId}");

        Assert.NotNull(profile);
        var cfScore = profile.Scores.FirstOrDefault(s => s.Dimension == "culture-fit");
        Assert.NotNull(cfScore);
        Assert.Equal(5, cfScore.Score);
        Assert.Equal("Bob Manager", cfScore.SetByName);
    }

    // ── Test 4: Invalid stage transition returns 400 ─────────────────────────

    [Fact]
    public async Task MoveStage_InvalidTransition_Returns400()
    {
        var jobId = await CreateJobAsync();
        var appId = await ApplyAsync(jobId, "Bad Transition", "bt@test.com");

        // applied → hired is NOT a valid transition (skips stages)
        var response = await _client.PatchAsJsonAsync(
            $"/api/applications/{appId}/stage",
            new MoveStageRequest("hired", null),
            headers: new() { ["X-Team-Member-Id"] = AliceId.ToString() }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private async Task<Guid> CreateJobAsync()
    {
        var resp = await _client.PostAsJsonAsync("/api/jobs",
            new CreateJobRequest("Software Engineer", "Build cool stuff", "Accra, Ghana"));
        resp.EnsureSuccessStatusCode();
        var job = await resp.Content.ReadFromJsonAsync<JobResponse>();
        return job!.Id;
    }

    private async Task<Guid> ApplyAsync(Guid jobId, string name, string email)
    {
        var resp = await _client.PostAsJsonAsync(
            $"/api/jobs/{jobId}/applications",
            new CreateApplicationRequest(name, email, null));
        resp.EnsureSuccessStatusCode();
        var app = await resp.Content.ReadFromJsonAsync<ApplicationSummaryResponse>();
        return app!.Id;
    }

    private async Task PutScoreAsync(Guid appId, string dimension, int score, Guid memberId)
    {
        var resp = await _client.PutAsJsonAsync(
            $"/api/applications/{appId}/scores/{dimension}",
            new SetScoreRequest(score, null),
            headers: new() { ["X-Team-Member-Id"] = memberId.ToString() }
        );
        resp.EnsureSuccessStatusCode();
    }
}

// Extension to add headers to HttpClient requests cleanly
file static class HttpClientExtensions
{
    public static Task<HttpResponseMessage> PostAsJsonAsync<T>(
        this HttpClient client, string url, T value,
        Dictionary<string, string>? headers = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(value)
        };
        if (headers != null)
            foreach (var (k, v) in headers) req.Headers.Add(k, v);
        return client.SendAsync(req);
    }

    public static Task<HttpResponseMessage> PatchAsJsonAsync<T>(
        this HttpClient client, string url, T value,
        Dictionary<string, string>? headers = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Patch, url)
        {
            Content = JsonContent.Create(value)
        };
        if (headers != null)
            foreach (var (k, v) in headers) req.Headers.Add(k, v);
        return client.SendAsync(req);
    }

    public static Task<HttpResponseMessage> PutAsJsonAsync<T>(
        this HttpClient client, string url, T value,
        Dictionary<string, string>? headers = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = JsonContent.Create(value)
        };
        if (headers != null)
            foreach (var (k, v) in headers) req.Headers.Add(k, v);
        return client.SendAsync(req);
    }
}
