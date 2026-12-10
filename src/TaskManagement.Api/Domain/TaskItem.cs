using TaskManagement.Api.Common;

namespace TaskManagement.Api.Domain;

/// <summary>
/// Task aggregate. All invariants (field rules, due-date rule, status transitions) live here so
/// controllers and services never scatter validation checks.
/// </summary>
public sealed class TaskItem
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    private TaskItem() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public DateTimeOffset DueDateUtc { get; private set; }
    public TaskPriority Priority { get; private set; }
    public TaskItemStatus Status { get; private set; }
    public byte[] RowVersion { get; private set; } = Array.Empty<byte>();
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public User? User { get; private set; }

    /// <param name="allowPastDueDate">Only for seeding demo data; the API never sets this.</param>
    public static TaskItem Create(
        Guid userId,
        string title,
        string? description,
        DateTimeOffset dueDate,
        TaskPriority priority,
        DateTimeOffset nowUtc,
        bool allowPastDueDate = false)
    {
        var errors = ValidateFields(title, description);
        var dueUtc = dueDate.ToUniversalTime();

        if (!allowPastDueDate && dueUtc <= nowUtc)
        {
            errors["DueDateUtc"] = new[] { "Due date cannot be in the past." };
        }

        if (errors.Count > 0) throw new DomainValidationException(errors);

        var now = nowUtc.ToUniversalTime();
        return new TaskItem
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title.Trim(),
            Description = NormalizeDescription(description),
            DueDateUtc = dueUtc,
            Priority = priority,
            Status = TaskItemStatus.Pending,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    /// <summary>Updates editable fields. The "not in the past" rule applies on creation only, so overdue tasks stay editable.</summary>
    public void Update(string title, string? description, DateTimeOffset dueDate, TaskPriority priority, DateTimeOffset nowUtc)
    {
        var errors = ValidateFields(title, description);
        if (errors.Count > 0) throw new DomainValidationException(errors);

        Title = title.Trim();
        Description = NormalizeDescription(description);
        DueDateUtc = dueDate.ToUniversalTime();
        Priority = priority;
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    public void ChangeStatus(TaskItemStatus target, DateTimeOffset nowUtc)
    {
        if (target == Status) return;

        if (!CanTransition(Status, target))
        {
            throw new DomainValidationException("Status", $"Cannot change status from {Status} to {target}.");
        }

        Status = target;
        UpdatedAtUtc = nowUtc.ToUniversalTime();
    }

    /// <summary>
    /// Allowed transitions: Pending -> InProgress | Completed, InProgress -> Pending | Completed,
    /// Completed -> InProgress (re-open). Completed -> Pending is not allowed.
    /// </summary>
    public static bool CanTransition(TaskItemStatus from, TaskItemStatus to) => (from, to) switch
    {
        (TaskItemStatus.Pending, TaskItemStatus.InProgress) => true,
        (TaskItemStatus.Pending, TaskItemStatus.Completed) => true,
        (TaskItemStatus.InProgress, TaskItemStatus.Pending) => true,
        (TaskItemStatus.InProgress, TaskItemStatus.Completed) => true,
        (TaskItemStatus.Completed, TaskItemStatus.InProgress) => true,
        _ => false
    };

    private static Dictionary<string, string[]> ValidateFields(string? title, string? description)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(title))
            errors["Title"] = new[] { "Title is required." };
        else if (title.Trim().Length > TitleMaxLength)
            errors["Title"] = new[] { $"Title must be at most {TitleMaxLength} characters." };

        if (description is not null && description.Trim().Length > DescriptionMaxLength)
            errors["Description"] = new[] { $"Description must be at most {DescriptionMaxLength} characters." };

        return errors;
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
