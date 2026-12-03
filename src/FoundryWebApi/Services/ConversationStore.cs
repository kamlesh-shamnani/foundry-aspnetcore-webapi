using System.Collections.Concurrent;
using Microsoft.Extensions.AI;

namespace FoundryWebApi.Services;

/// <summary>
/// Keeps chat history in memory, one list of messages per conversation id.
/// The model itself remembers nothing, so we send the whole history every time.
/// Demo only: history is lost when the app restarts.
/// </summary>
public class ConversationStore
{
    public const string DefaultSystemPrompt =
        "You are a helpful assistant. Answer in simple, plain English. " +
        "If you do not know something, say that you do not know. Do not guess.";

    private readonly ConcurrentDictionary<string, List<ChatMessage>> _conversations = new();

    public List<ChatMessage> GetOrCreate(string conversationId, string systemPrompt = DefaultSystemPrompt) =>
        _conversations.GetOrAdd(conversationId, _ =>
            [new ChatMessage(ChatRole.System, systemPrompt)]);

    public bool Delete(string conversationId) =>
        _conversations.TryRemove(conversationId, out _);
}
