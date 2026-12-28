namespace CPTMS.Models.Entities
{
    // The three BRACU CSE stages. Each one takes one semester (four months),
    // and a stage can start only after the one before it is completed.
    public static class ProjectStages
    {
        public const string PreThesis1 = "Pre-Thesis 1";
        public const string PreThesis2 = "Pre-Thesis 2";
        public const string FinalDefense = "Final Defense";

        public static readonly string[] Titles = { PreThesis1, PreThesis2, FinalDefense };

        // Teams can add their own milestones, but these three cannot be renamed or deleted.
        public static bool IsMainStage(string title)
        {
            return Titles.Contains(title.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        public static List<Milestone> Create(Project project, DateTime startDate)
        {
            var preThesis1 = new Milestone
            {
                Project = project,
                Title = PreThesis1,
                ExpectedDeliverable = "Report and presentation",
                DueDate = startDate.AddMonths(4)
            };

            var preThesis2 = new Milestone
            {
                Project = project,
                Title = PreThesis2,
                ExpectedDeliverable = "Progress report and presentation",
                DueDate = startDate.AddMonths(8),
                DependsOn = preThesis1
            };

            var finalDefense = new Milestone
            {
                Project = project,
                Title = FinalDefense,
                ExpectedDeliverable = "Final report and defense",
                DueDate = startDate.AddMonths(12),
                DependsOn = preThesis2
            };

            return new List<Milestone> { preThesis1, preThesis2, finalDefense };
        }
    }
}
