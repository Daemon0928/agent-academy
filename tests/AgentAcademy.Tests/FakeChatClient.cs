using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace AgentAcademy.Tests;

/// <summary>Canned-response IChatClient for testing the tutor and grader without a real LLM.</summary>
public sealed class FakeChatClient(string reply) : IChatClient
{
    public List<IReadOnlyList<ChatMessage>> Calls { get; } = [];

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Calls.Add(messages.ToList());
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Calls.Add(messages.ToList());
        // Stream the reply in two chunks to exercise accumulation
        var half = reply.Length / 2;
        yield return new ChatResponseUpdate(ChatRole.Assistant, reply[..half]);
        await Task.Yield();
        yield return new ChatResponseUpdate(ChatRole.Assistant, reply[half..]);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}
