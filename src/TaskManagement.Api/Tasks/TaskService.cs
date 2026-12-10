using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Common;
using TaskManagement.Api.Data;
using TaskManagement.Api.Domain;

namespace TaskManagement.Api.Tasks;

public interface ITaskService
{
    Task<PagedResult<TaskDto>> ListAsync(Guid userId, TaskQuery query, CancellationToken ct);
    Task<TaskDto> GetAsync(Guid userId, Guid id, CancellationToken ct);
    Task<TaskDto> CreateAsync(Guid userId, CreateTaskRequest request, CancellationToken ct);
    Task<TaskDto> UpdateAsync(Guid userId, Guid id, UpdateTaskRequest request, CancellationToken ct);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken ct);
    Task<TaskSummaryDto> GetSummaryAsync(Guid userId, CancellationToken ct);
}

public sealed class TaskService(AppDbContext db, TimeProvider time) : ITaskService
{
    // Translated to SQL for list queries (direct projection, no entity materialisation).
    private static readonly Expression<Func<TaskItem, TaskDto>> ToDtoExpression = t => new TaskDto
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        DueDateUtc = t.DueDateUtc,
        Priority = t.Priority,
        Status = t.Status,
        RowVersion = t.RowVersion,
        CreatedAtUtc = t.CreatedAtUtc,
        UpdatedAtUtc = t.UpdatedAtUtc
    };

    private static readonly Func<TaskItem, TaskDto> ToDto = ToDtoExpression.Compile();

    public async Task<PagedResult<TaskDto>> ListAsync(Guid userId, TaskQuery query, CancellationToken ct)
    {
        IQueryable<TaskItem> source = db.Tasks.AsNoTracking().Where(t => t.UserId == userId);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            source = source.Where(t => t.Title.ToLower().Contains(term));
        }

        if (query.Status is { } status) source = source.Where(t => t.Status == status);
        if (query.Priority is { } priority) source = source.Where(t => t.Priority == priority);

        var totalCount = await source.CountAsync(ct);

        var items = await ApplySort(source, query)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(ToDtoExpression)
            .ToListAsync(ct);

        return new PagedResult<TaskDto>
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize)
        };
    }

    public async Task<TaskDto> GetAsync(Guid userId, Guid id, CancellationToken ct)
    {
        // Ownership is part of the query, so another user's task is indistinguishable from a missing one (404).
        var dto = await db.Tasks.AsNoTracking()
            .Where(t => t.Id == id && t.UserId == userId)
            .Select(ToDtoExpression)
            .SingleOrDefaultAsync(ct);

        return dto ?? throw TaskNotFound();
    }

    public async Task<TaskDto> CreateAsync(Guid userId, CreateTaskRequest request, CancellationToken ct)
    {
        var task = TaskItem.Create(
            userId,
            request.Title,
            request.Description,
            request.DueDateUtc!.Value,
            request.Priority,
            time.GetUtcNow());

        db.Tasks.Add(task);
        await db.SaveChangesAsync(ct);
        return ToDto(task);
    }

    public async Task<TaskDto> UpdateAsync(Guid userId, Guid id, UpdateTaskRequest request, CancellationToken ct)
    {
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id && t.UserId == userId, ct)
                   ?? throw TaskNotFound();

        // Tell EF which version the client edited. If the row changed since, the UPDATE matches 0 rows
        // and EF throws DbUpdateConcurrencyException instead of silently overwriting.
        db.Entry(task).Property(t => t.RowVersion).OriginalValue = request.RowVersion;

        var now = time.GetUtcNow();
        task.Update(request.Title, request.Description, request.DueDateUtc!.Value, request.Priority!.Value, now);
        task.ChangeStatus(request.Status!.Value, now);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("The task was modified by another request. Reload it and try again.");
        }

        return ToDto(task);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var deleted = await db.Tasks.Where(t => t.Id == id && t.UserId == userId).ExecuteDeleteAsync(ct);
        if (deleted == 0) throw TaskNotFound();
    }

    public async Task<TaskSummaryDto> GetSummaryAsync(Guid userId, CancellationToken ct)
    {
        var now = time.GetUtcNow();

        // Both queries aggregate in SQL; nothing is loaded into memory.
        var byStatus = await db.Tasks.AsNoTracking()
            .Where(t => t.UserId == userId)
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var overdue = await db.Tasks.AsNoTracking()
            .CountAsync(t => t.UserId == userId && t.Status != TaskItemStatus.Completed && t.DueDateUtc < now, ct);

        int CountOf(TaskItemStatus s) => byStatus.FirstOrDefault(x => x.Status == s)?.Count ?? 0;

        return new TaskSummaryDto
        {
            Total = byStatus.Sum(x => x.Count),
            Pending = CountOf(TaskItemStatus.Pending),
            InProgress = CountOf(TaskItemStatus.InProgress),
            Completed = CountOf(TaskItemStatus.Completed),
            Overdue = overdue
        };
    }

    private static IQueryable<TaskItem> ApplySort(IQueryable<TaskItem> source, TaskQuery query)
    {
        var desc = query.SortOrder == SortOrder.Desc;

        IOrderedQueryable<TaskItem> ordered = (query.SortBy, desc) switch
        {
            (TaskSortBy.Priority, false) => source.OrderBy(t => t.Priority),
            (TaskSortBy.Priority, true) => source.OrderByDescending(t => t.Priority),
            (TaskSortBy.CreatedAt, false) => source.OrderBy(t => t.CreatedAtUtc),
            (TaskSortBy.CreatedAt, true) => source.OrderByDescending(t => t.CreatedAtUtc),
            (_, false) => source.OrderBy(t => t.DueDateUtc),
            (_, true) => source.OrderByDescending(t => t.DueDateUtc)
        };

        // Tie-breaker keeps pagination deterministic.
        return ordered.ThenBy(t => t.Id);
    }

    private static NotFoundException TaskNotFound() => new("Task not found.");
}
