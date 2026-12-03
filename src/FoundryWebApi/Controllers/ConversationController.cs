using FoundryWebApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;

namespace FoundryWebApi.Controllers;

/// <summary>
/// Chat with history. Each conversation id has its own list of messages.
/// </summary>
[ApiController]
[Route("api/conversations")]
public class ConversationController(IChatClient chatClient, ConversationStore store) : ControllerBase
{
    // POST /api/conversations/{id}
    [HttpPost("{id}")]
    public async Task<ActionResult<ChatReply>> Send(string id, ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Message is required.");
        }

        List<ChatMessage> history = store.GetOrCreate(id);

        // 1. Add the user message to the history
        history.Add(new ChatMessage(ChatRole.User, request.Message));

        // 2. Send the WHOLE history, so the model knows what was said before
        ChatResponse response = await chatClient.GetResponseAsync(history, cancellationToken: ct);

        // 3. Save the model's answer, so the next question can refer to it
        history.AddMessages(response);

        return new ChatReply(response.Text);
    }

    // GET /api/conversations/{id} - shows the history (useful for learning)
    [HttpGet("{id}")]
    public IActionResult Get(string id) =>
        Ok(store.GetOrCreate(id).Select(m => new { role = m.Role.Value, text = m.Text }));

    // DELETE /api/conversations/{id}
    [HttpDelete("{id}")]
    public IActionResult Delete(string id) =>
        store.Delete(id) ? NoContent() : NotFound();
}
