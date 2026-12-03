# Testing the API

How to check that every endpoint works. All commands are for **Windows PowerShell**.

## Before you start

1. Start the API:

   ```powershell
   cd src\FoundryWebApi
   dotnet run
   ```

2. Wait for this line in the terminal:

   ```
   Foundry Local is ready at http://127.0.0.1:52495
   ```

   The first run downloads the model, so it can take a few minutes. Later runs are fast.

3. Leave this terminal open. Open a **second** PowerShell window for the tests below.

> **Why not `curl`?** In Windows PowerShell, `curl` is another name for `Invoke-WebRequest`,
> so options like `-H` and `-d` do not work. We use `Invoke-RestMethod`, and `curl.exe` only for streaming.

---

## Test 1: Which provider and model are in use?

```powershell
Invoke-RestMethod http://localhost:5214/api/ai-info
```

**Expected:** `provider` is `Local`, `endpoint` is `http://127.0.0.1:52495/v1`, and `model` shows the full model ID (longer than `qwen2.5-0.5b`).

---

## Test 2: One question, one answer

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/chat `
  -ContentType "application/json" `
  -Body '{"message":"What is an API? Answer in two sentences."}'
```

**Expected:** a `reply` with a short answer. The first answer can be slow while the model warms up.

---

## Test 3: Empty message is rejected

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/chat `
  -ContentType "application/json" `
  -Body '{"message":""}'
```

**Expected:** an error **400 Bad Request** with `Message is required.` This shows the API checks input before calling the model.

---

## Test 4: Streaming (answer arrives word by word)

`Invoke-RestMethod` waits for the full answer, so use `curl.exe` here.
Put the request in a file first. This avoids PowerShell quote problems:

```powershell
'{"message":"Write three tips for clean C# code."}' | Out-File -Encoding ascii stream.json

curl.exe -N -X POST http://localhost:5214/api/chat/stream `
  -H "Content-Type: application/json" `
  --data-binary "@stream.json"
```

**Expected:** the text appears bit by bit, not all at once.

---

## Test 5: Chat with history (the model remembers)

Both messages use the **same conversation id: `demo1`**. That is how the API knows they belong together.

**Step 1: tell the model your name**

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/conversations/demo1 `
  -ContentType "application/json" `
  -Body '{"message":"My name is Kamlesh and I work with C#."}'
```

**Example response:**

```
reply
-----
Nice to meet you, Kamlesh! C# is a great language. How can I help you today?
```

> **Hallucination example:** a small model may change what you said, for example
> *"Kamlesh works with .NET Framework."* (you said C#, not .NET Framework).
> This is the model's mistake, not a problem in the code.

**Step 2: ask about it, with the SAME id `demo1`**

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/conversations/demo1 `
  -ContentType "application/json" `
  -Body '{"message":"What is my name and which language do I use?"}'
```

**Expected:** the answer mentions **Kamlesh** and **C#**, for example:

```
reply
-----
Your name is Kamlesh and you use C#.
```

> **Important:** if you use a different id in Step 2 (for example `demo2`), the model will
> **not** know your name. A different id starts a new, empty conversation. That is Test 6.

> Small local models sometimes get this wrong even with the right id. If it fails,
> look at the history below to check that both messages were sent, then try once more.

**Step 3: see the history that was sent to the model**

```powershell
Invoke-RestMethod http://localhost:5214/api/conversations/demo1 | Format-Table
```

**Expected:** 5 rows:

```
role      text
----      ----
system    You are a helpful assistant. Answer in simple, plain English. If you do not know...
user      My name is Kamlesh and I work with C#.
assistant Nice to meet you, Kamlesh! ...
user      What is my name and which language do I use?
assistant Your name is Kamlesh and you use C#.
```

This is the key idea: **the model itself remembers nothing**. The API sends the whole history every time.

**Step 4: delete the conversation**

```powershell
Invoke-RestMethod -Method Delete -Uri http://localhost:5214/api/conversations/demo1
```

**Expected:** no output (204 No Content). Running the same delete again gives **404 Not Found**.

---

## Test 6: A new conversation starts empty

This test **uses a different id on purpose: `demo2`**. It has no history, so the model should **not** know your name.

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/conversations/demo2 `
  -ContentType "application/json" `
  -Body '{"message":"What is my name?"}'
```

**Expected:** the model says it does not know, for example:

```
reply
-----
I'm sorry, but I don't know your name. You have not told me in this conversation.
```

> **Hallucination example:** a small model may invent an answer instead, for example
> *"Your name is simply 'My Name'."* This is called **hallucination**: the model gives a
> confident answer that is not true.
>
> The test still passes, because the model did not know your **real** name.
>
> The system prompt in `Services/ConversationStore.cs` tells the model:
> *"If you do not know something, say that you do not know. Do not guess."*
> This reduces hallucination, but very small models do not always follow it.
> Bigger models (for example in Azure Foundry) follow it much better.

---

## More examples (customer support)

You can test these on the **web page** (http://localhost:5214, one tab per example) or with PowerShell below.

> Examples 2 and 3 work best with a bigger model. See "Choose a model" in [docs/examples.md](docs/examples.md).

### Test 7: Summarise a ticket and draft a reply (prompt templates)

```powershell
$ticket = '{"ticketText":"Hi, I ordered a USB-C charger (order 1002) last week and it still has not arrived. I need it for work on Monday. Asha"}'

Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/summary -ContentType "application/json" -Body $ticket
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/reply-draft -ContentType "application/json" -Body $ticket
```

**Expected:**
- **Summary:** 2 or 3 short bullet points that mention order 1002 and the Monday deadline.
- **Reply draft:** a short, polite reply signed "Customer Support Team", with **no promise** of a refund or a date.

### Test 8: Triage a ticket (structured output)

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/triage `
  -ContentType "application/json" `
  -Body '{"ticketText":"I was charged twice for my laptop stand, order 1003. Please refund the extra payment as soon as possible. This is really frustrating."}'
```

**Expected:** a C# object as JSON, for example:

```
category  : Billing
urgency   : High
sentiment : Negative
summary   : Customer was charged twice for order 1003.
```

> **If you get error 422** with `"The model did not return valid JSON"`, the model wrote text instead of JSON.
> This is common with `qwen2.5-0.5b`. Switch to `phi-4-mini` and try again.

### Test 9: Order assistant uses a tool (tool calling)

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t1 `
  -ContentType "application/json" `
  -Body '{"message":"Where is my order 1002?"}'
```

**Expected:** the answer says order 1002 is a **USB-C Charger**, status **Shipped**, delivery **06 Dec 2026**.
These details exist only in `OrderService.cs`, so if they appear, the model **called your C# method**.

In the first terminal (where the API runs) you can also see the tool call in the log.

> **Hallucination check:** if the answer gives a different product, status or date, the model **guessed**
> instead of calling the tool. Small models do this often. Switch to `phi-4-mini`.

### Test 10: Order assistant with an email and a follow-up question

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t2 `
  -ContentType "application/json" `
  -Body '{"message":"What orders does asha@example.com have?"}'

Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t2 `
  -ContentType "application/json" `
  -Body '{"message":"When will the second one arrive?"}'
```

**Expected:**
- First answer: orders **1001** (Wireless Mouse, Delivered) and **1002** (USB-C Charger, Shipped).
- Second answer: about **1002**, arriving **06 Dec 2026**. The same id `t2` keeps the history, so the model knows what "the second one" means.

---

### Test 11: Triage different tickets (structured output)

The same code should give **different** results for different tickets. This proves the model really reads the ticket.

```powershell
$url = "http://localhost:5214/api/support/triage"

# Late delivery
Invoke-RestMethod -Method Post -Uri $url -ContentType "application/json" `
  -Body '{"ticketText":"Hi, I ordered a USB-C charger (order 1002) last week and it still has not arrived. I need it for work on Monday."}'

# Happy customer
Invoke-RestMethod -Method Post -Uri $url -ContentType "application/json" `
  -Body '{"ticketText":"Just wanted to say the wireless mouse arrived early and works great. Thanks for the fast service!"}'

# Login problem
Invoke-RestMethod -Method Post -Uri $url -ContentType "application/json" `
  -Body '{"ticketText":"I cannot log in to my account. It says my password is wrong but I reset it twice already. Please help."}'
```

**Expected (typical results):**

| Ticket | category | urgency | sentiment |
|---|---|---|---|
| Late delivery | Delivery | Medium or High | Negative |
| Happy customer | Other or Delivery | Low | Positive |
| Login problem | Account or Technical | Medium or High | Negative or Neutral |

> Some answers can reasonably differ (for example, a login problem can be "Account" or "Technical").
> What matters: every value is one of the allowed values, and the results are clearly different for each ticket.

### Test 12: Unknown order (the model must not invent one)

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t3 `
  -ContentType "application/json" `
  -Body '{"message":"Where is my order 9999?"}'
```

**Expected:** the model says it **cannot find** order 9999. The tool returned `No order found with ID 9999.`

> **Hallucination check:** if the answer gives a product, status or delivery date for order 9999,
> the model **invented** it. Order 9999 does not exist in `OrderService.cs`.

### Test 13: No order ID given (the model must ask)

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t4 `
  -ContentType "application/json" `
  -Body '{"message":"Where is my order?"}'
```

**Expected:** the model **asks** for an order ID or email address, as the system prompt tells it to.

> If the answer gives details of a random order, the model called a tool with a made-up ID.
> This is a known weakness of small models.

Then give the order ID in the **same** conversation (`t4`):

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t4 `
  -ContentType "application/json" `
  -Body '{"message":"It is 1001."}'
```

**Expected:** order 1001 is a **Wireless Mouse**, status **Delivered**.

### Test 14: A question with no matching tool

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/assistant/t5 `
  -ContentType "application/json" `
  -Body '{"message":"What are your opening hours?"}'
```

**Expected:** the model says it **does not know** or cannot help with that. It has tools only for orders.

> **Hallucination check:** if the answer gives exact opening hours (for example "9 am to 5 pm"),
> the model invented them. Tools help only when they match the question.

### Test 15: Empty ticket (input checking)

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5214/api/support/triage `
  -ContentType "application/json" `
  -Body '{"ticketText":""}'
```

**Expected:** error **400 Bad Request** with `TicketText is required.`
The API checks the input **before** calling the model, so no time or money is wasted.

---

## Testing with the web page

Open **http://localhost:5214** after you see `Foundry Local is ready`.

| Tab | What to do | Matches test |
|---|---|---|
| **Chat** | Send "My name is Kamlesh", then "What is my name?" | Test 5 |
| **Chat** (Stream ticked) | Send "Write three tips for clean C# code" and watch the words appear | Test 4 |
| **Ticket helper** | Click a sample ticket, then **Summarise** and **Draft a reply** | Test 7 |
| **Ticket triage** | Click each sample ticket, then **Triage ticket** | Tests 8 and 11 |
| **Order assistant** | Ask "Where is my order 1002?", then "Where is my order 9999?" | Tests 9 and 12 |

The badge at the top right shows the provider and model in use.

---

## Other ways to test

- **VS Code:** install the "REST Client" extension, open `src/FoundryWebApi/FoundryWebApi.http`, and click **Send Request** above each request.
- **Visual Studio 2022 or later:** open the same `.http` file and click the green arrow next to each request.

---

## Checklist

| # | Test | Works? |
|---|---|---|
| 1 | `/api/ai-info` shows Local and a model ID | |
| 2 | `/api/chat` returns an answer | |
| 3 | Empty message returns 400 | |
| 4 | `/api/chat/stream` shows text bit by bit | |
| 5 | Same id (`demo1`): conversation remembers name and language | |
| 6 | Different id (`demo2`): conversation does not remember | |
| 7 | Ticket summary and reply draft | |
| 8 | Ticket triage returns category, urgency, sentiment | |
| 9 | Order assistant gives the real details of order 1002 | |
| 10 | Order assistant lists Asha's orders and answers the follow-up | |
| 11 | Triage gives different, valid results for different tickets | |
| 12 | Unknown order 9999: model says it cannot find it | |
| 13 | No order ID: model asks for one, then answers for 1001 | |
| 14 | Opening hours: model says it does not know | |
| 15 | Empty ticket returns 400 | |
| - | Web page opens at http://localhost:5214 and every tab works | |

---

## If something goes wrong

| Problem | What to do |
|---|---|
| `Unable to connect to the remote server` | The API is not running, or still starting. Check the first terminal for `Foundry Local is ready`. |
| Error that port **52495** is in use | Change `AI:Local:WebUrl` in `appsettings.json` to another port, for example `http://127.0.0.1:52600`. |
| Error that port **5214** is in use | Change `applicationUrl` in `Properties/launchSettings.json`, and use the new port in the tests. |
| `Model '...' was not found in the Foundry Local catalog` | Check `AI:Local:ModelAlias` in `appsettings.json` for spelling. |
| Model download stops or is very slow | Check your internet connection and run `dotnet run` again. Finished downloads are not repeated. |
| **500 Internal Server Error** | Look at the first terminal. The full error is shown there. |
| Answers are short or a bit wrong | Normal for a small local model. Azure Foundry models give better answers. |
| Model does not remember your name | Check that both requests use the **same** conversation id. |
