namespace CPTMS.Models.Entities
{
    // Values stored in Project.Status.
    public static class ProjectStatuses
    {
        public const string Draft = "Draft";
        public const string Submitted = "Submitted";
        public const string UnderReview = "UnderReview";
        public const string Approved = "Approved";
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
        public const string Archived = "Archived";
    }

    // Values stored in Milestone.Status. Overdue and blocked are calculated, never stored.
    public static class MilestoneStatuses
    {
        public const string Pending = "Pending";
        public const string InProgress = "InProgress";
        public const string Submitted = "Submitted";
        public const string Completed = "Completed";
    }
}
