using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Overmind.Core;
using Overmind.Host.Api.Contracts;
using Overmind.Host.Api.Mapping;
using Overmind.Infrastructure.Persistence;
using Overmind.Infrastructure.Planning;

namespace Overmind.Host.Api;

public static class PlanningEpicsApi
{
    public static RouteGroupBuilder MapPlanningEpicsApi(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api");

        group.MapPost("/projects/{projectId:guid}/planning/epics", Create);
        group.MapGet("/projects/{projectId:guid}/planning/epics", List);
        group.MapPatch("/projects/{projectId:guid}/planning/epics/{epicId:guid}", Update);
        group.MapPost("/projects/{projectId:guid}/planning/epics/{epicId:guid}/archive", Archive);
        group.MapDelete("/projects/{projectId:guid}/planning/epics/{epicId:guid}", Delete);

        return group;
    }

    internal static async Task<IResult> Create(
        Guid projectId,
        CreatePlanningEpicRequest request,
        IValidator<CreatePlanningEpicRequest> validator,
        OvermindDbContext db,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return Results.ValidationProblem(validation.ToDictionary());
        }

        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return HttpErrors.NotFound($"Project '{projectId}' was not found.");
        }

        var soft = new List<object>();
        var epic = PlanningEpic.Create(
            projectId, request.Name, SoftCapSoften.Cap(request.Description, PlanningEpic.MaxDescriptionLength, soft));
        db.PlanningEpics.Add(epic);
        await db.SaveChangesAsync(ct);

        return Results.Created(
            $"/api/projects/{projectId}/planning/epics/{epic.Id}",
            ToRow(epic) with { Warnings = SoftCapSoften.Merge(soft) });
    }

    internal static async Task<IResult> List(
        Guid projectId,
        bool? archived,
        OvermindDbContext db,
        CancellationToken ct)
    {
        if (!await db.Projects.AnyAsync(p => p.Id == projectId, ct))
        {
            return HttpErrors.NotFound($"Project '{projectId}' was not found.");
        }

        var query = db.PlanningEpics.AsNoTracking().Where(e => e.ProjectId == projectId);
        if (archived is { } archivedFilter)
        {
            query = query.Where(e => e.Archived == archivedFilter);
        }

        var epics = await query.OrderBy(e => e.Name).ToListAsync(ct);
        var rollups = epics.Count == 0
            ? new Dictionary<Guid, EpicRollupCounts>()
            : await EpicRollupsAsync(db, projectId, epics, ct);
        return Results.Ok(new PlanningEpicsResponse(
            [.. epics.Select(e => ToRow(e) with { Counts = PlanningMapper.ToEpicCounts(rollups.GetValueOrDefault(e.Id, EpicRollupCounts.Empty)) })]));
    }

    private static async Task<IReadOnlyDictionary<Guid, EpicRollupCounts>> EpicRollupsAsync(
        OvermindDbContext db, Guid projectId, IReadOnlyList<PlanningEpic> epics, CancellationToken ct)
    {
        var features = await db.PlanningFeatures
            .AsNoTracking()
            .Include(f => f.Artifacts)
            .Where(f => f.ProjectId == projectId && f.EpicId != null)
            .ToListAsync(ct);

        return epics.ToDictionary(
            e => e.Id,
            e => EpicRollupProjection.Counts(features.Where(f => f.EpicId == e.Id)));
    }

    internal static async Task<IResult> Update(
        Guid projectId,
        Guid epicId,
        UpdatePlanningEpicRequest request,
        IValidator<UpdatePlanningEpicRequest> validator,
        OvermindDbContext db,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return Results.ValidationProblem(validation.ToDictionary());
        }

        var epic = await FindAsync(db, projectId, epicId, ct);
        if (epic is null)
        {
            return EpicNotFound(epicId);
        }

        var soft = new List<object>();
        epic.Update(request.Name, SoftCapSoften.Cap(request.Description, PlanningEpic.MaxDescriptionLength, soft));
        await db.SaveChangesAsync(ct);

        return Results.Ok(ToRow(epic) with { Warnings = SoftCapSoften.Merge(soft) });
    }

    internal static async Task<IResult> Archive(
        Guid projectId,
        Guid epicId,
        OvermindDbContext db,
        CancellationToken ct)
    {
        var epic = await FindAsync(db, projectId, epicId, ct);
        if (epic is null)
        {
            return EpicNotFound(epicId);
        }

        epic.Archive();
        await db.SaveChangesAsync(ct);
        return Results.Ok(ToRow(epic));
    }

    internal static IResult Delete(Guid projectId, Guid epicId) => HttpErrors.Conflict(
        $"Epics are archive-only: hard delete is refused so the features assigned to epic '{epicId}' never dangle. " +
        "Archive the epic instead.",
        title: "EpicDeleteRefused",
        fix: $"/api/projects/{projectId}/planning/epics/{epicId}/archive");

    private static Task<PlanningEpic?> FindAsync(
        OvermindDbContext db, Guid projectId, Guid epicId, CancellationToken ct) =>
        db.PlanningEpics.FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == epicId, ct);

    private static IResult EpicNotFound(Guid epicId) =>
        HttpErrors.NotFound($"Epic '{epicId}' was not found.");

    private static PlanningEpicRowResponse ToRow(PlanningEpic epic) =>
        new(epic.Id, epic.ProjectId, epic.Name, epic.Description, epic.Archived, epic.CreatedAt, epic.UpdatedAt);
}
