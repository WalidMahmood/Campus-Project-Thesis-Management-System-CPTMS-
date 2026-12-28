using CPTMS.Models.Entities;
using System.ComponentModel.DataAnnotations;

namespace CPTMS.Models.ViewModels
{
    // Used to write a new proposal and to edit a draft.
    public class ProposalFormViewModel
    {
        public int ProposalId { get; set; }

        [Required]
        [StringLength(200, MinimumLength = 10)]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(2000, MinimumLength = 50)]
        [Display(Name = "Abstract")]
        public string Abstract { get; set; } = string.Empty;

        [Required]
        [StringLength(3000, MinimumLength = 30)]
        [Display(Name = "Problem statement")]
        public string ProblemStatement { get; set; } = string.Empty;

        [Required]
        [StringLength(3000, MinimumLength = 30)]
        [Display(Name = "Objectives")]
        public string Objectives { get; set; } = string.Empty;

        [Required]
        [StringLength(3000, MinimumLength = 30)]
        [Display(Name = "Methodology")]
        public string Methodology { get; set; } = string.Empty;

        [Required]
        [StringLength(3000, MinimumLength = 30)]
        [Display(Name = "Expected outcomes")]
        public string ExpectedOutcomes { get; set; } = string.Empty;

        [Required]
        [StringLength(1000, MinimumLength = 5)]
        [Display(Name = "Technology plan")]
        public string TechnologyStack { get; set; } = string.Empty;

        // Needed only when the team answers a revision request. The service checks it.
        [StringLength(2000)]
        [Display(Name = "What did you change?")]
        public string? ResponseToFeedback { get; set; }

        // Shown on the form but never read from the request.
        public ProposalReview? RevisionRequest { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string ProjectType { get; set; } = string.Empty;
    }

    public class ProposalListViewModel
    {
        public bool IsStudent { get; set; }
        public ProjectTeam? Team { get; set; }
        public bool IsLeader { get; set; }
        public string? SupervisorName { get; set; }
        public Proposal? Latest { get; set; }
        public List<Proposal> Proposals { get; set; } = new();
    }

    public class ProposalDetailsViewModel
    {
        public Proposal Proposal { get; set; } = null!;
        public bool IsLeader { get; set; }
        public bool CanReview { get; set; }
        public int? NewerVersionId { get; set; }
        public RevisionNoteViewModel? RevisionNote { get; set; }
    }

    // Shows how a new version answers the last revision request.
    public class RevisionNoteViewModel
    {
        public int PreviousVersionNo { get; set; }
        public string Response { get; set; } = string.Empty;
        public List<string> Changed { get; set; } = new();
        public List<string> NotChanged { get; set; } = new();
    }
}
