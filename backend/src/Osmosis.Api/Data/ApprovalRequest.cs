namespace Osmosis.Api.Data;

public enum ApprovalType { Leave, Expense }

public enum ApprovalStatus { Pending, Approved, Rejected, Cancelled }

public class ApprovalRequest
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public ApprovalType Type { get; set; }
    public ApprovalStatus Status { get; set; }

    // Names are copied so the record still says who asked and who decided after an account is deleted.
    public Guid? RequesterId { get; set; }
    public User? Requester { get; set; }
    public required string RequesterName { get; set; }

    /// <summary>First and last day, both included. Leave only.</summary>
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    /// <summary>In baht. Expenses only.</summary>
    public decimal? Amount { get; set; }

    public required string Reason { get; set; }
    public DateTime CreatedAt { get; set; }

    public string? DeciderName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
}
