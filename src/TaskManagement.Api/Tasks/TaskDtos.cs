using System.ComponentModel.DataAnnotations;
using TaskManagement.Api.Domain;

namespace TaskManagement.Api.Tasks;

public sealed class CreateTaskRequest
{
    [Required, MaxLength(TaskItem.TitleMaxLength)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(TaskItem.DescriptionMaxLength)]
    public string? Description { get; set; }

    /// <summary>Any offset is accepted; it is normalized to UTC before storage.</summary>
    [Required]
    public DateTimeOffset? DueDateUtc { get; set; }

    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
}

public sealed class UpdateTaskRequest
{
    [Required, MaxLength(TaskItem.TitleMaxLength)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(TaskItem.DescriptionMaxLength)]
    public string? Description { get; set; }

    [Required]
    public DateTimeOffset? DueDateUtc { get; set; }

    [Required]
    public TaskPriority? Priority { get; set; }

    [Required]
    public TaskItemStatus? Status { get; set; }

    /// <summary>The RowVersion returned by the last read of this task (base64 in JSON). Used for optimistic concurrency.</summary>
    [Required, MinLength(1)]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public enum TaskSortBy
{
    DueDate,
    Priority,
    CreatedAt
}

public enum SortOrder
{
    Asc,
    Desc
}

public sealed class TaskQuery
{
    [MaxLength(200)]
    public string? Search { get; set; }

    public TaskItemStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }

    public TaskSortBy SortBy { get; set; } = TaskSortBy.DueDate;
    public SortOrder SortOrder { get; set; } = SortOrder.Asc;

    [Range(1, 1_000_000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;
}

public sealed class TaskDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public DateTimeOffset DueDateUtc { get; init; }
    public TaskPriority Priority { get; init; }
    public TaskItemStatus Status { get; init; }
    public byte[] RowVersion { get; init; } = Array.Empty<byte>();
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; init; }
}

public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}

public sealed class TaskSummaryDto
{
    public int Total { get; init; }
    public int Pending { get; init; }
    public int InProgress { get; init; }
    public int Completed { get; init; }
    public int Overdue { get; init; }
}
