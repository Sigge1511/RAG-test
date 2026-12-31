using System.ClientModel;
using Microsoft.AspNetCore.Mvc;
using RAG_SSC.Server.Models;
using RAG_SSC.Server.Services;

namespace RAG_SSC.Server.Controllers;

[ApiController]
[Route("api/chat")]
public class ChatController(ChatService chat) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ChatAnswer>> Post(ChatRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await chat.AskAsync(request.Question, request.History ?? [], cancellationToken);
        }
        catch (ClientResultException)
        {
            return Problem(
                "The AI service did not answer. The free quota may be used up for the moment.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
