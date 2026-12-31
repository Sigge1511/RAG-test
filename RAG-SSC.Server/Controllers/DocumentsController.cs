using System.ClientModel;
using Microsoft.AspNetCore.Mvc;
using RAG_SSC.Server.Services;

namespace RAG_SSC.Server.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController(DocumentIngestionService ingestion, EmbeddingService embedding) : ControllerBase
{
    /// <summary>Stores an uploaded file and makes it searchable.</summary>
    [HttpPost]
    public async Task<ActionResult<IngestionResult>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        IngestionResult result;
        try
        {
            await using var content = file.OpenReadStream();
            result = await ingestion.IngestAsync(content, file.FileName, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            return Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        // Also embeds what an earlier upload left without vectors, so uploading again is a retry.
        try
        {
            await embedding.EmbedMissingChunksAsync(cancellationToken);
        }
        catch (ClientResultException)
        {
            return Problem(
                "The document is stored, but not all of it is searchable yet. Upload it again later.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return result;
    }
}
