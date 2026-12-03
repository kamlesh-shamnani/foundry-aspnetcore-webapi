using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;

namespace FoundryWebApi.Controllers;

public record ChatRequest(string Message);

public record ChatReply(string Reply);

/// <summary>
/// Single question, single answer. No history.
/// This controller only knows IChatClient. It does not know if the model
/// runs on your laptop (Foundry Local) or in Azure (Azure Foundry).
/// </summary>
[ApiController]
[Route("api/chat")]
public class ChatController(IChatClient chatClient) : ControllerBase
{
    // POST /api/chat
    [HttpPost]
    public async Task<ActionResult<ChatReply>> Ask(ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Message is required.");
        }

        ChatResponse response = await chatClient.GetResponseAsync(request.Message, cancellationToken: ct);

        return new ChatReply(response.Text);
    }

    // POST /api/chat/stream - sends the answer word by word, as the model writes it
    [HttpPost("stream")]
    public async Task Stream(ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsync("Message is required.", ct);
            return;
        }

        Response.ContentType = "text/plain; charset=utf-8";

        await foreach (ChatResponseUpdate update in chatClient.GetStreamingResponseAsync(request.Message, cancellationToken: ct))
        {
            await Response.WriteAsync(update.Text, ct);
            await Response.Body.FlushAsync(ct);
        }
    }
}
