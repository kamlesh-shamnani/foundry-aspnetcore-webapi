using FoundryWebApi.Controllers;
using FoundryWebApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;

namespace FoundryWebApi.Examples.Support;

public record TicketRequest(string TicketText);

public record TextResult(string Text);

/// <summary>The C# object the model must fill in. This is "structured output".</summary>
public record TicketTriage(string Category, string Urgency, string Sentiment, string Summary);

/// <summary>
/// "More examples": a customer support story in three steps.
///   1. Prompt templates   - summarise a ticket, draft a reply
///   2. Structured output  - triage a ticket into a C# object
///   3. Tool calling       - an assistant that looks up real orders by calling C# methods
/// Like the main demo, this controller only knows IChatClient.
/// </summary>
[ApiController]
[Route("api/support")]
public class SupportController(IChatClient chatClient, OrderService orders, ConversationStore store) : ControllerBase
{
    // ---------- Example 1: prompt templates ----------

    // POST /api/support/summary
    [HttpPost("summary")]
    public Task<ActionResult<TextResult>> Summary(TicketRequest request, CancellationToken ct) =>
        RunTemplate(SupportPrompts.Summarise, request, ct);

    // POST /api/support/reply-draft
    [HttpPost("reply-draft")]
    public Task<ActionResult<TextResult>> ReplyDraft(TicketRequest request, CancellationToken ct) =>
        RunTemplate(SupportPrompts.DraftReply, request, ct);

    private async Task<ActionResult<TextResult>> RunTemplate(string systemPrompt, TicketRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.TicketText))
        {
            return BadRequest("TicketText is required.");
        }

        List<ChatMessage> messages =
        [
            new(ChatRole.System, systemPrompt),
            new(ChatRole.User, request.TicketText)
        ];

        // Low temperature = more focused, less creative answers. Good for business tasks.
        var options = new ChatOptions { Temperature = 0.2f };

        ChatResponse response = await chatClient.GetResponseAsync(messages, options, ct);
        return new TextResult(response.Text);
    }

    // ---------- Example 2: structured output ----------

    // POST /api/support/triage
    [HttpPost("triage")]
    public async Task<ActionResult<TicketTriage>> Triage(TicketRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.TicketText))
        {
            return BadRequest("TicketText is required.");
        }

        List<ChatMessage> messages =
        [
            new(ChatRole.System, SupportPrompts.Triage),
            new(ChatRole.User, request.TicketText)
        ];

        // GetResponseAsync<T> asks the model to answer as JSON that matches TicketTriage,
        // then turns that JSON into a C# object for us.
        // useJsonSchemaResponseFormat: false puts the JSON shape into the prompt instead of
        // using a special API setting, which works with more models (including local ones).
        ChatResponse<TicketTriage> response = await chatClient.GetResponseAsync<TicketTriage>(
            messages,
            new ChatOptions { Temperature = 0 },
            useJsonSchemaResponseFormat: false,
            cancellationToken: ct);

        if (!response.TryGetResult(out TicketTriage? triage))
        {
            // Small models sometimes return text that is not valid JSON.
            return UnprocessableEntity(new { error = "The model did not return valid JSON.", raw = response.Text });
        }

        return triage;
    }

    // ---------- Example 3: tool calling ----------

    // POST /api/support/assistant/{conversationId}
    [HttpPost("assistant/{conversationId}")]
    public async Task<ActionResult<TextResult>> Assistant(string conversationId, ChatRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Message is required.");
        }

        // Each assistant conversation has its own history, with its own system prompt.
        List<ChatMessage> history = store.GetOrCreate($"assistant-{conversationId}", SupportPrompts.OrderAssistant);
        history.Add(new ChatMessage(ChatRole.User, request.Message));

        // Give the model two C# methods it may call. The model decides IF and WHEN to call them.
        // UseFunctionInvocation() in Program.cs runs the method and sends the result back to the model.
        var options = new ChatOptions
        {
            Temperature = 0,
            Tools =
            [
                AIFunctionFactory.Create(orders.GetOrderStatus),
                AIFunctionFactory.Create(orders.GetOrdersForCustomer)
            ]
        };

        ChatResponse response = await chatClient.GetResponseAsync(history, options, ct);
        history.AddMessages(response);

        return new TextResult(response.Text);
    }
}
