using Microsoft.AspNetCore.Mvc;
using RAG_SSC.Server.Models;
using RAG_SSC.Server.Services;

namespace RAG_SSC.Server.Controllers;

[ApiController]
[Route("api/chat")]
public class ChatController(ChatService chat) : ControllerBase
{
    [HttpPost]
    public Task<ChatAnswer> Post(ChatRequest request, CancellationToken cancellationToken) =>
        chat.AskAsync(request.Question, cancellationToken);
}
