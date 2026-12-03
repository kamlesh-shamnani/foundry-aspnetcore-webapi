# More examples: a customer support story

Three small examples that show how businesses use AI models today.
They all follow one story: a support team that gets customer tickets.

| # | Example | Technique | Real-world use |
|---|---|---|---|
| 1 | Ticket helper | **Prompt templates** | Summarise tickets, draft replies for an agent to check |
| 2 | Ticket triage | **Structured output** | Sort tickets by category and urgency automatically |
| 3 | Order assistant | **Tool calling** | A chatbot that looks up real order data |

All code is in `src/FoundryWebApi/Examples/Support/`.
Like the main demo, the controller only knows `IChatClient`, so every example also works on Azure Foundry by changing the config.

---

## Choose a model for the examples

The default model `qwen2.5-0.5b` is very small. It is fine for Example 1, but it often fails at Examples 2 and 3.

For Examples 2 and 3, use a bigger model. Change one line in `appsettings.json`:

```json
"Local": {
  "ModelAlias": "phi-4-mini",
  "WebUrl": "http://127.0.0.1:52495"
}
```

| Model | Download | RAM needed | Speed on CPU | Examples 2 and 3 |
|---|---|---|---|---|
| `qwen2.5-0.5b` | small | 8 GB | fast | often fails |
| `phi-4-mini` | a few GB | 16 GB | slower | much better |

Restart the API after changing the model. The first start downloads the new model.

> If `phi-4-mini` is not found, the model name in the Foundry Local catalog may be different.
> Try `qwen2.5-1.5b` instead.

---

## Example 1: Prompt templates

**File:** `SupportPrompts.cs` (`Summarise`, `DraftReply`) and `SupportController.cs`

**Idea:** The **system prompt** gives the model one clear job. The user only sends the ticket text.
The same ticket gives two different results, depending on the system prompt.

```csharp
List<ChatMessage> messages =
[
    new(ChatRole.System, SupportPrompts.Summarise),   // the job
    new(ChatRole.User, request.TicketText)            // the input
];

var options = new ChatOptions { Temperature = 0.2f }; // focused, less creative
ChatResponse response = await chatClient.GetResponseAsync(messages, options, ct);
```

**Key points**
- **Temperature** controls creativity. Low (0 to 0.3) for business tasks, higher for creative writing.
- The reply draft prompt says *"Do not promise refunds, discounts or dates"*. Prompts are also how you set **business rules**.
- A human checks the draft before sending. This is how most companies use AI for customer replies today.

**Endpoints:** `POST /api/support/summary`, `POST /api/support/reply-draft`

---

## Example 2: Structured output

**File:** `SupportController.cs` (`Triage`), record `TicketTriage`

**Idea:** Instead of free text, the model fills in a **C# object**. Your code can then use it like any other data:
save it to a database, route the ticket, show it on a dashboard.

```csharp
public record TicketTriage(string Category, string Urgency, string Sentiment, string Summary);

ChatResponse<TicketTriage> response = await chatClient.GetResponseAsync<TicketTriage>(
    messages,
    new ChatOptions { Temperature = 0 },
    useJsonSchemaResponseFormat: false,
    cancellationToken: ct);

if (!response.TryGetResult(out TicketTriage? triage))
{
    // the model did not return valid JSON
}
```

**Key points**
- `GetResponseAsync<T>` tells the model the JSON shape it must return, and converts the answer into `T`.
- `useJsonSchemaResponseFormat: false` puts the JSON shape into the prompt. This works with more models, including local ones.
- Always handle the case where the model returns bad JSON. The API returns **422** with the raw text, so you can see what went wrong.
- The allowed values (Billing, Delivery, ...) are in the system prompt. Bigger models follow them much better.

**Endpoint:** `POST /api/support/triage`

---

## Example 3: Tool calling

**Files:** `OrderService.cs`, `SupportController.cs` (`Assistant`), `Program.cs` (`UseFunctionInvocation`)

**Idea:** The model can **call your C# methods** to get real data. It decides by itself if and when to call them.
This is the base of **AI agents**.

```csharp
// 1. Normal C# methods, with descriptions the model can read
[Description("Gets the status and delivery date of one order by its order ID, for example 1002.")]
public string GetOrderStatus([Description("The order ID")] string orderId) { ... }

// 2. Give the methods to the model as "tools"
var options = new ChatOptions
{
    Tools = [ AIFunctionFactory.Create(orders.GetOrderStatus),
              AIFunctionFactory.Create(orders.GetOrdersForCustomer) ]
};

// 3. In Program.cs: let IChatClient run the tools automatically
builder.Services.AddChatClient(...).UseFunctionInvocation();
```

**What happens when you ask "Where is my order 1002?"**

```
You  ──► API ──► Model:   "Where is my order 1002?"  + list of tools
                 Model ──► "Please call GetOrderStatus("1002")"
         API runs GetOrderStatus("1002")  ──► "Order 1002: USB-C Charger, status Shipped, ..."
         API ──► Model:   the result
                 Model ──► "Your order 1002 has shipped and should arrive on 06 Dec 2026."
You  ◄── API
```

**Key points**
- The `[Description]` text is important. The model uses it to choose the right method and arguments.
- The model **never runs code itself**. It only asks; your app runs the method. You stay in control.
- The fake orders are: `1001`, `1002`, `1003`, `1004`, for customers `asha@example.com`, `ravi@example.com`, `maria@example.com`.
- The system prompt says *"Never make up order details"*. Without tools, a model would just guess.

**Endpoint:** `POST /api/support/assistant/{conversationId}`

---

## Try it

- **Web page:** run the API and open `http://localhost:5214`. Each example has its own tab.
- **PowerShell:** see the "More examples" tests in [TESTING.md](../TESTING.md).
- **VS Code / Visual Studio:** see the bottom of `src/FoundryWebApi/FoundryWebApi.http`.
