using CPTMS.Models.Entities;
using System.ComponentModel.DataAnnotations;

namespace CPTMS.Models.ViewModels
{
    public class ReviewQueueViewModel
    {
        public List<Proposal> Waiting { get; set; } = new();
        public List<ProposalReview> MyDecisions { get; set; } = new();
    }

    public class ReviewDecisionViewModel
    {
        public int ProposalId { get; set; }

        [Required(ErrorMessage = "Choose a decision.")]
        public string Decision { get; set; } = string.Empty;

        [StringLength(2000)]
        [Display(Name = "Feedback for the team")]
        public string? Feedback { get; set; }

        // Sections the team must change. Needed only for a revision request.
        public List<string> Sections { get; set; } = new();

        // Shown on the page but never read from the request.
        public Proposal? Proposal { get; set; }
        public string Stage { get; set; } = string.Empty;
        public RevisionNoteViewModel? RevisionNote { get; set; }
    }
}
