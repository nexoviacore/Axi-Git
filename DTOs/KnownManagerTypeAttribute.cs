using System.ComponentModel.DataAnnotations;

namespace AxiGitAPI.DTOs
{
    // Accepts only the known Manager Types (ProductVersion, ChangeRequest, Plugin),
    // compared case-insensitively. Blank values are left to [Required].
    // "Product" is the old name of ProductVersion and is still accepted.
    [AttributeUsage(AttributeTargets.Property)]
    public class KnownManagerTypeAttribute : ValidationAttribute
    {
        public static readonly string[] ManagerTypes =
        {
            "ProductVersion",
            "Product",
            "ChangeRequest",
            "Plugin"
        };

        public KnownManagerTypeAttribute()
            : base($"ManagerType must be one of: {string.Join(", ", ManagerTypes)}.")
        {
        }

        public override bool IsValid(object? value)
        {
            if (value is not string managerType ||
                string.IsNullOrWhiteSpace(managerType))
            {
                return true;
            }

            return ManagerTypes.Contains(
                managerType.Trim(),
                StringComparer.OrdinalIgnoreCase);
        }
    }
}
