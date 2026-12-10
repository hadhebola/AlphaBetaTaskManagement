using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskManagement.Api.Domain;

namespace TaskManagement.Api.Data;


public static class DbSeeder
{
    public const string DemoEmail = "demo@taskmanagement.local";
    public const string DemoPassword = "Demo#12345";

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        var time = services.GetRequiredService<TimeProvider>();

        if (await db.Users.AnyAsync(u => u.Email == DemoEmail, ct)) return;

        var now = time.GetUtcNow();
        var user = User.Create("Demo User", DemoEmail, now);
        user.SetPasswordHash(hasher.HashPassword(user, DemoPassword));

        TaskItem Make(string title, string? description, TimeSpan dueIn, TaskPriority priority, TaskItemStatus status)
        {
            var task = TaskItem.Create(user.Id, title, description, now + dueIn, priority, now, allowPastDueDate: true);
            task.ChangeStatus(status, now);
            return task;
        }

        var tasks = new[]
        {
            Make("Prepare weekly status report", "Summarise progress for the team lead.", TimeSpan.FromDays(2), TaskPriority.Medium, TaskItemStatus.Pending),
            Make("Team meeting agenda", null, TimeSpan.FromDays(1), TaskPriority.Low, TaskItemStatus.Pending),
            Make("Review pull requests", "Three open PRs on the payments service.", TimeSpan.FromHours(6), TaskPriority.High, TaskItemStatus.InProgress),
            Make("Update API documentation", null, TimeSpan.FromDays(5), TaskPriority.Medium, TaskItemStatus.InProgress),
            Make("Fix reconciliation report bug", "Totals are off by rounding.", TimeSpan.FromDays(-2), TaskPriority.High, TaskItemStatus.InProgress),
            Make("Submit expense claims", null, TimeSpan.FromDays(-5), TaskPriority.Low, TaskItemStatus.Pending),
            Make("Client meeting follow-up email", null, TimeSpan.FromDays(-1), TaskPriority.Medium, TaskItemStatus.Completed),
            Make("Deploy release 1.4", "Staging verified.", TimeSpan.FromDays(-3), TaskPriority.High, TaskItemStatus.Completed),
            Make("Plan sprint backlog", null, TimeSpan.FromDays(7), TaskPriority.Medium, TaskItemStatus.Pending),
            Make("Security training module", null, TimeSpan.FromDays(10), TaskPriority.Low, TaskItemStatus.Pending),
            Make("Database index review", "Check slow query log.", TimeSpan.FromDays(3), TaskPriority.High, TaskItemStatus.Pending),
            Make("Quarterly goals meeting prep", null, TimeSpan.FromDays(4), TaskPriority.Medium, TaskItemStatus.Pending)
        };

        db.Users.Add(user);
        db.Tasks.AddRange(tasks);
        await db.SaveChangesAsync(ct);
    }
}
