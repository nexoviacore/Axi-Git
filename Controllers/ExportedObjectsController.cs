using AxiGitAPI.DTOs;
using AxiGitAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace AxiGitAPI.Controllers
{
    [ApiController]
    [Route("api/git")]
    public class ExportedObjectsController : ControllerBase
    {
        private readonly ExportedObjectsService _exportedObjectsService;

        public ExportedObjectsController(
            ExportedObjectsService exportedObjectsService)
        {
            _exportedObjectsService = exportedObjectsService;
        }

        /// <summary>
        /// Lists the TStructs and IViews in a package's exportedobjects.json.
        /// </summary>
        /// <remarks>
        /// Reads &lt;directory&gt;/exportedobjects.json at commitSha (or main) and returns the section of the
        /// requested version; "Latest" or no version follows the file's "latest" key. A file with "tstruct" /
        /// "iview" at the top is used as it is. Each "Caption (name)" item becomes { caption, name }.
        /// No file, or no section for the version, returns 200 with found = false and empty lists.
        /// The GitHub PAT is sent in the request as "token" and is used only for this request's GitHub calls.
        /// </remarks>
        /// <param name="request">The Account, Repository, Manager Type, GitHub PAT, Directory and Version.</param>
        /// <param name="cancellationToken">Aborts the GitHub call when the client disconnects.</param>
        /// <response code="200">The structures, or found = false when the package has no exportedobjects.json.</response>
        /// <response code="400">A field is missing or blank, the Manager Type is unknown, or Directory / Version is not one folder name.</response>
        /// <response code="401">GitHub rejected the PAT (wrong, expired or revoked).</response>
        /// <response code="422">exportedobjects.json is not a JSON object.</response>
        /// <response code="500">An unexpected error occurred.</response>
        /// <response code="502">GitHub failed or could not be reached.</response>
        [HttpPost("exportedobjects")]
        [Consumes("application/json")]
        [ProducesResponseType(typeof(ExportedObjectsResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, "application/problem+json")]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway, "application/problem+json")]
        public async Task<ActionResult<ExportedObjectsResponse>> GetExportedObjects(
            [FromBody] ExportedObjectsRequest request,
            CancellationToken cancellationToken)
        {
            ExportedObjectsResponse response =
                await _exportedObjectsService.GetExportedObjects(
                    request,
                    cancellationToken);

            return Ok(response);
        }
    }
}
