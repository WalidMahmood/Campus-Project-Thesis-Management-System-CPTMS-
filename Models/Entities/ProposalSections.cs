namespace CPTMS.Models.Entities
{
    // The parts of a proposal, named once so the review, revision and history pages agree.
    public static class ProposalSections
    {
        public static readonly string[] All =
        {
            "Title", "Abstract", "Problem statement", "Objectives",
            "Methodology", "Expected outcomes", "Technology plan"
        };

        public static string GetText(Proposal proposal, string section)
        {
            switch (section)
            {
                case "Title": return proposal.Title;
                case "Abstract": return proposal.Abstract;
                case "Problem statement": return proposal.ProblemStatement;
                case "Objectives": return proposal.Objectives;
                case "Methodology": return proposal.Methodology;
                case "Expected outcomes": return proposal.ExpectedOutcomes;
                case "Technology plan": return proposal.TechnologyStack;
                default: return string.Empty;
            }
        }

        // Names of the sections whose text is different in the two versions.
        public static List<string> GetChanged(Proposal older, Proposal newer)
        {
            var changed = new List<string>();
            foreach (var section in All)
            {
                if (GetText(older, section) != GetText(newer, section))
                {
                    changed.Add(section);
                }
            }
            return changed;
        }
    }
}
