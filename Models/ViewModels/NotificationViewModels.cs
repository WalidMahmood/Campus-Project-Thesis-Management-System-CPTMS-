namespace CPTMS.Models.ViewModels
{
    public class NotificationIndexViewModel
    {
        public List<NotificationItemViewModel> Notifications { get; set; } = new();
        public string Filter { get; set; } = "all";
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }
        public int UnreadCount { get; set; }
        public bool IsCoordinatorOrAdmin { get; set; }

        public bool IsUnreadFilter => Filter == "unread";
        public bool HasPreviousPage => Page > 1;
        public bool HasNextPage => Page < TotalPages;
        public string Heading => IsUnreadFilter ? "Unread notifications" : "All notifications";
    }

    public class NotificationItemViewModel
    {
        public int NotificationId { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? LinkUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReadAt { get; set; }

        public bool IsUnread => ReadAt == null;
        public string CreatedLabel => CreatedAt.ToLocalTime().ToString("dd MMM yyyy");

        public string TypeLabel
        {
            get
            {
                if (Type == "ReviewDecision") return "Review decision";
                if (Type == "RevisionRequested") return "Revision requested";
                return Type;
            }
        }

        public string TypeBadgeClass
        {
            get
            {
                if (Type == "Assignment") return "bg-primary-subtle text-primary-emphasis";
                if (Type == "ReviewDecision") return "bg-info-subtle text-info-emphasis";
                if (Type == "RevisionRequested") return "bg-warning-subtle text-warning-emphasis";
                if (Type == "Deadline") return "bg-info-subtle text-info-emphasis";
                if (Type == "Overdue") return "bg-danger-subtle text-danger-emphasis";
                if (Type == "Milestone") return "bg-success-subtle text-success-emphasis";
                return "bg-secondary-subtle text-secondary-emphasis";
            }
        }
    }
}
