using System.ComponentModel.DataAnnotations;

namespace CPTMS.Models.ViewModels
{
    public class RegisterViewModel : IValidatableObject
    {
        [Required(ErrorMessage = "Full Name is required.")]
        [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Institutional email is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [Display(Name = "University Email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Role selection is required.")]
        [Display(Name = "Account Role")]
        public string Role { get; set; } = "Student"; // Student, Supervisor, Evaluator, Coordinator

        [Display(Name = "Student ID / Faculty Code")]
        public string? StudentIdNumber { get; set; }

        // Students fill these in. The coordinator checks them before approving a team.
        [Range(0.0, 4.0, ErrorMessage = "CGPA must be between 0.00 and 4.00.")]
        [Display(Name = "CGPA")]
        public double? CGPA { get; set; }

        [Range(0, 200, ErrorMessage = "Completed credits must be between 0 and 200.")]
        [Display(Name = "Completed Credits")]
        public int? CompletedCredits { get; set; }

        [Range(1, 16, ErrorMessage = "Semester must be between 1 and 16.")]
        [Display(Name = "Semester")]
        public int? Semester { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} characters long.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        [Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!string.Equals(Role, "Student", StringComparison.OrdinalIgnoreCase))
            {
                yield break;
            }

            if (string.IsNullOrWhiteSpace(StudentIdNumber))
            {
                yield return new ValidationResult("Student ID is required.", new[] { nameof(StudentIdNumber) });
            }

            if (CGPA == null)
            {
                yield return new ValidationResult("CGPA is required.", new[] { nameof(CGPA) });
            }

            if (CompletedCredits == null)
            {
                yield return new ValidationResult("Completed credits are required.", new[] { nameof(CompletedCredits) });
            }

            if (Semester == null)
            {
                yield return new ValidationResult("Semester is required.", new[] { nameof(Semester) });
            }
        }
    }
}
