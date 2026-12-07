using System.ComponentModel.DataAnnotations;

namespace AxiGitAPI.DTOs
{
    // Invalid requests are rejected by [ApiController] model validation
    // with a 400 ValidationProblemDetails naming each offending field.
    public class ExportedObjectsRequest
    {
        [Required]
        public string Account { get; set; } = string.Empty;

        [Required]
        public string Repo { get; set; } = string.Empty;

        [Required]
        [KnownManagerType]
        public string ManagerType { get; set; } = string.Empty;

        // The GitHub PAT configured in AxiCmdLine for this Manager Type.
        // Used only for this request's GitHub calls; never logged or returned.
        [Required]
        public string Token { get; set; } = string.Empty;

        // One folder name: no "/" or "\", and not "." or "..".
        [Required]
        [RegularExpression(@"^(?!\.{1,2}$)[^/\\]+$", ErrorMessage = "Directory must be a single folder name.")]
        public string Directory { get; set; } = string.Empty;

        // Version whose section is read (Latest, Version{N}); blank or Latest follows the file's "latest" key.
        [RegularExpression(@"^(?!\.{1,2}$)[^/\\]*$", ErrorMessage = "Version must be a single folder name.")]
        public string? Version { get; set; }

        // Commit to read from (the one ListDirectories returned); blank reads main.
        public string? CommitSha { get; set; }
    }
}
