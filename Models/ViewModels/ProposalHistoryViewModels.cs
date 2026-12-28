using CPTMS.Models.Entities;

namespace CPTMS.Models.ViewModels
{
    public class ProposalHistoryViewModel
    {
        public string TeamName { get; set; } = string.Empty;
        public string ProjectTitle { get; set; } = string.Empty;
        public List<ProposalVersionViewModel> Versions { get; set; } = new();
    }

    public class ProposalVersionViewModel
    {
        public Proposal Proposal { get; set; } = null!;

        // Sections that differ from the version before. Empty for the first version.
        public List<string> Changed { get; set; } = new();
    }

    public class ProposalCompareViewModel
    {
        public Proposal Older { get; set; } = null!;
        public Proposal Newer { get; set; } = null!;
        public List<string> Changed { get; set; } = new();
    }
}
