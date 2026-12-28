namespace CPTMS.Models.Entities
{
    // The three BRACU CSE stages. Each one takes one semester (four months),
    // and a stage can start only after the one before it is completed.
    public static class ProjectStages
    {
        public static List<Milestone> Create(Project project, DateTime startDate)
        {
            var preThesis1 = new Milestone
            {
                Project = project,
                Title = "Pre-Thesis 1",
                ExpectedDeliverable = "Report and presentation",
                DueDate = startDate.AddMonths(4)
            };

            var preThesis2 = new Milestone
            {
                Project = project,
                Title = "Pre-Thesis 2",
                ExpectedDeliverable = "Progress report and presentation",
                DueDate = startDate.AddMonths(8),
                DependsOn = preThesis1
            };

            var finalDefense = new Milestone
            {
                Project = project,
                Title = "Final Defense",
                ExpectedDeliverable = "Final report and defense",
                DueDate = startDate.AddMonths(12),
                DependsOn = preThesis2
            };

            return new List<Milestone> { preThesis1, preThesis2, finalDefense };
        }
    }
}
